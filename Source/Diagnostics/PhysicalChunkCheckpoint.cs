using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    // Exact request -> historical primary envelopes, optionally with exact saved/live post-state matches. No delivery authority.
    public sealed class PhysicalChunkCheckpoint
    {
        private readonly TransferRecoveryLog _log;
        private const string Suffix = ".PhysicalChunk";
        public PhysicalChunkCheckpoint(TransferRecoveryLog log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            foreach (var row in _log.Cursors)
            {
                if (row.Operation != "Store" + Suffix && row.Operation != "Take" + Suffix) throw new InvalidDataException("Unknown physical readback operation.");
                var intent = row.Outcome ? _log.FindIntent(row.User, row.Epoch) : row;
                if (intent == null || intent.Id != row.Id || intent.Operation != row.Operation) throw new InvalidDataException("Missing physical readback intent.");
                var chunks = Chunks(Decode(intent.Evidence));
                if (chunks.Length == 0) throw new InvalidDataException("Physical readback without providers.");
                if (row.Outcome) ValidateOutcome(row.Evidence, chunks);
            }
        }
        public static Tuple<int, int>[] Chunks(ProviderMutationEvidence providers) => providers.Changes
            .Where(c => PrimaryRegionChunk.TryProvider(c.Identity, out _, out _))
            .Select(c => { PrimaryRegionChunk.TryProvider(c.Identity, out int x, out int z); return Tuple.Create(x, z); })
            .Distinct().OrderBy(p => p.Item1).ThenBy(p => p.Item2).ToArray();
        public bool Request(string user, Guid epoch, long id, string operation, RecoveryRecord host)
        {
            if (_log.Faulted || !Exact(host, user, epoch, id, operation)) return false;
            ProviderMutationEvidence providers;
            try { providers = ProviderMutationEvidence.FromOutcome(host); }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is FormatException) { return false; }
            if (providers == null || Chunks(providers).Length == 0) return false;
            var bytes = Encode(providers); var prior = _log.Find(user, epoch);
            if (prior != null && prior.Id == id)
            {
                var intent = prior.Outcome ? _log.FindIntent(user, epoch) : prior;
                return prior.Operation == operation + Suffix && intent != null && intent.Evidence.SequenceEqual(bytes);
            }
            return _log.CanStart && _log.Append(new RecoveryRecord(user, epoch, id, false, operation + Suffix, bytes));
        }
        public bool Observed(string user, Guid epoch, long id)
        { var row = _log.Find(user, epoch); return row != null && row.Id == id && row.Outcome; }
        public Tuple<int, int>[] Pending(string user, Guid epoch, long id)
        {
            var row = _log.Find(user, epoch);
            return row != null && row.Id == id && !row.Outcome ? Chunks(Decode(row.Evidence)) : Array.Empty<Tuple<int, int>>();
        }
        public bool Observe(string user, Guid epoch, long id, RecoveryRecord host, IEnumerable<PrimaryRegionChunk> observations,
            IReadOnlyDictionary<string, byte[]> primaryContents = null, IReadOnlyDictionary<string, byte[]> liveContents = null)
        {
            var prior = _log.Find(user, epoch);
            if (prior == null || prior.Id != id || prior.Outcome || observations == null
                || !Exact(host, user, epoch, id, prior.Operation.Substring(0, prior.Operation.Length - Suffix.Length))) return false;
            var original = ProviderMutationEvidence.FromOutcome(host);
            if (original == null || !Encode(original).SequenceEqual(prior.Evidence)) return false;
            var expected = Chunks(original); var read = observations.Take(ProviderMutationEvidence.MaxProviders + 1).ToArray();
            if (read.Length != expected.Length || read.Any(c => c == null)
                || !read.Select(c => Tuple.Create(c.X, c.Z)).OrderBy(c => c.Item1).ThenBy(c => c.Item2).SequenceEqual(expected)) return false;
            using (var s = new MemoryStream())
            {
                var physical = original.Changes.Where(c => PrimaryRegionChunk.TryProvider(c.Identity, out _, out _)).ToArray();
                bool contentsMatch = physical.Length > 0 && primaryContents != null && liveContents != null
                    && physical.All(c => primaryContents.TryGetValue(c.Identity, out var saved) && saved != null && saved.SequenceEqual(c.After)
                        && liveContents.TryGetValue(c.Identity, out var live) && live != null && live.SequenceEqual(c.After));
                var w = new BinaryWriter(s); w.Write(contentsMatch ? 2 : 1); w.Write(DateTime.UtcNow.Ticks); w.Write(read.Length);
                foreach (var chunk in read.OrderBy(c => c.X).ThenBy(c => c.Z)) { w.Write(chunk.X); w.Write(chunk.Z); w.Write(chunk.Hash); }
                w.Flush(); return _log.Append(new RecoveryRecord(user, epoch, id, true, prior.Operation, s.ToArray()));
            }
        }
        public string Describe(string user, Guid epoch, long id)
        {
            var row = _log.Find(user, epoch);
            return row == null || row.Id != id ? "Physical contents unverified; no exact chunk readback."
                : row.Outcome ? (BitConverter.ToInt32(row.Evidence, 0) == 2
                    ? "Captured physical state matched primary/live historically; uncaptured state and delivery unproven."
                    : "Primary chunk envelope(s) read historically; container contents STILL unverified.")
                : "Physical chunk read requested; no complete envelope readback. Contents unverified.";
        }
        private static bool Exact(RecoveryRecord h, string user, Guid epoch, long id, string op) => h != null && h.Outcome
            && (op == "Store" || op == "Take") && h.User == user && h.Epoch == epoch && h.Id == id && h.Operation == op;
        private static byte[] Encode(ProviderMutationEvidence p)
        { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); p.Write(w); w.Flush(); return s.ToArray(); } }
        private static ProviderMutationEvidence Decode(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            { var p = ProviderMutationEvidence.Read(r); if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing physical intent bytes."); return p; }
        }
        private static void ValidateOutcome(byte[] bytes, Tuple<int, int>[] expected)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                int version = r.ReadInt32();
                if ((version != 1 && version != 2) || r.ReadInt64() <= 0 || r.ReadInt32() != expected.Length) throw new InvalidDataException("Malformed physical readback outcome.");
                foreach (var p in expected)
                    if (r.ReadInt32() != p.Item1 || r.ReadInt32() != p.Item2 || r.ReadBytes(32).Length != 32) throw new InvalidDataException("Physical chunk identity mismatch.");
                if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing physical readback bytes.");
            }
        }
    }
}
