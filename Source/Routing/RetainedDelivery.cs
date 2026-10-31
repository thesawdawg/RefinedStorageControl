using System;

namespace RefinedStorageControl.Routing
{
    // Quantity accounting for an already authenticated reply, not authority or durable recovery.
    public sealed class RetainedDelivery
    {
        public int Total { get; }
        public int Remaining { get; private set; }
        public int Delivered => Total - Remaining;
        public bool Uncertain { get; private set; }
        private bool _applying;
        public RetainedDelivery(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            Total = Remaining = count;
        }
        // insert returns the quantity it could NOT place, as GridEndpoint.Insert does.
        // Wait for the whole remainder; no deliberate partial placement while room is known insufficient.
        public bool TryApply(int room, Func<int, int> insert)
        {
            if (room < 0) throw new ArgumentOutOfRangeException(nameof(room));
            if (Uncertain || _applying) return false;
            if (Remaining == 0) return true;
            if (room < Remaining) return false;
            if (insert == null) throw new ArgumentNullException(nameof(insert));
            _applying = true;
            try
            {
                int left = insert(Remaining);
                if (left < 0 || left > Remaining) throw new InvalidOperationException("Invalid retained delivery result.");
                Remaining = left;
                return Remaining == 0;
            }
            catch { Uncertain = true; throw; } // Never guess how far a failed native mutation got.
            finally { _applying = false; }
        }
    }
}
