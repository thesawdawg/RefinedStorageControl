using System;
using System.Collections.Generic;
using System.Linq;

namespace RefinedStorageControl.Loadouts
{
    public sealed class LoadoutCount
    {
        public LoadoutItem Item { get; }
        public long Count { get; }
        public LoadoutCount(LoadoutItem item, long count)
        { Item = item ?? throw new ArgumentNullException(nameof(item)); if (count < 0) throw new ArgumentOutOfRangeException(nameof(count)); Count = count; }
    }
    public sealed class LoadoutShortage
    {
        public LoadoutLine Line { get; }
        public long Held { get; }
        public long Available { get; }
        public int Missing { get; }
        public int AvailableForShortage { get; }
        public bool Resolved { get; }
        internal LoadoutShortage(LoadoutLine line, long held, long available, bool resolved)
        {
            Line = line; Held = held; Resolved = resolved; Available = resolved ? available : 0;
            Missing = held >= line.Target ? 0 : line.Target - (int)held;
            AvailableForShortage = resolved ? (int)Math.Min(Missing, Available) : 0;
        }
    }
    public static class LoadoutPreview
    {
        // Caller supplies backpack ONLY and currently authorized stock. Estimates reserve and mutate nothing.
        public static LoadoutShortage[] Build(LoadoutProfile profile, IEnumerable<LoadoutCount> backpack,
            IEnumerable<LoadoutCount> accessibleStock, Func<LoadoutItem, bool> resolve)
        {
            if (profile == null || resolve == null) throw new ArgumentNullException();
            var held = Totals(backpack); var stock = Totals(accessibleStock);
            return profile.Lines.Select(line => new LoadoutShortage(line, held.TryGetValue(line.Item, out var h) ? h : 0,
                stock.TryGetValue(line.Item, out var s) ? s : 0, resolve(line.Item))).ToArray();
        }
        private static Dictionary<LoadoutItem, long> Totals(IEnumerable<LoadoutCount> source)
        {
            var result = new Dictionary<LoadoutItem, long>();
            foreach (var entry in source ?? Array.Empty<LoadoutCount>())
            {
                if (entry == null) throw new ArgumentException("Missing loadout count.");
                result.TryGetValue(entry.Item, out long prior);
                result[entry.Item] = prior > long.MaxValue - entry.Count ? long.MaxValue : prior + entry.Count;
            }
            return result;
        }
    }
}
