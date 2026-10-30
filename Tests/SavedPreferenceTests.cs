using System;
using System.IO;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class SavedPreferenceTests
{
    public static void Run()
    {
        var empty = Encode(w => { w.Write(123); w.Write(false); w.Write(false); w.Write(false); });
        Check(Read(empty) == empty.Length, "Empty saved preference consumes only player id and presence flags.");
        var all = Encode(w =>
        {
            w.Write(456); w.Write(true); w.Write((ushort)2); w.Write((ushort)0); w.Write((ushort)5); Item(w);
            w.Write(true); w.Write((ushort)2); w.Write(true); Item(w); w.Write(false);
            w.Write(true); w.Write((ushort)1); w.Write((ushort)7); Item(w);
        });
        Check(Read(all) == all.Length, "Toolbelt stack, equipment optional value and bag stack layouts all align exactly.");
        for (int n = 0; n < all.Length; n++)
        {
            var partial = new byte[n]; Array.Copy(all, partial, n);
            Reject<EndOfStreamException>(() => Read(partial), "Truncated preference payload stays uncertain at byte " + n);
        }
        var invalidFlag = (byte[])empty.Clone(); invalidFlag[4] = 2;
        Reject<InvalidDataException>(() => Read(invalidFlag), "Non-boolean group presence rejected.");
        var invalidEquipment = Encode(w => { w.Write(0); w.Write(false); w.Write(true); w.Write((ushort)1); w.Write((byte)2); });
        Reject<InvalidDataException>(() => Read(invalidEquipment), "Non-boolean equipment presence rejected.");
        var large = Encode(w => { w.Write(0); w.Write(true); w.Write((ushort)4097); });
        Reject<InvalidDataException>(() => Read(large), "Oversized preference array refused before allocating entries.");
        var total = Encode(w =>
        {
            w.Write(0); w.Write(true); w.Write((ushort)4096); for (int n = 0; n < 4096; n++) w.Write((ushort)0);
            w.Write(true); w.Write((ushort)1); w.Write(false); w.Write(false);
        });
        Reject<InvalidDataException>(() => Read(total), "Entry cap covers all preference arrays together.");
        var limit = Encode(w =>
        {
            w.Write(0); w.Write(false); w.Write(false); w.Write(true); w.Write((ushort)4096);
            for (int n = 0; n < 4096; n++) w.Write((ushort)0);
        });
        Check(Read(limit) == limit.Length, "Maximum allowed preference count aligns without allocating native items.");
        var withTrailing = new byte[all.Length + 9]; Array.Copy(all, withTrailing, all.Length);
        Check(Read(withTrailing) == all.Length, "Preference reader leaves following grid timestamp/ownership bytes untouched.");
        using (var r = new BinaryReader(new MemoryStream(all)))
            Reject<InvalidDataException>(() => SavedInventoryPreferences.Skip(r, _ => { }), "Item callback must consume the serialized preference value.");
        using (var r = new BinaryReader(new MemoryStream(new byte[ProviderMutationEvidence.SnapshotLimit + 1])))
            Reject<InvalidDataException>(() => SavedInventoryPreferences.Skip(r, SkipItem), "Oversized preference source rejected before decoding.");
        var unknown = Encode(w => { w.Write(0); w.Write(false); w.Write(false); w.Write(true); w.Write((ushort)1); w.Write((ushort)1); w.Write((byte)8); });
        Reject<InvalidDataException>(() => Read(unknown), "Unknown item version inside preferences remains unsupported.");
        Check(Read(all) == all.Length, "Preference validation does not modify or consume shared fixture state.");
    }
    private static long Read(byte[] bytes)
    { using (var r = new BinaryReader(new MemoryStream(bytes, false))) { SavedInventoryPreferences.Skip(r, SkipItem); return r.BaseStream.Position; } }
    private static void SkipItem(BinaryReader r) => CompositeStorageReader.SkipItem(r, _ => false);
    private static byte[] Encode(Action<BinaryWriter> write)
    { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); write(w); w.Flush(); return s.ToArray(); } }
    private static void Item(BinaryWriter w)
    {
        w.Write((byte)9); w.Write((byte)0); w.Write((ushort)50); w.Write(0f); w.Write((ushort)0); w.Write((ushort)0);
        w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((ushort)7); w.Write(false);
    }
}
