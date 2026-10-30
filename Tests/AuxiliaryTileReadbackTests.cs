using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class AuxiliaryTileReadbackTests
{
    public static void Run()
    {
        var target = new CompositeStorageReader.Target("container:" + PositionKey.Pack(1, 4, 2), 123456);
        byte[] Read(byte[] data) => CompositeStorageReader.Read(new MemoryStream(data), 0, 0, new[] { target },
            r => CompositeStorageReader.SkipItem(r, _ => false))[target.Identity];
        var expected = Read(CompositeStorageTests.Body());
        foreach (int kind in new[] { 17, 18, 19, 21 })
        {
            Check(Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, kind), extraTiles: 1)).SequenceEqual(expected), "Inspected neighbor type " + kind + " before storage preserves contents.");
            Check(Read(CompositeStorageTests.Body(following: w => Neighbor(w, kind), extraTiles: 1)).SequenceEqual(expected), "Inspected neighbor type " + kind + " after storage preserves contents.");
            Check(Read(CompositeStorageTests.Body(preference: true, preceding: w => Neighbor(w, kind), extraTiles: 1)).SequenceEqual(expected), "Neighbor type " + kind + " composes with saved preferences.");
            Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, kind, local: 19), extraTiles: 1)), "Unsupported neighbor local version rejected.");
            Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, kind, x: 1), extraTiles: 1)), "Neighbor cannot occupy storage position.");
            var data = CompositeStorageTests.Body(following: w => Neighbor(w, kind), extraTiles: 1);
            for (int cut = 1; cut <= 20; cut++)
            {
                var partial = data.Take(data.Length - cut).ToArray();
                Reject<EndOfStreamException>(() => Read(partial), "Truncated trailing auxiliary payload refused for type " + kind + ", cut " + cut);
            }
        }
        foreach (byte trigger in new byte[] { 0, 1, 2, 3, 4 })
            Check(Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 19, trigger: trigger), extraTiles: 1)).SequenceEqual(expected), "Inspected trigger type " + trigger + " aligns correctly.");
        Check(Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 19, owner: 0), extraTiles: 1)).SequenceEqual(expected), "Null motion owner consumes only its presence flag.");
        Check(Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 17, owner: 0), following: w => Neighbor(w, 21, x: 4), extraTiles: 2)).SequenceEqual(expected), "Range and melee traps may surround storage.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 19, trigger: 5), extraTiles: 1)), "Unknown trigger enum refused.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 19, owner: 2), extraTiles: 1)), "Malformed motion owner flag refused.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 17, trapVersion: 17), extraTiles: 1)), "Trap subclass local version is independently checked.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 21, owner: 2), extraTiles: 1)), "Malformed trap owner flag refused.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 19, longOwner: true), extraTiles: 1)), "Oversized owner identifier refused without parsing native identity.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Neighbor(w, 20), extraTiles: 1)), "Uninspected sleeper TE remains unsupported.");
    }
    private static void Neighbor(BinaryWriter w, int kind, int x = 3, ushort local = 18, byte trigger = 3,
        byte owner = 1, ushort trapVersion = 18, bool longOwner = false)
    {
        w.Write(kind); w.Write((ushort)19); w.Write(x); w.Write(4); w.Write(2); w.Write(0L);
        if (kind == 18)
        {
            w.Write(local); w.Write(1f); w.Write(10f); w.Write(new byte[] { 255, 128, 64, 255 });
            w.Write((byte)2); w.Write(45f); w.Write((byte)0); w.Write((byte)0); w.Write(1f); w.Write(0f); return;
        }
        w.Write(1); w.Write(true); w.Write((byte)3); w.Write((byte)0);
        w.Write(-9999); w.Write(-9999); w.Write(-9999); w.Write(0f); w.Write(0f); w.Write(local);
        if (kind == 17 || kind == 21) w.Write(trapVersion);
        else { w.Write(trigger); if (trigger != 3) return; }
        w.Write(owner);
        if (owner != 0) { w.Write((byte)0); w.Write("Steam"); w.Write(longOwner ? new string('x', 4097) : "fixture-owner"); }
    }
}
