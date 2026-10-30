using System;
using System.IO;

namespace RefinedStorageControl.Diagnostics
{
    public enum SavedEntityKind { Unknown, Generic, Item, FallingBlock, FallingBlocks, FallingTree, Drone }
    public static class SavedEntityRecord
    {
        // Inspected EntityCreationData38, persistency only. Opaque bags/entity blobs are NOT storage providers.
        public static void Skip(BinaryReader r, Func<int, SavedEntityKind> classify, Action<BinaryReader> readItem)
        {
            if (r.ReadByte() != 38 || classify == null || readItem == null) throw new InvalidDataException("Unsupported saved entity format.");
            var kind = classify(r.ReadInt32());
            if (kind == SavedEntityKind.Unknown) throw new InvalidDataException("Unknown/player saved entity class.");
            Bytes(r, 4 + 4 + 24); Bool(r);
            if (r.ReadInt32() != 4) throw new InvalidDataException("Unsupported entity body-damage version.");
            Bytes(r, 8);
            if (Bool(r))
            {
                if (r.ReadInt32() != 11 || r.ReadInt32() != 6) throw new InvalidDataException("Unsupported entity stats version.");
                Bytes(r, 20);
            }
            Bytes(r, 2);
            if (Bool(r)) { int size = r.ReadInt32(); if (size < 0 || size > 128 * 1024) throw new InvalidDataException("Entity bag blob limit."); Bytes(r, size); }
            Bytes(r, 14 + 1);
            switch (kind)
            {
                case SavedEntityKind.Item:
                    Bytes(r, 8); if (r.ReadUInt16() != 0) readItem(r); Bytes(r, 1); break;
                case SavedEntityKind.FallingBlock: Bytes(r, 12); break;
                case SavedEntityKind.FallingBlocks:
                    int count = r.ReadInt32(); if (count < 0 || count > 4096) throw new InvalidDataException("Falling block count limit.");
                    Bytes(r, count * 24); break;
                case SavedEntityKind.FallingTree: Bytes(r, 24); break;
            }
            Bytes(r, r.ReadUInt16()); // serialized entity data, not an executable native entity
            if (Bool(r)) throw new InvalidDataException("Trader payload remains unsupported.");
            if (kind == SavedEntityKind.Drone) Bytes(r, 8);
            Bytes(r, 4 + 8 + 16); // stress and request provenance
        }
        private static bool Bool(BinaryReader r)
        { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid entity flag."); return b == 1; }
        private static void Bytes(BinaryReader r, int count)
        { if (count < 0 || count > r.BaseStream.Length - r.BaseStream.Position) throw new EndOfStreamException(); r.BaseStream.Position += count; }
    }
}
