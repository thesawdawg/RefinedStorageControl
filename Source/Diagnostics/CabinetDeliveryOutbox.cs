using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace RefinedStorageControl.Diagnostics
{
    // Separate RSCR stream: step 1 retains an exchange and seals a provider snapshot;
    // step 2 is a terminal grant tombstone, flushed BEFORE any recovered delivery.
    public sealed class CabinetDeliveryOutbox
    {
        public sealed class Entry
        {
            public string User { get; internal set; }
            public Guid Epoch { get; internal set; }
            public long Id { get; internal set; }
            public string Operation { get; internal set; }
            public bool PendingCheckpoint { get; internal set; }
            public bool HasCheckpoint { get; internal set; }
            public bool Claimed { get; internal set; }
            internal byte[] Body, Hash;
            public byte[] Payload => (byte[])Body.Clone();
            public byte[] ProviderHash => Hash == null ? null : (byte[])Hash.Clone();
        }
        public const int Capacity = 256;
        // Clear outdated entries well before the limit, but not on every world load.
        private const int RetireAt = Capacity / 2;
        private readonly TransferRecoveryLog _log;
        private readonly bool _terminal;
        private bool Supported(string op) => _terminal ? op == "Store" || op == "Take" : Supports(op);
        public bool Faulted => _log.Faulted;
        public bool Full => _log.Cursors.Count() >= Capacity;
        public CabinetDeliveryOutbox(TransferRecoveryLog log, bool terminal = false)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log)); _terminal = terminal;
            if (_log.Cursors.Count() > Capacity) throw new InvalidDataException("Cabinet outbox exceeds its retained-request limit.");
            foreach (var row in _log.Cursors) Decode(row);
        }
        /// <summary>Selects entries that can never be recovered again.</summary>
        /// <remarks>Every claim needs the host's current request for that user and session. Host request
        /// ids only increase, so an entry with a lower id has permanently lost that authority.</remarks>
        /// <param name="log">Loaded outbox log.</param>
        /// <param name="hostCursor">Latest host record for a user and session.</param>
        /// <param name="terminal">True for the terminal outbox, false for the cabinet outbox.</param>
        /// <returns>The entries to leave out, or null when nothing should be cleared yet.</returns>
        public static Func<RecoveryRecord, bool> Superseded(TransferRecoveryLog log, Func<string, Guid, RecoveryRecord> hostCursor, bool terminal = false)
        {
            if (hostCursor == null) throw new ArgumentNullException(nameof(hostCursor));
            var outbox = new CabinetDeliveryOutbox(log, terminal);
            if (log.Cursors.Count() < RetireAt) return null;
            Func<RecoveryRecord, bool> retired = row =>
            {
                var entry = outbox.Decode(row); var host = hostCursor(entry.User, entry.Epoch);
                return host != null && host.User == entry.User && host.Epoch == entry.Epoch && host.Id > entry.Id;
            };
            return log.Cursors.Any(retired) ? retired : null;
        }
        public static bool Supports(string op) => op == "CabinetInsert" || op == "CabinetRemove";
        public Entry[] Entries => _log.Cursors.Select(Decode).ToArray();
        public Entry[] Pending => _log.Cursors.Select(Decode).Where(e => e.PendingCheckpoint).ToArray();
        public Entry Find(string user, Guid epoch, long id)
        {
            if (string.IsNullOrEmpty(user) || epoch == Guid.Empty || id <= 0) return null;
            var row = _log.Find(user, LedgerEpoch(user, epoch, id));
            if (row == null) return null;
            var entry = Decode(row);
            if (entry.Epoch != epoch || entry.Id != id || entry.User != user) throw new InvalidDataException("Cabinet outbox identity collision.");
            return entry;
        }
        public bool Stage(string user, Guid epoch, long id, string operation, byte[] payload, RecoveryRecord host)
        {
            if (_log.Faulted || !Exact(host, user, epoch, id, operation) || !Supported(operation)
                || payload == null || payload.Length == 0 || payload.Length > 16384) return false;
            var existing = Find(user, epoch, id);
            if (existing != null) return !existing.Claimed && existing.Operation == operation && existing.Body.SequenceEqual(payload);
            if (Full || !_log.CanReserve(3)) return false;
            return _log.Append(new RecoveryRecord(user, LedgerEpoch(user, epoch, id), 1, false, operation, Encode(epoch, id, payload)));
        }
        public bool Seal(string user, Guid epoch, long id, byte[] providerHash)
        {
            var entry = Find(user, epoch, id);
            return !_log.Faulted && entry != null && entry.PendingCheckpoint && providerHash != null && providerHash.Length == 32
                && CloseStage(entry, providerHash);
        }
        public bool ClaimLive(string user, Guid epoch, long id, string operation, RecoveryRecord host)
        {
            if (_log.Faulted || !Supported(operation) || !Exact(host, user, epoch, id, operation)) return false;
            var entry = Find(user, epoch, id);
            // An uncaptured reply can never acquire a saved checkpoint later; live cache authority still applies.
            if (entry == null) return true;
            if (entry.Claimed || entry.Operation != operation) return false;
            if (entry.PendingCheckpoint && !CloseStage(entry, null)) return false;
            return Grant(entry);
        }
        public bool ClaimSaved(string user, Guid epoch, long id, string operation, byte[] currentProviderHash, RecoveryRecord host, out byte[] payload)
        {
            payload = null; var entry = Find(user, epoch, id);
            if (_log.Faulted || entry == null || entry.Claimed || !entry.HasCheckpoint || entry.Operation != operation
                || !Exact(host, user, epoch, id, operation) || currentProviderHash == null || !entry.Hash.SequenceEqual(currentProviderHash)) return false;
            if (!Grant(entry)) return false;
            payload = entry.Payload; return true;
        }
        public string Describe(string user, Guid epoch, long id)
        {
            var entry = Find(user, epoch, id);
            if (entry == null) return "No durable cabinet reply was captured for this request.";
            if (entry.Claimed) return "Reply retired or recovery grant durably issued. Delivery may be uncertain; no second recovery grant is allowed.";
            if (entry.HasCheckpoint) return "Cabinet reply and disk-state checkpoint retained. Restart recovery requires startup admission, exact primary/live disk state, unchanged custody and an unreplied matching client backpack.";
            return "Cabinet reply retained without a saved provider checkpoint. Host-restart delivery is not authorized.";
        }
        private bool CloseStage(Entry entry, byte[] hash)
        {
            using (var memory = new MemoryStream())
            {
                var w = new BinaryWriter(memory); w.Write(1); w.Write(hash != null); if (hash != null) w.Write(hash); w.Flush();
                return _log.Append(new RecoveryRecord(entry.User, LedgerEpoch(entry.User, entry.Epoch, entry.Id), 1, true, entry.Operation, memory.ToArray()));
            }
        }
        private bool Grant(Entry entry) => _log.Append(new RecoveryRecord(entry.User, LedgerEpoch(entry.User, entry.Epoch, entry.Id),
            2, false, entry.Operation, Encode(entry.Epoch, entry.Id, Array.Empty<byte>())));
        private Entry Decode(RecoveryRecord row)
        {
            if (!Supported(row.Operation) || (row.Id != 1 && row.Id != 2) || (row.Id == 2 && row.Outcome))
                throw new InvalidDataException("Invalid cabinet outbox phase.");
            var intent = row.Id == 2 ? row : _log.FindIntent(row.User, row.Epoch);
            if (intent == null || intent.Id != row.Id || intent.Operation != row.Operation) throw new InvalidDataException("Missing cabinet outbox intent.");
            Entry entry;
            using (var reader = new BinaryReader(new MemoryStream(intent.Evidence)))
            {
                if (reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported cabinet outbox envelope.");
                entry = new Entry { User = row.User, Operation = row.Operation, Epoch = new Guid(reader.ReadBytes(16)), Id = reader.ReadInt64() };
                int length = reader.ReadInt32();
                if (entry.Epoch == Guid.Empty || entry.Id <= 0 || length < (row.Id == 2 ? 0 : 1) || length > 16384
                    || (row.Id == 2 && length != 0) || reader.BaseStream.Length - reader.BaseStream.Position != length
                    || row.Epoch != LedgerEpoch(entry.User, entry.Epoch, entry.Id)) throw new InvalidDataException("Invalid cabinet outbox identity/body.");
                entry.Body = reader.ReadBytes(length);
            }
            entry.Claimed = row.Id == 2; entry.PendingCheckpoint = row.Id == 1 && !row.Outcome;
            if (row.Id == 1 && row.Outcome)
                using (var r = new BinaryReader(new MemoryStream(row.Evidence)))
                {
                    if (r.ReadInt32() != 1) throw new InvalidDataException("Unsupported cabinet checkpoint envelope.");
                    entry.HasCheckpoint = r.ReadBoolean(); if (entry.HasCheckpoint) entry.Hash = r.ReadBytes(32);
                    if ((entry.HasCheckpoint && entry.Hash.Length != 32) || r.BaseStream.Position != r.BaseStream.Length)
                        throw new InvalidDataException("Invalid cabinet provider checkpoint.");
                }
            return entry;
        }
        private static bool Exact(RecoveryRecord host, string user, Guid epoch, long id, string operation) => host != null && host.Outcome
            && host.User == user && host.Epoch == epoch && host.Id == id && host.Operation == operation;
        private static byte[] Encode(Guid epoch, long id, byte[] payload)
        {
            using (var memory = new MemoryStream())
            { var w = new BinaryWriter(memory); w.Write(1); w.Write(epoch.ToByteArray()); w.Write(id); w.Write(payload.Length); w.Write(payload); w.Flush(); return memory.ToArray(); }
        }
        private static Guid LedgerEpoch(string user, Guid epoch, long id)
        {
            using (var memory = new MemoryStream())
            using (var hash = SHA256.Create())
            {
                var w = new BinaryWriter(memory); w.Write(user); w.Write(epoch.ToByteArray()); w.Write(id); w.Flush();
                var bytes = hash.ComputeHash(memory.ToArray()).Take(16).ToArray(); bytes[15] |= 128; return new Guid(bytes);
            }
        }
    }
}
