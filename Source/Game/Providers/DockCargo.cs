using RefinedStorageControl.Logistics;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>Converts between game items and cargo, and decides what may fly (DRONE-D9).</summary>
    internal static class DockCargo
    {
        /// <summary>Storage disks stay out: a disk is a whole store of items with its own custody rules.</summary>
        public static bool Allows(ItemValue item) =>
            item?.ItemClass != null && !item.IsEmpty() && !DiskItems.TryGetTier(item, out _) && !(item.ItemClass is ItemClassQuest);

        /// <summary>Records an item's exact state. The caller has checked <see cref="Allows"/>.</summary>
        public static CargoStack Create(ItemValue item, int count) =>
            new CargoStack(item.ItemClass.GetItemName(), ItemKeys.FromItemValue(item), count, item.ItemClass.MaxCount);

        /// <summary>
        /// Rebuilds the item. Refuses it if this game no longer has the item or its number now means another
        /// one, for example after a mod was removed; such cargo is kept, never turned into something else.
        /// </summary>
        public static bool TryItem(CargoStack cargo, out ItemValue item)
        {
            item = ItemKeys.ToItemValue(cargo.Key);
            return item?.ItemClass != null && item.ItemClass.GetItemName() == cargo.ItemName;
        }

        /// <summary>Returns the text for one cargo row.</summary>
        public static string Label(CargoStack cargo) => Label(cargo, cargo.Count);

        /// <summary>Returns the text for an item with another count.</summary>
        public static string Label(CargoStack cargo, int count)
        {
            if (!TryItem(cargo, out var item))
                return count + " x " + cargo.ItemName + " (unknown item)";
            return count + " x " + item.ItemClass.GetLocalizedItemName() + (item.HasQuality ? " (quality " + item.Quality + ")" : "");
        }
    }
}
