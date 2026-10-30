using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class SavedWorkstationTests
{
    public static void Run()
    {
        var payload = Body();
        Check(Read(payload) == payload.Length, "Modern workstation with active recipe, repair item and XP completion is consumed without instantiation.");
        foreach (int n in new[] { 0, 1, 8, 40, payload.Length - 1 })
            Reject<EndOfStreamException>(() => Read(payload.Take(n).ToArray()), "Truncated station payload stays unproven.");
        Reject<InvalidDataException>(() => Read(Body(version: 49)), "Legacy workstation cannot cross the modern decoder boundary.");
        Reject<InvalidDataException>(() => Read(Body(queueVersion: 1)), "Unknown queue encoding remains unsupported.");
        Reject<InvalidDataException>(() => Read(Body(recipeVersion: 2)), "Unknown recipe encoding remains unsupported.");
        Reject<InvalidDataException>(() => Read(Body(completeVersion: 2)), "Unknown completion encoding remains unsupported.");
        Reject<InvalidDataException>(() => Read(Body(ingredients: -1)), "Negative saved station ingredient counts refuse.");
        Reject<InvalidDataException>(() => Read(Body(ingredients: 257)), "Large saved station ingredient counts refuse before allocation.");
        var baseline = Decode(CompositeStorageTests.Body());
        foreach (int type in new[] { 12, 20 })
        {
            Action<BinaryWriter> neighbor = w => { w.Write(type); w.Write((ushort)19); w.Write(3); w.Write(4); w.Write(2); w.Write(0L);
                if (type == 12) w.Write(payload); else { w.Write((ushort)18); w.Write(new byte[12]); } };
            Check(Decode(CompositeStorageTests.Body(preceding: neighbor, extraTiles: 1)).SequenceEqual(baseline), "Station/sleeper before storage does not change requested provider contents.");
            Check(Decode(CompositeStorageTests.Body(following: neighbor, extraTiles: 1)).SequenceEqual(baseline), "Station/sleeper after storage does not shift the chunk boundary.");
        }
    }
    private static byte[] Decode(byte[] b) => CompositeStorageReader.Read(new MemoryStream(b), 0, 0,
        new[] { new CompositeStorageReader.Target(CompositeStorageTests.Identity, CompositeStorageTests.Feature) }, Item)[CompositeStorageTests.Identity];
    private static void Item(BinaryReader r) => CompositeStorageReader.SkipItem(r, _ => false);
    private static long Read(byte[] b) { using (var r = new BinaryReader(new MemoryStream(b))) { SavedWorkstationRecord.Skip(r, Item); return r.BaseStream.Position; } }
    private static void Stack(BinaryWriter w) { w.Write((ushort)2); w.Write(CompositeStorageTests.Item()); }
    private static byte[] Body(byte version = 50, ushort queueVersion = 2, ushort recipeVersion = 1, ushort completeVersion = 1, int ingredients = 1)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(version); w.Write(0L);
            for (int i = 0; i < 4; i++) { w.Write((byte)1); Stack(w); }
            w.Write((byte)1); w.Write(queueVersion); w.Write((short)1); w.Write(true); w.Write(2f); w.Write(true);
            w.Write(CompositeStorageTests.Item()); w.Write((ushort)3); w.Write((byte)1); w.Write(4); w.Write(5f); w.Write(true);
            w.Write(recipeVersion); w.Write(1); w.Write(2); w.Write(false); w.Write(3f); w.Write(4); w.Write("workbench"); w.Write(ingredients);
            if (ingredients == 1) Stack(w);
            w.Write((short)1); w.Write(completeVersion); w.Write(6); Stack(w); w.Write("recipe"); w.Write(7); w.Write((ushort)1); w.Write("scrap");
            w.Write(true); w.Write(2f); w.Write((byte)2); w.Write(1f); w.Write(2f); w.Write(true); w.Write((byte)1); Stack(w);
            w.Flush(); return s.ToArray();
        }
    }
}
