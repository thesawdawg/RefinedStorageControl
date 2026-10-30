using System;
using System.Collections.Generic;
using System.IO;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Loadouts
{
    public sealed class LoadoutBackpackItem
    {
        public ItemKey Key { get; }
        public int Count { get; }
        internal LoadoutBackpackItem(ItemKey key, int count) { Key = key; Count = count; }
    }
    // Read-only Bag2/Grid2 snapshot for metadata selection, NEVER recovery/withdrawal authority.
    public static class LoadoutBackpackReader
    {
        public const int MaxBytes = 1 << 20;
        public static LoadoutBackpackItem[] Read(byte[] bytes, Action<BinaryReader> readItem)
        {
            if (bytes == null || bytes.Length > MaxBytes || readItem == null) throw new InvalidDataException("Unavailable backpack snapshot.");
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (r.ReadByte() != 2 || r.ReadUInt16() != 2) throw new InvalidDataException("Unsupported backpack version.");
                int width = r.ReadInt32(), height = r.ReadInt32(), slots = r.ReadInt16();
                if (width < 0 || height < 0 || slots < 0 || slots > 4096 || (long)width * height != slots) throw new InvalidDataException("Invalid backpack grid.");
                var result = new List<LoadoutBackpackItem>();
                for (int i = 0; i < slots; i++)
                {
                    int count = r.ReadUInt16(); if (count == 0) continue;
                    long start = r.BaseStream.Position; readItem(r); long end = r.BaseStream.Position, length = end - start;
                    if (length <= 0 || end > bytes.Length) throw new InvalidDataException("Invalid backpack item boundary.");
                    if (length <= LoadoutItem.MaxKeyBytes)
                    {
                        r.BaseStream.Position = start; var key = new ItemKey(LoadoutWire.Bytes(r, (int)length));
                        result.Add(new LoadoutBackpackItem(key, count));
                    }
                    r.BaseStream.Position = end;
                }
                if (LoadoutWire.Bool(r))
                {
                    uint locks = 0; int shift = 0; byte b;
                    do { b = r.ReadByte(); if (shift >= 28 && b > 7) throw new InvalidDataException("Invalid backpack locks."); locks |= (uint)(b & 127) << shift; shift += 7; } while ((b & 128) != 0);
                    if (locks > 4096) throw new InvalidDataException("Too many backpack locks.");
                    LoadoutWire.Bytes(r, ((int)locks + 7) / 8);
                }
                if (LoadoutWire.Bool(r)) SavedInventoryPreferences.Skip(r, readItem);
                r.ReadUInt64(); LoadoutWire.Bool(r);
                if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing backpack snapshot data.");
                return result.ToArray();
            }
        }
    }
}
