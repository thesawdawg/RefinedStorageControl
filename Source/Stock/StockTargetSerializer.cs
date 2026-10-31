using System;
using System.IO;
using System.Linq;
using System.Text;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Stock
{
    public static class StockTargetSerializer
    {
        public const int Version = 1, MaxFileBytes = 16 << 20;
        private static readonly byte[] Magic = { 82, 83, 67, 75 }; // RSCK: personal keep-stock metadata, never inventory.
        public static void Write(BinaryWriter w, StockTargetStore store)
        {
            if (w == null || store == null) throw new ArgumentNullException();
            var entries = store.Entries.ToArray();
            w.Write(Magic); w.Write(Version); w.Write(store.World.ToByteArray()); w.Write(entries.Length);
            foreach (var s in entries)
            {
                w.Write(s.Actor); w.Write(s.Controller.ToByteArray()); w.Write(s.Revision); w.Write(s.Lines.Count);
                foreach (var line in s.Lines)
                {
                    w.Write(line.Item.ItemName); var key = line.Item.Key.ToArray(); w.Write(key.Length); w.Write(key); w.Write(line.Target);
                }
            }
        }
        public static StockTargetStore Read(BinaryReader reader, Guid world)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader));
            if (world == Guid.Empty) throw new ArgumentException("Missing target world.");
            var bytes = reader.ReadBytes(MaxFileBytes + 1);
            if (bytes.Length > MaxFileBytes) throw new InvalidDataException("Oversized target metadata.");
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (!Exact(r, 4).SequenceEqual(Magic) || r.ReadInt32() != Version || new Guid(Exact(r, 16)) != world)
                        throw new InvalidDataException("Unknown or wrong-world target metadata.");
                    var store = new StockTargetStore(world); int count = Count(r, StockTargetStore.MaxSets);
                    for (int i = 0; i < count; i++)
                    {
                        string actor = Text(r, 1024); var controller = new Guid(Exact(r, 16)); long revision = r.ReadInt64();
                        var lines = new LoadoutLine[Count(r, StockTargetStore.MaxLines)];
                        for (int j = 0; j < lines.Length; j++)
                        {
                            string name = Text(r, 1024); int n = Count(r, LoadoutItem.MaxKeyBytes);
                            if (n == 0) throw new InvalidDataException("Empty target item reference.");
                            var key = new ItemKey(Exact(r, n)); lines[j] = new LoadoutLine(new LoadoutItem(name, key), r.ReadInt32());
                        }
                        store.AddLoaded(actor, controller, revision, lines);
                    }
                    if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing target metadata.");
                    return store;
                }
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is InvalidOperationException)
            { throw new InvalidDataException("Invalid target metadata.", e); }
        }
        private static byte[] Exact(BinaryReader r, int n)
        { var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        private static int Count(BinaryReader r, int max)
        { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid target count."); return n; }
        private static string Text(BinaryReader r, int max)
        {
            uint n = 0;
            for (int i = 0; i < 5; i++)
            {
                byte b = r.ReadByte(); if (i == 4 && b > 7) throw new InvalidDataException("Invalid target string length.");
                n |= (uint)(b & 127) << (7 * i);
                if ((b & 128) == 0) { if (n > max) throw new InvalidDataException("Oversized target text."); return new UTF8Encoding(false, true).GetString(Exact(r, (int)n)); }
            }
            throw new InvalidDataException("Invalid target text.");
        }
    }
}
