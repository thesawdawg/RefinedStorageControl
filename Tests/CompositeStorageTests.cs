using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class CompositeStorageTests
{
    internal const int Feature = 123456;
    internal static string Identity => "container:" + PositionKey.Pack(1, 4, 2);
    public static void Run()
    {
        string id = "container:" + PositionKey.Pack(1, 4, 2); var target = new CompositeStorageReader.Target(id, Feature);
        var bytes = Body(); var read = Decode(bytes, target);
        var expected = SnapshotDigest.Compute(w =>
        {
            w.Write(1); w.Write(id); w.Write(1); w.Write(2);
            w.Write(false); w.Write(false); w.Write(5); w.Write(Item()); w.Write(true); w.Write(true);
        }, ProviderMutationEvidence.SnapshotLimit);
        Check(read[id].SequenceEqual(expected), "Isolated saved grid produces the same raw-state fingerprint as live capture.");
        Check(!Decode(Body(count: 4), target)[id].SequenceEqual(expected), "Changed saved quantity refuses original post-state.");
        Check(!Decode(Body(seed: 8), target)[id].SequenceEqual(expected), "Seed is preserved rather than normalized away.");
        Check(!Decode(Body(locks: 0), target)[id].SequenceEqual(expected), "Saved slot locks affect exact fingerprints.");
        Check(!Decode(Body(metadata: 23), target)[id].SequenceEqual(expected), "Raw item metadata affects exact fingerprints.");
        Reject<InvalidDataException>(() => Decode(Body(entities: 1), target), "Entity-bearing chunk is unsupported rather than instantiated.");
        Reject<InvalidDataException>(() => Decode(Body(teType: 20), target), "Uninspected tile type is unsupported rather than guessed.");
        Reject<InvalidDataException>(() => Decode(Body(teVersion: 18), target), "Legacy tile base version rejected.");
        Reject<InvalidDataException>(() => Decode(Body(compositeVersion: 17), target), "Legacy composite version rejected.");
        Reject<InvalidDataException>(() => Decode(Body(storageVersion: 19), target), "Legacy storage version rejected.");
        Reject<InvalidDataException>(() => Decode(Body(gridVersion: 1), target), "Legacy grid version rejected.");
        Check(Decode(Body(preference: true), target)[id].SequenceEqual(expected), "Saved preference entries do not change stored inventory fingerprints.");
        Reject<InvalidDataException>(() => Decode(Body(owner: false), target), "Unowned loot container cannot masquerade as player storage.");
        Reject<InvalidDataException>(() => Decode(Body(blockType: 2), target), "Composite block id must match saved block layer.");
        Reject<InvalidDataException>(() => Decode(Body(width: 3), target), "Grid dimensions must exactly match slot count.");
        Reject<InvalidDataException>(() => Decode(bytes, new CompositeStorageReader.Target(id, Feature + 1)), "Missing requested storage feature remains uncertain.");
        Reject<InvalidDataException>(() => CompositeStorageReader.Read(new MemoryStream(bytes), 1, 0, new[] { target }, SkipItem), "A target in another chunk is rejected.");
        Reject<InvalidDataException>(() => CompositeStorageReader.Read(new MemoryStream(bytes), 0, 0, new[] { target, target }, SkipItem), "Duplicate physical targets rejected.");
        Reject<InvalidDataException>(() => CompositeStorageReader.Read(new MemoryStream(bytes), 0, 0, new[] { target }, _ => { }), "Item decoder must consume bytes.");
        Reject<EndOfStreamException>(() => Decode(bytes.Take(100).ToArray(), target), "Truncated chunk prefix rejected.");
        Reject<InvalidDataException>(() => Decode(bytes.Take(bytes.Length - 1).ToArray(), target), "Truncated feature envelope rejected.");
        var item = Item();
        for (int i = 0; i < item.Length; i++)
        {
            var truncated = item.Take(i).ToArray();
            Reject<EndOfStreamException>(() => SkipItem(new BinaryReader(new MemoryStream(truncated))), "Every truncated item boundary fails at byte " + i);
        }
        var unsupported = Item(); unsupported[0] = 8;
        Reject<InvalidDataException>(() => SkipItem(new BinaryReader(new MemoryStream(unsupported))), "Unknown item format rejected.");
        var flags = Item(); flags[1] = 128;
        Reject<InvalidDataException>(() => SkipItem(new BinaryReader(new MemoryStream(flags))), "Unknown item flags rejected.");
        Check(Decode(Body(-1, -1), new CompositeStorageReader.Target("container:" + PositionKey.Pack(-15, 4, -14), Feature), -1, -1).Count == 1,
            "Negative chunk origins resolve local tile positions correctly.");
        var original = ProviderMutationEvidence.FromOutcome(Host(id, expected));
        Check(original.Changes[0].After.SequenceEqual(expected), "Expected raw saved fingerprint is bound to original host outcome.");
        // The durable protocol compares BOTH saved and current live state; decoder output alone cannot grant recovery.
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var host = Host(id, expected, epoch);
        var stream = new MemoryStream(); var log = new TransferRecoveryLog(stream, world, 8L << 20, () => { });
        var checkpoints = new PhysicalChunkCheckpoint(log);
        Check(checkpoints.Request("alice", epoch, 1, "Store", host), "Physical content comparison starts from durable exact original provenance.");
        var region = Region(bytes); var envelope = PrimaryRegionChunk.Read(new MemoryStream(region), 0, 0);
        Check(checkpoints.Observe("alice", epoch, 1, host, new[] { envelope }, read, read), "Matching saved AND live post-state records the content observation.");
        Check(checkpoints.Describe("alice", epoch, 1).Contains("matched primary/live historically"), "UI distinguishes historical contents from envelope-only evidence.");
        var reload = new PhysicalChunkCheckpoint(new TransferRecoveryLog(new MemoryStream(stream.ToArray()), world, 8L << 20, () => { }));
        Check(reload.Describe("alice", epoch, 1).Contains("delivery unproven"), "Persisted content observations never establish delivery authority.");
        var epoch2 = Guid.NewGuid(); var host2 = Host(id, expected, epoch2);
        Check(checkpoints.Request("alice", epoch2, 1, "Store", host2), "Another session gets separate physical evidence.");
        Check(checkpoints.Observe("alice", epoch2, 1, host2, new[] { envelope }, read,
            new System.Collections.Generic.Dictionary<string, byte[]> { [id] = new byte[32] }), "Mismatched live data can record only envelope evidence.");
        Check(checkpoints.Describe("alice", epoch2, 1).Contains("STILL unverified"), "Saved match plus changed live state does not promote contents.");
    }
    private static System.Collections.Generic.Dictionary<string, byte[]> Decode(byte[] b, CompositeStorageReader.Target target, int x = 0, int z = 0)
        => CompositeStorageReader.Read(new MemoryStream(b), x, z, new[] { target }, SkipItem);
    private static void SkipItem(BinaryReader r) => CompositeStorageReader.SkipItem(r, _ => false);
    internal static byte[] Item(int seed = 7, int metadata = 22)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write((byte)9); w.Write((byte)0); w.Write((ushort)50); w.Write(0f); w.Write((ushort)0); w.Write((ushort)0);
            w.Write((byte)1); w.Write("custom"); w.Write(2); w.Write(metadata);
            w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((byte)0); w.Write((ushort)seed); w.Write(false); w.Flush(); return s.ToArray();
        }
    }
    internal static byte[] Body(int x = 0, int z = 0, int count = 5, int seed = 7, byte locks = 2, int metadata = 22,
        int entities = 0, int teType = 25, ushort teVersion = 19, ushort compositeVersion = 18, ushort storageVersion = 20,
        ushort gridVersion = 2, bool preference = false, bool owner = true, int blockType = 1, int width = 2,
        Action<BinaryWriter> preceding = null, Action<BinaryWriter> following = null, int extraTiles = 0, Action<BinaryWriter> entityRecords = null)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(x); w.Write(0); w.Write(z); w.Write(0L);
            for (int i = 0; i < 64; i++)
            {
                w.Write(i == 1); if (i != 1) continue;
                w.Write(true); var blocks = new byte[1024]; blocks[33] = 1; blocks[35] = 2; blocks[36] = 3; w.Write(blocks); w.Write(false);
            }
            Channel(w, 1); w.Write(new byte[256 + 256 + 32 + 256 + 1536 + 2]); w.Write((ushort)0); w.Write(new byte[768]);
            Channel(w, 1); Channel(w, 1); Channel(w, 2); Channel(w, 6); Channel(w, 2); w.Write(false); w.Write(entities);
            entityRecords?.Invoke(w); w.Write(1 + extraTiles);
            preceding?.Invoke(w);
            w.Write(teType); w.Write(teVersion); w.Write(1); w.Write(4); w.Write(2); w.Write(0L); w.Write(compositeVersion);
            long composite = s.Position; w.Write(0); w.Write(blockType); w.Write(owner); if (owner) { w.Write((byte)0); w.Write("Steam"); w.Write("owner"); }
            w.Write((byte)1); w.Write(Feature); long feature = s.Position; w.Write(0);
            w.Write(storageVersion); w.Write(false); w.Write(gridVersion); w.Write(width); w.Write(1); w.Write((short)2);
            w.Write((ushort)count); if (count > 0) w.Write(Item(seed, metadata)); w.Write((ushort)0);
            w.Write(true); w.Write((byte)2); w.Write(locks); w.Write(preference);
            if (preference)
            {
                w.Write(42); w.Write(true); w.Write((ushort)2); w.Write((ushort)0); w.Write((ushort)3); w.Write(Item(seed: 99));
                w.Write(true); w.Write((ushort)2); w.Write(true); w.Write(Item(metadata: 44)); w.Write(false);
                w.Write(true); w.Write((ushort)1); w.Write((ushort)5); w.Write(Item());
            }
            w.Write(0L); w.Write(true);
            long end = s.Position; s.Position = feature; w.Write((uint)(end - feature)); s.Position = composite; w.Write((uint)(end - composite)); s.Position = end;
            following?.Invoke(w);
            w.Flush(); return s.ToArray();
        }
    }
    private static void Channel(BinaryWriter w, int bytes) { for (int i = 0; i < 64; i++) { w.Write(true); w.Write(new byte[bytes]); } }
    private static RecoveryRecord Host(string id, byte[] hash, Guid? epoch = null)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(1); for (int i = 0; i < 5; i++) w.Write(0); w.Write(0); w.Write("");
            new ProviderMutationEvidence(1, new[] { new ProviderMutationEvidence.Change(id, new byte[32], hash) }).Write(w); w.Flush();
            return new RecoveryRecord("alice", epoch ?? Guid.NewGuid(), 1, true, "Store", s.ToArray());
        }
    }
    private static byte[] Region(byte[] body)
    {
        using (var payload = new MemoryStream())
        {
            var w = new BinaryWriter(payload); w.Write(new byte[] { 116, 116, 99, 0 }); w.Write(47);
            using (var deflate = new System.IO.Compression.DeflateStream(payload, System.IO.Compression.CompressionMode.Compress, true)) deflate.Write(body, 0, body.Length);
            byte[] b = new byte[16384]; Array.Copy(new byte[] { 55, 114, 103, 1 }, b, 4); b[4096] = 3; b[4099] = 1;
            Array.Copy(BitConverter.GetBytes((int)payload.Length), 0, b, 12288, 4); Array.Copy(payload.ToArray(), 0, b, 12304, payload.Length); return b;
        }
    }
}
