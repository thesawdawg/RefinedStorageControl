using System;
using System.Collections.Generic;

namespace RefinedStorageControl.Storage
{
    // items.xml is parsed before item_modifiers.xml. Inserting new disk items
    // there otherwise shifts unrecorded native modifier ids in existing saves.
    // Only partition the native allocator's UNASSIGNED list; recorded ids win.
    public static class DiskItemAllocation
    {
        private static readonly HashSet<string> Names = new HashSet<string>(StringComparer.Ordinal)
        { "rscDisk1k", "rscDisk10k", "rscDisk100k", "rscDisk250k", "rscDisk500k", "rscDisk1m" };

        public static int Defer<T>(List<T> unassigned, Func<T, string> name)
        {
            if (unassigned == null) throw new ArgumentNullException(nameof(unassigned));
            if (name == null) throw new ArgumentNullException(nameof(name));
            var disks = new List<T>();
            var ordinary = new List<T>();
            foreach (var entry in unassigned)
            {
                var itemName = name(entry);
                if (itemName != null && Names.Contains(itemName)) disks.Add(entry);
                else ordinary.Add(entry);
            }
            if (disks.Count == 0) return 0;
            unassigned.Clear(); unassigned.AddRange(ordinary); unassigned.AddRange(disks);
            return disks.Count;
        }
    }
}
