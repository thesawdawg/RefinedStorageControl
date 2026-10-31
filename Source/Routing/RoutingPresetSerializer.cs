using System;
using System.IO;
using System.Linq;
using System.Text;

namespace RefinedStorageControl.Routing
{
    public static class RoutingPresetSerializer
    {
        public const int Version = 1, MaxFileBytes = 16 << 20;
        private static readonly byte[] Magic = { (byte)'R', (byte)'S', (byte)'C', (byte)'P' };
        public static void Write(BinaryWriter writer, RoutingPresetStore store)
        {
            if (writer == null || store == null) throw new ArgumentNullException();
            var entries = store.Entries.ToArray();
            writer.Write(Magic); writer.Write(Version); writer.Write(store.World.ToByteArray()); writer.Write(entries.Length);
            foreach (var e in entries)
            {
                var p = e.Value; writer.Write(e.Key); writer.Write(p.Id.ToByteArray()); writer.Write(p.Revision); writer.Write(p.Name);
                writer.Write(p.Rule.Priority); writer.Write((int)p.Rule.Mode); writer.Write(p.Rule.Names.Count);
                foreach (var n in p.Rule.Names) writer.Write(n);
            }
        }
        public static RoutingPresetStore Read(BinaryReader reader, Guid expectedWorld)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader));
            if (expectedWorld == Guid.Empty) throw new ArgumentException("Missing preset world.");
            byte[] bytes = reader.ReadBytes(MaxFileBytes + 1);
            if (bytes.Length > MaxFileBytes) throw new InvalidDataException("Oversized preset file.");
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (!Exact(r, 4).SequenceEqual(Magic) || r.ReadInt32() != Version) throw new InvalidDataException("Unknown preset format.");
                    var world = new Guid(Exact(r, 16));
                    if (world != expectedWorld) throw new InvalidDataException("Preset file belongs to another world.");
                    var store = new RoutingPresetStore(world); int count = Count(r, RoutingPresetStore.MaxPresets);
                    for (int i = 0; i < count; i++)
                    {
                        string actor = Text(r, 1024); var id = new Guid(Exact(r, 16)); long revision = r.ReadInt64(); var name = Text(r, 160);
                        int priority = r.ReadInt32(); var mode = (FilterMode)r.ReadInt32(); int n = Count(r, RoutingRule.MaxNames);
                        var names = new string[n]; for (int j = 0; j < n; j++) names[j] = Text(r, 1024);
                        store.AddLoaded(actor, id, revision, name, new RoutingRule(priority, mode, names));
                    }
                    if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing preset data.");
                    return store;
                }
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is InvalidOperationException)
            { throw new InvalidDataException("Invalid preset data.", e); }
        }
        private static byte[] Exact(BinaryReader r, int n)
        { var bytes = r.ReadBytes(n); if (bytes.Length != n) throw new EndOfStreamException(); return bytes; }
        private static int Count(BinaryReader r, int max)
        { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid preset count."); return n; }
        private static string Text(BinaryReader r, int max)
        {
            uint length = 0;
            for (int i = 0; i < 5; i++)
            {
                byte b = r.ReadByte(); if (i == 4 && b > 15) throw new InvalidDataException("Invalid text length.");
                length |= (uint)(b & 127) << (7 * i);
                if ((b & 128) == 0)
                {
                    if (length > max) throw new InvalidDataException("Oversized preset text.");
                    return new UTF8Encoding(false, true).GetString(Exact(r, (int)length));
                }
            }
            throw new InvalidDataException("Invalid preset text.");
        }
    }
}
