using System;
using System.IO;

namespace RefinedStorageControl.Diagnostics
{
    // Inspected PreferenceTracker layout: player id, optional toolbelt/equipment/bag arrays.
    // These are preferences, not container stock. Validate/skip them without constructing native objects.
    public static class SavedInventoryPreferences
    {
        public const int EntryLimit = 4096;
        public static void Skip(BinaryReader reader, Action<BinaryReader> readItem)
        {
            if (reader == null || readItem == null || !reader.BaseStream.CanSeek
                || reader.BaseStream.Length - reader.BaseStream.Position > ProviderMutationEvidence.SnapshotLimit)
                throw new InvalidDataException("Invalid saved preference request.");
            reader.ReadInt32(); int entries = 0;
            for (int group = 0; group < 3; group++)
            {
                if (!Bool(reader)) continue;
                int count = reader.ReadUInt16();
                if (entries > EntryLimit - count) throw new InvalidDataException("Saved preference entry limit exceeded.");
                entries += count;
                for (int i = 0; i < count; i++)
                {
                    bool hasItem = group == 1 ? Bool(reader) : reader.ReadUInt16() != 0;
                    if (!hasItem) continue;
                    long start = reader.BaseStream.Position; readItem(reader);
                    if (reader.BaseStream.Position <= start || reader.BaseStream.Position > reader.BaseStream.Length)
                        throw new InvalidDataException("Invalid saved preference item boundary.");
                }
            }
        }
        private static bool Bool(BinaryReader reader)
        { byte value = reader.ReadByte(); if (value > 1) throw new InvalidDataException("Invalid preference presence flag."); return value == 1; }
    }
}
