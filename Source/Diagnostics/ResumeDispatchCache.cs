using System;
using System.Collections.Generic;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    // One authenticated transport connection owns this cache. Retry the same dispatch,
    // never rerun its grant callback or carry cached replies onto a new connection.
    public sealed class ResumeDispatchCache
    {
        private sealed class Entry
        {
            public Guid World, Epoch;
            public long Id;
            public string Operation;
            public byte[] Digest, Payload;
        }
        private readonly Dictionary<Guid, Entry> _entries = new Dictionary<Guid, Entry>();
        public byte[] Resolve(Guid token, Guid world, Guid epoch, long id, string operation, byte[] digest, Func<byte[]> claim)
        {
            if (token == Guid.Empty || world == Guid.Empty || epoch == Guid.Empty || id <= 0 || !LiveReplyCache.Supports(operation)
                || digest?.Length != 32 || claim == null) return null;
            if (_entries.TryGetValue(token, out var prior))
                return prior.World == world && prior.Epoch == epoch && prior.Id == id && prior.Operation == operation
                    && prior.Digest.SequenceEqual(digest) ? prior.Payload?.ToArray() : null;
            if (_entries.Count >= 16) return null;
            var entry = new Entry { World = world, Epoch = epoch, Id = id, Operation = operation, Digest = digest.ToArray() };
            _entries.Add(token, entry); // Reserve BEFORE claiming, including failure/uncertainty.
            try
            {
                var payload = claim();
                entry.Payload = payload != null && payload.Length <= 16384 ? payload.ToArray() : Array.Empty<byte>();
                return entry.Payload.ToArray();
            }
            catch { entry.Payload = Array.Empty<byte>(); throw; }
        }
    }
}
