using System;
using System.Collections.Generic;

namespace RefinedStorageControl.Diagnostics
{
    // This cache exists only during one loaded host-world lifetime. Never load it from evidence:
    // after a host restart provider memory and persisted inventories may disagree.
    public sealed class LiveReplyCache
    {
        public sealed class Reply
        {
            public string User { get; }
            public Guid Epoch { get; }
            public long Id { get; }
            public string Operation { get; }
            public Guid Connection { get; }
            private readonly byte[] _payload;
            public byte[] Payload => (byte[])_payload.Clone();
            public bool Claimed { get; internal set; }
            internal Reply(string user, Guid epoch, long id, string operation, Guid connection, byte[] payload)
            { User = user; Epoch = epoch; Id = id; Operation = operation; Connection = connection; _payload = (byte[])payload.Clone(); }
        }
        private readonly Dictionary<Tuple<string, Guid>, Reply> _last = new Dictionary<Tuple<string, Guid>, Reply>();
        private readonly int _capacity;
        public LiveReplyCache(int capacity = 256) { if (capacity < 1 || capacity > 256) throw new ArgumentOutOfRangeException(nameof(capacity)); _capacity = capacity; }
        public static bool Supports(string operation) => operation == "Store" || operation == "Take" || operation == "CabinetInsert" || operation == "CabinetRemove";
        public bool Remember(string user, Guid epoch, long id, string operation, Guid connection, byte[] payload)
        {
            if (string.IsNullOrEmpty(user) || epoch == Guid.Empty || id <= 0 || !Supports(operation)
                || connection == Guid.Empty || payload == null || payload.Length == 0 || payload.Length > 16384) return false;
            var key = Tuple.Create(user, epoch);
            if (_last.TryGetValue(key, out var prior)) { if (prior.Id >= id) return false; }
            else if (_last.Count >= _capacity) return false; // Cache exhaustion refuses recovery, never evicts a claim to grant it twice.
            _last[key] = new Reply(user, epoch, id, operation, connection, payload); return true;
        }
        public Reply Find(string user, Guid epoch) => _last.TryGetValue(Tuple.Create(user, epoch), out var reply) ? reply : null;
        public bool TryClaim(string user, Guid epoch, long id, string operation, Guid newConnection, bool originalStillConnected, RecoveryRecord host, out byte[] payload)
        {
            payload = null; var reply = Find(user, epoch);
            if (reply == null || reply.Claimed || reply.Id != id || reply.Operation != operation || newConnection == Guid.Empty
                || newConnection == reply.Connection || originalStillConnected || host == null || !host.Outcome
                || host.User != user || host.Epoch != epoch || host.Id != id || host.Operation != operation) return false;
            // Retire the sole grant BEFORE handing out its payload. A failed send is uncertain, not retry authority.
            reply.Claimed = true; payload = reply.Payload; return true;
        }
    }
}
