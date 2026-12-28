using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace RefinedStorageControl.Diagnostics
{
    public sealed class RecoveryRecord
    {
        public RecoveryRecord(string user, Guid epoch, long id, bool outcome, string operation, byte[] evidence)
        {
            if (string.IsNullOrEmpty(user) || user.Length > 512 || epoch == Guid.Empty || id <= 0
                || string.IsNullOrEmpty(operation) || operation.Length > 40 || evidence == null || evidence.Length > 1 << 20)
                throw new ArgumentException("Invalid recovery record.");
            User = user; Epoch = epoch; Id = id; Outcome = outcome; Operation = operation;
            _evidence = (byte[])evidence.Clone();
        }
        public string User { get; }
        public Guid Epoch { get; }
        public long Id { get; }
        public bool Outcome { get; }
        public string Operation { get; }
        private readonly byte[] _evidence;
        public byte[] Evidence => (byte[])_evidence.Clone();
    }

    // Append-only host evidence and replay tombstones. Never executes inventory.
    // The caller supplies a durable flush (FileStream.Flush(true) in the game).
    // A partial/corrupt file is rejected intact; never fall back to older ids.
    public sealed class TransferRecoveryLog
    {
        private const int Magic = 0x52435352; // RSCR
        private const int MaxFrame = (1 << 20) + 4096;
        private readonly Stream _stream;
        private readonly Action _flush;
        private readonly long _limit;
        private byte[] _hash;
        private readonly Dictionary<Tuple<string, Guid>, RecoveryRecord> _last = new Dictionary<Tuple<string, Guid>, RecoveryRecord>();
        private readonly Dictionary<Tuple<string, Guid>, RecoveryRecord> _intents = new Dictionary<Tuple<string, Guid>, RecoveryRecord>();
        private readonly Queue<RecoveryRecord> _recent = new Queue<RecoveryRecord>();
        private readonly Guid _world;
        private readonly Dictionary<Tuple<string, Guid>, List<RecoveryRecord>> _retained = new Dictionary<Tuple<string, Guid>, List<RecoveryRecord>>();
        public bool Faulted { get; private set; }
        public bool CanStart => CanReserve(2);
        public bool CanReserve(int frames) => frames > 0 && frames <= 4 && !Faulted && _stream.Length + frames * (MaxFrame + 36L) <= _limit;
        public IEnumerable<RecoveryRecord> Cursors => _last.Values.ToArray();
        public RecoveryRecord Find(string user, Guid epoch) => _last.TryGetValue(Tuple.Create(user, epoch), out var record) ? record : null;
        public RecoveryRecord FindIntent(string user, Guid epoch) => _intents.TryGetValue(Tuple.Create(user, epoch), out var record) ? record : null;
        public int RecordCount { get; private set; }
        public IEnumerable<RecoveryRecord> Recent => _recent.ToArray();

        public TransferRecoveryLog(Stream stream, Guid world, long limit, Action flush)
        {
            if (stream == null || !stream.CanRead || !stream.CanWrite || !stream.CanSeek || world == Guid.Empty || limit < 1024 || flush == null)
                throw new ArgumentException("Invalid recovery log stream or world.");
            _stream = stream; _flush = flush; _limit = limit; _world = world;
            byte[] header;
            using (var memory = new MemoryStream())
            {
                var writer = new BinaryWriter(memory); writer.Write(Magic); writer.Write(1); writer.Write(world.ToByteArray());
                writer.Flush(); header = memory.ToArray();
            }
            if (stream.Length > limit) throw new InvalidDataException("Recovery log exceeds its configured size limit.");
            stream.Position = 0;
            if (stream.Length == 0) { stream.Write(header, 0, header.Length); _flush(); stream.Position = 0; }
            var reader = new BinaryReader(stream, Encoding.UTF8, true);
            if (!reader.ReadBytes(header.Length).SequenceEqual(header)) throw new InvalidDataException("Recovery log header/world mismatch.");
            _hash = Hash(header);
            while (stream.Position < stream.Length)
            {
                if (stream.Length - stream.Position < 4) throw new InvalidDataException("Incomplete recovery frame length.");
                int length = reader.ReadInt32();
                if (length <= 0 || length > MaxFrame || stream.Length - stream.Position < length + 32L)
                    throw new InvalidDataException("Incomplete recovery frame; preserve the file for reconciliation.");
                var payload = reader.ReadBytes(length); var digest = reader.ReadBytes(32);
                if (!Hash(_hash.Concat(payload).ToArray()).SequenceEqual(digest)) throw new InvalidDataException("Recovery checksum mismatch.");
                var record = Decode(payload);
                if (!CanAppend(record)) throw new InvalidDataException("Recovery record order mismatch.");
                Apply(record); _hash = digest;
            }
        }

        public bool CanAppend(RecoveryRecord record)
        {
            if (Faulted || record == null) return false;
            _last.TryGetValue(Tuple.Create(record.User, record.Epoch), out var prior);
            return record.Outcome
                ? prior != null && !prior.Outcome && prior.Id == record.Id && prior.Operation == record.Operation
                : prior == null || (prior.Outcome && record.Id > prior.Id);
        }

        public bool Append(RecoveryRecord record)
        {
            if (!CanAppend(record)) return false;
            var payload = Encode(record);
            if (_stream.Length + payload.Length + 36 + (record.Outcome ? 0 : MaxFrame + 36L) > _limit) { Faulted = true; throw new IOException("Recovery log size limit reached; no history was removed."); }
            var digest = Hash(_hash.Concat(payload).ToArray());
            try
            {
                _stream.Position = _stream.Length;
                var writer = new BinaryWriter(_stream, Encoding.UTF8, true);
                writer.Write(payload.Length); writer.Write(payload); writer.Write(digest); writer.Flush(); _flush();
            }
            catch { Faulted = true; throw; }
            // Do not advance replay state until durable flush completes.
            Apply(record); _hash = digest;
            return true;
        }

        private void Apply(RecoveryRecord record)
        {
            var identity = Tuple.Create(record.User, record.Epoch);
            if (!_retained.TryGetValue(identity, out var history)) _retained[identity] = history = new List<RecoveryRecord>();
            history.Add(record);
            // Four complete native phase ids preserve the latest client transfer (source + delivery),
            // original outbox payload/checkpoint/grant and each stream's exact high-water mark.
            history.RemoveAll(r => r.Id < record.Id - 3);
            _last[Tuple.Create(record.User, record.Epoch)] = record;
            if (!record.Outcome) _intents[Tuple.Create(record.User, record.Epoch)] = record;
            _recent.Enqueue(record); if (_recent.Count > 32) _recent.Dequeue(); RecordCount++;
        }
        /// <summary>Writes a verified smaller copy of this log.</summary>
        /// <param name="destination">Empty stream that receives the copy.</param>
        /// <param name="flush">Durable flush of the destination.</param>
        /// <param name="retired">Selects cursors whose whole identity may be left out; null keeps all.</param>
        public void WriteCompacted(Stream destination, Action flush, Func<RecoveryRecord, bool> retired = null)
        {
            if (Faulted || destination == null || destination.Length != 0 || ReferenceEquals(destination, _stream) || flush == null)
                throw new InvalidOperationException("Cannot compact an unavailable log or overwrite its source.");
            var projected = new TransferRecoveryLog(destination, _world, _limit + 2L * (MaxFrame + 36), () => { });
            var kept = _retained.Where(p => retired == null || !retired(_last[p.Key])).ToArray();
            foreach (var pair in kept.OrderBy(p => p.Key.Item1, StringComparer.Ordinal).ThenBy(p => p.Key.Item2))
                foreach (var record in pair.Value)
                    if (!projected.Append(record)) throw new InvalidDataException("Compaction phase sequence mismatch.");
            destination.Flush(); flush();
            var verified = new TransferRecoveryLog(destination, _world, _limit, () => { });
            foreach (var pair in kept)
                if (!verified._retained.TryGetValue(pair.Key, out var history) || pair.Value.Count != history.Count
                    || pair.Value.Where((record, index) => !Same(record, history[index])).Any())
                    throw new InvalidDataException("Compaction changed retained recovery phases.");
            foreach (var cursor in kept.Select(p => _last[p.Key]))
                if (!Same(cursor, verified.Find(cursor.User, cursor.Epoch))
                    || !Same(FindIntent(cursor.User, cursor.Epoch), verified.FindIntent(cursor.User, cursor.Epoch)))
                    throw new InvalidDataException("Compaction changed a recovery identity or boundary.");
            if (verified.Cursors.Count() != kept.Length) throw new InvalidDataException("Compaction introduced identities.");
        }
        private static bool Same(RecoveryRecord a, RecoveryRecord b) => a == null ? b == null : b != null
            && a.User == b.User && a.Epoch == b.Epoch && a.Id == b.Id && a.Outcome == b.Outcome
            && a.Operation == b.Operation && a.Evidence.SequenceEqual(b.Evidence);
        private static byte[] Hash(byte[] bytes) { using (var hash = SHA256.Create()) return hash.ComputeHash(bytes); }
        private static byte[] Encode(RecoveryRecord record)
        {
            using (var memory = new MemoryStream())
            {
                var writer = new BinaryWriter(memory); writer.Write(record.User); writer.Write(record.Epoch.ToByteArray());
                writer.Write(record.Id); writer.Write(record.Outcome); writer.Write(record.Operation);
                var evidence = record.Evidence; writer.Write(evidence.Length); writer.Write(evidence); writer.Flush(); return memory.ToArray();
            }
        }
        private static RecoveryRecord Decode(byte[] bytes)
        {
            using (var memory = new MemoryStream(bytes))
            {
                var reader = new BinaryReader(memory); string user = reader.ReadString(); var epoch = new Guid(reader.ReadBytes(16));
                long id = reader.ReadInt64(); bool outcome = reader.ReadBoolean(); string op = reader.ReadString(); int length = reader.ReadInt32();
                if (length < 0 || length > 1 << 20 || memory.Length - memory.Position != length) throw new InvalidDataException("Invalid recovery evidence.");
                return new RecoveryRecord(user, epoch, id, outcome, op, reader.ReadBytes(length));
            }
        }
    }
}
