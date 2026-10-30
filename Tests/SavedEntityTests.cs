using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class SavedEntityTests
{
    public static void Run()
    {
        foreach (SavedEntityKind kind in new[] { SavedEntityKind.Generic, SavedEntityKind.Item, SavedEntityKind.FallingBlock, SavedEntityKind.FallingBlocks, SavedEntityKind.FallingTree, SavedEntityKind.Drone })
        {
            var bytes = Entity(kind); Check(Read(bytes) == bytes.Length, "Inspected entity kind " + kind + " preserves exact record boundary.");
            for (int cut = 1; cut <= 28; cut++)
            {
                var truncated = bytes.Take(bytes.Length - cut).ToArray();
                Reject<EndOfStreamException>(() => Read(truncated), "Truncated entity trailer rejected.");
            }
        }
        var ordinary = Entity(SavedEntityKind.Generic);
        var unknownVersion = (byte[])ordinary.Clone(); unknownVersion[0] = 37;
        Reject<InvalidDataException>(() => Read(unknownVersion), "Old entity creation format rejected.");
        var unknownClass = (byte[])ordinary.Clone(); Array.Copy(BitConverter.GetBytes(0), 0, unknownClass, 1, 4);
        Reject<InvalidDataException>(() => Read(unknownClass), "Unknown/player entity class cannot be guessed as ordinary creature.");
        Reject<InvalidDataException>(() => Read(Entity(SavedEntityKind.Generic, trader: true)), "Trader-specific payload remains unverified.");
        Reject<InvalidDataException>(() => Read(Entity(SavedEntityKind.Generic, blobSize: 128 * 1024 + 1)), "Oversized entity bag refused without allocation.");
        Reject<InvalidDataException>(() => Read(Entity(SavedEntityKind.FallingBlocks, blocks: 4097)), "Falling block array bound enforced.");
        var target = new CompositeStorageReader.Target("container:" + PositionKey.Pack(1, 4, 2), 123456);
        byte[] Decode(byte[] body) => CompositeStorageReader.Read(new MemoryStream(body), 0, 0, new[] { target },
            SkipItem, r => SavedEntityRecord.Skip(r, Classify, SkipItem))[target.Identity];
        var baseline = Decode(CompositeStorageTests.Body());
        var mixed = CompositeStorageTests.Body(entities: 2, entityRecords: w => { w.Write(Entity(SavedEntityKind.Generic)); w.Write(Entity(SavedEntityKind.Item)); });
        Check(Decode(mixed).SequenceEqual(baseline), "Creature/drop entities do not become storage stock or shift requested tile contents.");
        var malformed = CompositeStorageTests.Body(entities: 1, entityRecords: w => w.Write(unknownVersion));
        Reject<InvalidDataException>(() => Decode(malformed), "Unsupported entity context prevents content promotion without instantiation.");
    }
    private static SavedEntityKind Classify(int id) => id >= 1 && id <= 6 ? (SavedEntityKind)id : SavedEntityKind.Unknown;
    private static void SkipItem(BinaryReader r) => CompositeStorageReader.SkipItem(r, _ => false);
    private static long Read(byte[] b)
    { using (var r = new BinaryReader(new MemoryStream(b))) { SavedEntityRecord.Skip(r, Classify, SkipItem); return r.BaseStream.Position; } }
    private static byte[] Entity(SavedEntityKind kind, bool trader = false, int blobSize = 3, int blocks = 2)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write((byte)38); w.Write((int)kind); w.Write(new byte[32]); w.Write(true);
            w.Write(4); w.Write(new byte[8]); w.Write(true); w.Write(11); w.Write(6); w.Write(new byte[20]); w.Write((short)0);
            w.Write(true); w.Write(blobSize); if (blobSize <= 128 * 1024) w.Write(new byte[blobSize]); w.Write(new byte[15]);
            if (kind == SavedEntityKind.Item)
            {
                w.Write(new byte[8]); w.Write((ushort)1);
                w.Write((byte)9); w.Write((byte)0); w.Write((ushort)50); w.Write(new byte[8]); w.Write(new byte[5]); w.Write((ushort)7); w.Write(false);
                w.Write((byte)0);
            }
            else if (kind == SavedEntityKind.FallingBlock) w.Write(new byte[12]);
            else if (kind == SavedEntityKind.FallingBlocks) { w.Write(blocks); if (blocks <= 4096) w.Write(new byte[blocks * 24]); }
            else if (kind == SavedEntityKind.FallingTree) w.Write(new byte[24]);
            w.Write((ushort)2); w.Write(new byte[2]); w.Write(trader);
            if (kind == SavedEntityKind.Drone) w.Write(new byte[8]);
            w.Write(new byte[28]); w.Flush(); return s.ToArray();
        }
    }
}
