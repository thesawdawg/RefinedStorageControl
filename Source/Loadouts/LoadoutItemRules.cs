using System;
using System.IO;

namespace RefinedStorageControl.Loadouts
{
    public static class LoadoutItemRules
    {
        public static bool Allows(bool canStack, int maxStack, bool hasQuality, bool disk, bool equipment)
            => canStack && maxStack > 1 && !hasQuality && !disk && !equipment;
        // Header identity only. The game adapter must ALSO validate the entire bounded item format.
        public static bool HasCanonicalType(LoadoutItem item, Func<int, string> canonicalName)
        {
            if (item == null || canonicalName == null) return false;
            using (var r = new BinaryReader(new MemoryStream(item.Key.ToArray())))
            {
                if (r.BaseStream.Length < 4 || r.ReadByte() != 9) return false;
                byte flags = r.ReadByte(); if ((flags & ~3) != 0) return false;
                int type = r.ReadUInt16() + ((flags & 1) != 0 ? 65536 : 0);
                return string.Equals(canonicalName(type), item.ItemName, StringComparison.Ordinal);
            }
        }
    }
}
