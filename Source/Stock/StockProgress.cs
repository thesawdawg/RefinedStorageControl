using System;
using System.Collections.Generic;
using RefinedStorageControl.Crafting;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Stock
{
    public static class StockProgress
    {
        // Caller establishes current tagged queue, exact output and viewer visibility first.
        public static long Outstanding(CraftOutputAttribution binding, IEnumerable<LoadoutCount> queued,
            IEnumerable<LoadoutCount> unharvested, long owed, long outputPresent)
        {
            if (binding == null || owed < 0 || outputPresent < 0) throw new ArgumentException("Invalid progress observation.");
            long future = Sum(binding, queued, 0);
            long produced = Math.Min(outputPresent, Sum(binding, unharvested, owed));
            return Add(future, produced);
        }
        private static long Add(long a, long b) => a > long.MaxValue - b ? long.MaxValue : a + b;
        private static long Sum(CraftOutputAttribution binding, IEnumerable<LoadoutCount> rows, long total)
        {
            foreach (var row in rows ?? Array.Empty<LoadoutCount>())
            {
                if (row == null || !row.Item.Equals(binding.Output)) throw new InvalidOperationException("Tagged output state changed; exact progress unavailable.");
                total = Add(total, row.Count);
            }
            return total;
        }
    }
}
