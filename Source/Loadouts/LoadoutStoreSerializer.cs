using System;
using System.IO;
using System.Linq;
using System.Text;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Loadouts
{
    public static class LoadoutStoreSerializer
    {
        public const int MaxFileBytes = 16 << 20;
        private const int Magic = 0x5243534c; // RSCL
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        public static void Write(BinaryWriter writer, LoadoutStore store)
        {
            writer.Write(Magic); writer.Write(1); writer.Write(store.WorldId.ToByteArray()); writer.Write(store.Owners.Count);
            foreach (var owner in store.Owners.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                writer.Write(owner.Key); writer.Write(owner.Value.Count);
                foreach (var p in owner.Value.Values.OrderBy(p => p.Id))
                {
                    writer.Write(p.Id.ToByteArray()); writer.Write(p.Name); writer.Write(p.Revision); writer.Write(p.Lines.Count);
                    foreach (var line in p.Lines)
                    { writer.Write(line.Item.ItemName); var key = line.Item.Key.ToArray(); writer.Write(key.Length); writer.Write(key); writer.Write(line.Target); }
                }
            }
        }
        public static LoadoutStore Read(BinaryReader r, Guid world, int maxProfiles = 20, int maxLines = 40)
        {
            if (!r.BaseStream.CanSeek || r.BaseStream.Length - r.BaseStream.Position > MaxFileBytes
                || r.ReadInt32() != Magic || r.ReadInt32() != 1 || new Guid(Bytes(r, 16)) != world)
                throw new InvalidDataException("Unsupported loadout file or world.");
            var store = new LoadoutStore(world, maxProfiles, maxLines); int players = Count(r, LoadoutStore.MaxPlayers);
            for (int a = 0; a < players; a++)
            {
                string owner = Text(r, 1024); LoadoutStore.Actor(owner);
                if (store.Owners.ContainsKey(owner)) throw new InvalidDataException("Duplicate loadout player.");
                int profiles = Count(r, LoadoutStore.HardProfilesPerPlayer);
                if (profiles == 0) throw new InvalidDataException("Empty saved loadout player.");
                for (int p = 0; p < profiles; p++)
                {
                    var s = new LoadoutStore.State { Id = new Guid(Bytes(r, 16)), Name = Text(r, 160), Revision = r.ReadInt64() };
                    int lines = Count(r, LoadoutStore.HardLinesPerProfile);
                    for (int i = 0; i < lines; i++)
                    {
                        string name = Text(r, 1024); int length = Count(r, LoadoutItem.MaxKeyBytes);
                        if (length == 0) throw new InvalidDataException("Empty saved item reference.");
                        var item = new LoadoutItem(name, new ItemKey(Bytes(r, length)));
                        s.Lines.Add(new LoadoutLine(item, r.ReadInt32()));
                    }
                    store.AddLoaded(owner, s);
                }
            }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing loadout data.");
            store.Dirty = false; return store;
        }
        private static int Count(BinaryReader r, int max)
        { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Saved loadout limit exceeded."); return n; }
        private static byte[] Bytes(BinaryReader r, int length)
        { var b = r.ReadBytes(length); if (b.Length != length) throw new EndOfStreamException(); return b; }
        private static string Text(BinaryReader r, int max)
        {
            uint n = 0; int shift = 0; byte b;
            do { b = r.ReadByte(); if (shift >= 28 && b > 7) throw new InvalidDataException("Invalid loadout string length."); n |= (uint)(b & 127) << shift; shift += 7; } while ((b & 128) != 0);
            if (n > max) throw new InvalidDataException("Oversized loadout string.");
            return Utf8.GetString(Bytes(r, (int)n));
        }
    }
}
