using System;
using System.IO;
using System.Text;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Crafting
{
    // Progress metadata only: never authorizes collection, grants, refunds or replay.
    public sealed class CraftOutputAttribution
    {
        public Guid World { get; }
        public Guid Controller { get; }
        public LoadoutItem Output { get; }
        public int PerCraft { get; }
        public CraftOutputAttribution(Guid world, Guid controller, LoadoutItem output, int perCraft)
        {
            if (world == Guid.Empty || controller == Guid.Empty || output == null || output.Key.ToArray().Length == 0 || perCraft < 1)
                throw new ArgumentException("Invalid craft output attribution.");
            World = world; Controller = controller; Output = output; PerCraft = perCraft;
        }
        internal void Write(BinaryWriter w)
        {
            w.Write(World.ToByteArray()); w.Write(Controller.ToByteArray()); w.Write(Output.ItemName);
            var key = Output.Key.ToArray(); w.Write(key.Length); w.Write(key); w.Write(PerCraft);
        }
        internal static CraftOutputAttribution Read(BinaryReader r)
        {
            try
            {
                var world = new Guid(Exact(r, 16)); var controller = new Guid(Exact(r, 16));
                uint length = 0; bool ended = false;
                for (int i = 0; i < 5; i++)
                {
                    byte b = r.ReadByte(); if (i == 4 && b > 7) throw new InvalidDataException("Invalid attribution text length.");
                    length |= (uint)(b & 127) << (i * 7);
                    if ((b & 128) == 0) { ended = true; break; }
                }
                if (!ended || length > 1024) throw new InvalidDataException("Oversized attribution text.");
                string name = new UTF8Encoding(false, true).GetString(Exact(r, (int)length));
                int size = r.ReadInt32(); if (size < 1 || size > LoadoutItem.MaxKeyBytes) throw new InvalidDataException("Invalid attribution key size.");
                return new CraftOutputAttribution(world, controller, new LoadoutItem(name, new ItemKey(Exact(r, size))), r.ReadInt32());
            }
            catch (ArgumentException e) { throw new InvalidDataException("Invalid craft attribution.", e); }
        }
        private static byte[] Exact(BinaryReader r, int size)
        { var bytes = r.ReadBytes(size); if (bytes.Length != size) throw new EndOfStreamException(); return bytes; }
    }
}
