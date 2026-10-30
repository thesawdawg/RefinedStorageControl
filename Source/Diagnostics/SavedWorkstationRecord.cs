using System;
using System.IO;

namespace RefinedStorageControl.Diagnostics
{
    // Skip only inspected native workstation50 / queue2 / recipe1 / completion1 persistency.
    // This does not load recipes, instantiate a station, or promote its inventory to a provider.
    public static class SavedWorkstationRecord
    {
        public static void Skip(BinaryReader r, Action<BinaryReader> item)
        {
            if (r.ReadByte() != 50 || item == null) throw new InvalidDataException("Unsupported saved workstation.");
            Bytes(r, 8);
            for (int a = 0; a < 4; a++) Stacks(r, item);
            int queue = r.ReadByte();
            for (int q = 0; q < queue; q++)
            {
                if (r.ReadUInt16() != 2) throw new InvalidDataException("Unsupported saved station queue.");
                Bytes(r, 2); Bool(r); Bytes(r, 4);
                if (Bool(r)) { item(r); Bytes(r, 2); }
                Bytes(r, 9);
                if (Bool(r))
                {
                    if (r.ReadUInt16() != 1) throw new InvalidDataException("Unsupported saved recipe.");
                    Bytes(r, 8); Bool(r); Bytes(r, 8); Text(r);
                    int ingredients = r.ReadInt32();
                    if (ingredients < 0 || ingredients > 256) throw new InvalidDataException("Invalid saved ingredient count.");
                    for (int i = 0; i < ingredients; i++) Stack(r, item);
                }
            }
            int completed = r.ReadInt16();
            if (completed < 0 || completed > 1024) throw new InvalidDataException("Invalid saved station completions.");
            for (int i = 0; i < completed; i++)
            {
                if (r.ReadUInt16() != 1) throw new InvalidDataException("Unsupported saved crafting completion.");
                Bytes(r, 4); Stack(r, item); Text(r); Bytes(r, 6); Text(r);
            }
            Bool(r); Bytes(r, 4); Bytes(r, r.ReadByte() * 4); Bool(r); Stacks(r, item);
        }
        private static void Stacks(BinaryReader r, Action<BinaryReader> item)
        { int count = r.ReadByte(); for (int i = 0; i < count; i++) Stack(r, item); }
        private static void Stack(BinaryReader r, Action<BinaryReader> item) { if (r.ReadUInt16() != 0) item(r); }
        private static bool Bool(BinaryReader r)
        { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid saved boolean."); return b == 1; }
        private static void Bytes(BinaryReader r, int count)
        { if (count < 0 || r.ReadBytes(count).Length != count) throw new EndOfStreamException(); }
        private static void Text(BinaryReader r)
        {
            uint n = 0; int shift = 0; byte b;
            do { b = r.ReadByte(); if (shift >= 28 && b > 7) throw new InvalidDataException("Invalid saved text length."); n |= (uint)(b & 127) << shift; shift += 7; } while ((b & 128) != 0);
            if (n > 4096) throw new InvalidDataException("Oversized saved station text."); Bytes(r, (int)n);
        }
    }
}
