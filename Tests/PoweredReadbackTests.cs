using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class PoweredReadbackTests
{
    public static void Run()
    {
        string id = "container:" + PositionKey.Pack(1, 4, 2);
        var target = new CompositeStorageReader.Target(id, 123456);
        byte[] Read(byte[] data) => CompositeStorageReader.Read(new MemoryStream(data), 0, 0, new[] { target },
            r => CompositeStorageReader.SkipItem(r, _ => false))[id];
        var expected = Read(CompositeStorageTests.Body());
        Check(Read(CompositeStorageTests.Body(preceding: w => Power(w), extraTiles: 1)).SequenceEqual(expected), "Saved relay preceding storage no longer blocks physical readback.");
        Check(Read(CompositeStorageTests.Body(following: w => Power(w), extraTiles: 1)).SequenceEqual(expected), "Saved powered block after storage must be parsed without altering contents.");
        Check(Read(CompositeStorageTests.Body(preceding: w => Power(w, tileType: 16, powerType: 5), extraTiles: 1)).SequenceEqual(expected), "Saved generator/source can share a storage chunk without interpreting fuel as inventory.");
        foreach (byte kind in new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 })
            Check(Read(CompositeStorageTests.Body(preceding: w => Power(w, powerType: kind), extraTiles: 1)).SequenceEqual(expected), "Inspected power enum value " + kind + " preserves saved content boundaries.");
        Check(Read(CompositeStorageTests.Body(preceding: w => Power(w, wires: 255), extraTiles: 1)).SequenceEqual(expected), "Maximum byte-sized wire list is skipped without allocations.");
        Check(Read(CompositeStorageTests.Body(preceding: w => Power(w), following: w => Power(w, tileType: 16, x: 4, powerType: 7), extraTiles: 2)).SequenceEqual(expected), "Powered and battery/source neighbors can surround storage.");
        Check(Read(CompositeStorageTests.Body(preference: true, preceding: w => Power(w), extraTiles: 1)).SequenceEqual(expected), "Powered neighbors and preference-bearing storage compose without inventory copies.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, baseVersion: 18), extraTiles: 1)), "Legacy powered base format remains unsupported.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, payloadVersion: 2), extraTiles: 1)), "Unknown powered payload version cannot shift following storage.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, derivedVersion: 19), extraTiles: 1)), "Unknown powered local version remains unsupported.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, placed: 2), extraTiles: 1)), "Malformed saved placement flag refused.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, powerType: 12), extraTiles: 1)), "Unknown power item enum refused.");
        Reject<EndOfStreamException>(() => Read(CompositeStorageTests.Body(following: w => Power(w, tileType: 17), extraTiles: 1)), "Range trap cannot omit its extra subclass payload.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, x: 1), extraTiles: 1)), "A powered node cannot occupy the requested storage position.");
        Reject<InvalidDataException>(() => Read(CompositeStorageTests.Body(preceding: w => Power(w, x: 5), extraTiles: 1)), "Powered entity referring to air cannot be skipped as valid.");
        var body = CompositeStorageTests.Body(following: w => Power(w), extraTiles: 1);
        for (int n = 1; n <= 53; n++)
        {
            var truncated = body.Take(body.Length - n).ToArray();
            Reject<EndOfStreamException>(() => Read(truncated), "Truncated trailing powered record remains uncertain at " + n + " bytes.");
        }
    }
    private static void Power(BinaryWriter w, int tileType = 15, int x = 3, ushort baseVersion = 19,
        int payloadVersion = 1, byte placed = 1, byte powerType = 9, byte wires = 0, ushort derivedVersion = 18)
    {
        w.Write(tileType); w.Write(baseVersion); w.Write(x); w.Write(4); w.Write(2); w.Write(0L);
        w.Write(payloadVersion); w.Write(placed); w.Write(powerType); w.Write(wires);
        for (int i = 0; i < wires; i++) { w.Write(i); w.Write(5); w.Write(-i); }
        w.Write(-9999); w.Write(-9999); w.Write(-9999); w.Write(1f); w.Write(2f); w.Write(derivedVersion);
    }
}
