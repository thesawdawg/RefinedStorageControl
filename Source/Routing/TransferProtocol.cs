using System;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Routing
{
    // A connection uses one epoch and increasing request ids. Terminal inventory
    // requests are serialized; reliable retries of a budget refusal use a NEW id.
    // Never evict old ids: the high-water mark rejects them in constant space.
    public sealed class TransferRequestSequence
    {
        private Guid _epoch;
        private long _last;

        public bool TryAccept(Guid epoch, long id)
        {
            if (epoch == Guid.Empty || id <= 0 || id <= _last
                || (_epoch != Guid.Empty && _epoch != epoch)) return false;
            _epoch = epoch;
            _last = id;
            return true;
        }
    }

    // This is a delivery authorization, not a durable inventory transaction.
    // Match and conservation checks happen BEFORE consuming it or adding items.
    public sealed class TransferReplyGuard
    {
        private readonly Guid _epoch;
        private readonly long _id;
        private readonly ItemKey _key;
        private readonly int _requested;
        private readonly bool _store;
        public bool Consumed { get; private set; }

        public TransferReplyGuard(Guid epoch, long id, ItemKey key, int requested, bool store)
        {
            if (epoch == Guid.Empty || id <= 0 || requested <= 0 || key.ToArray().Length == 0)
                throw new ArgumentException("Invalid transfer request identity or contents.");
            _epoch = epoch; _id = id; _key = key; _requested = requested; _store = store;
        }

        public bool Matches(Guid epoch, long id, ItemKey? returnedKey, int returned, int requested, int moved, bool budget)
        {
            if (Consumed || epoch != _epoch || id != _id || requested != _requested
                || returned < 0 || moved < 0 || moved > _requested
                || (returned > 0 && (!returnedKey.HasValue || returnedKey.Value != _key))
                || (budget && (!_store || moved != 0))) return false;
            return _store ? (long)moved + returned == _requested : returned == moved;
        }

        public bool TryConsume(Guid epoch, long id, ItemKey? returnedKey, int returned, int requested, int moved, bool budget)
        {
            if (!Matches(epoch, id, returnedKey, returned, requested, moved, budget)) return false;
            Consumed = true;
            return true;
        }
    }
}
