using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class RegionReadbackTests
{
    public static void Run()
    {
        var positive = Region(2, 5); var sample = PrimaryRegionChunk.Read(new MemoryStream(positive, false), 2, 5);
        Check(sample.X == 2 && sample.Z == 5 && sample.Hash.Length == 32, "Read-only primary extraction records requested envelope identity/hash.");
        var digest = sample.Hash; digest[0] ^= 255;
        Check(!digest.SequenceEqual(sample.Hash), "Chunk fingerprints are immutable.");
        Check(PrimaryRegionChunk.Read(new MemoryStream(Region(-1, -32)), -1, -32).X == -1, "Negative native header permutation selects correct chunk.");
        Check(PrimaryRegionChunk.LocationIndex(-1, -32) == 4 * (30 + 31 * 32), "Native negative indexing uses modulo plus 31, not bit masking.");
        Check(PrimaryRegionChunk.FileName(-1, -32) == "r.-1.-1.7rg" && PrimaryRegionChunk.FileName(-33, 32) == "r.-2.1.7rg", "Region names floor negative chunk coordinates.");
        string provider = "container:" + PositionKey.Pack(-1, 20, -513);
        Check(PrimaryRegionChunk.TryProvider(provider, out int cx, out int cz) && cx == -1 && cz == -33, "Resolved provider position maps to arithmetic-shift chunks.");
        Check(!PrimaryRegionChunk.TryProvider("container:-1", out _, out _) && !PrimaryRegionChunk.TryProvider("container:01", out _, out _), "Noncanonical packed provider identities rejected.");
        Check(!PrimaryRegionChunk.TryProvider("container:" + (1L << 50), out _, out _), "Out-of-range packed provider rejected.");
        Check(!PrimaryRegionChunk.TryProvider("disk:abc", out _, out _), "Digital providers cannot select primary region files.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, 3, 0)), "Legacy region layout is explicitly unsupported.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, 0, 0)), "Bad region magic rejected.");
        Reject<InvalidDataException>(() => Read(positive.Take(12287).ToArray()), "Truncated region header rejected.");
        int index = 4096 + PrimaryRegionChunk.LocationIndex(2, 5);
        Reject<InvalidDataException>(() => Read(Mutate(positive, index, 2)), "Reserved sector cannot hold a provider chunk.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, index + 2, 1)), "Unknown location header byte rejected.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, index + 3, 0)), "Missing target chunk rejected.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, index + 3, 255)), "Location beyond primary file length rejected.");
        var overlap = (byte[])positive.Clone(); overlap[4096] = 3; overlap[4099] = 1;
        Reject<InvalidDataException>(() => Read(overlap), "Overlapping region sectors cannot prove primary chunk identity.");
        var badLength = (byte[])positive.Clone(); Array.Copy(BitConverter.GetBytes(int.MaxValue), 0, badLength, 12288, 4);
        Reject<InvalidDataException>(() => Read(badLength), "Payload length cannot escape allocated sectors.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, 12304, 0)), "Bad chunk magic rejected.");
        Reject<InvalidDataException>(() => Read(Mutate(positive, 12308, 46)), "Unknown chunk version rejected.");
        var wrong = Region(2, 5, 3);
        Reject<InvalidDataException>(() => Read(wrong), "Decompressed coordinates must match requested primary chunk.");
        Reject<InvalidDataException>(() => Read(Region(2, 5, decodedSize: PrimaryRegionChunk.DecodedLimit + 1)), "Inflation is bounded even for very small compressed payloads.");
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        var changes = new[] {
            new ProviderMutationEvidence.Change("container:" + PositionKey.Pack(33, 20, 80), new byte[32], new byte[32]),
            new ProviderMutationEvidence.Change("container:" + PositionKey.Pack(34, 21, 81), new byte[32], new byte[32]) };
        var p = new ProviderMutationEvidence(3, changes); var host = Host(epoch, p);
        var memory = new MemoryStream(); int flushes = 0;
        var checkpoints = new PhysicalChunkCheckpoint(new TransferRecoveryLog(memory, world, 8L << 20, () => flushes++));
        Check(PhysicalChunkCheckpoint.Chunks(p).Length == 1, "Multiple containers in a chunk require one primary read.");
        Check(!checkpoints.Request("bob", epoch, 1, "Store", host), "Physical evidence is scoped to transport user.");
        Check(!checkpoints.Request("alice", epoch, 2, "Store", host), "Physical evidence is scoped to original request.");
        Check(!checkpoints.Request("alice", epoch, 1, "Take", host), "Physical evidence cannot change operation.");
        Check(checkpoints.Request("alice", epoch, 1, "Store", host) && flushes == 2, "Physical readback intent is durable before primary read.");
        Check(checkpoints.Request("alice", epoch, 1, "Store", host) && flushes == 2, "Repeated exact request preserves original intent.");
        Check(checkpoints.Pending("alice", epoch, 1).Length == 1, "Pending chunk coordinates derive from host fingerprints.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, Array.Empty<PrimaryRegionChunk>()), "Partial readback cannot complete a checkpoint.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, new[] { sample, sample }), "Duplicate envelope observations rejected.");
        var foreign = PrimaryRegionChunk.Read(new MemoryStream(Region(3, 5)), 3, 5);
        Check(!checkpoints.Observe("alice", epoch, 1, host, new[] { foreign }), "Another chunk cannot satisfy the provider request.");
        Check(checkpoints.Observe("alice", epoch, 1, host, new[] { sample }) && flushes == 3, "Exact primary envelope set is durably observed.");
        Check(checkpoints.Observed("alice", epoch, 1) && !checkpoints.Observed("bob", epoch, 1), "Only exact own historical observation skips repeated IO.");
        Check(checkpoints.Describe("alice", epoch, 1).Contains("contents STILL unverified"), "Envelope observation never claims saved container contents.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, new[] { sample }), "Historical envelope cannot be replaced after issuance.");
        var loaded = new PhysicalChunkCheckpoint(new TransferRecoveryLog(new MemoryStream(memory.ToArray()), world, 8L << 20, () => { }));
        Check(loaded.Describe("alice", epoch, 1).Contains("historically"), "Historical chunk fingerprints survive restart.");
        Check(loaded.Describe("bob", epoch, 1).Contains("no exact"), "Other players cannot inspect historical chunk status.");
        Check(loaded.Describe("alice", epoch, 2).Contains("no exact"), "Other requests cannot borrow envelope evidence.");
        Check(checkpoints.Describe("alice", epoch, 1).Length + 400 <= 512, "Physical summary fits beside bounded digital summary.");
        var faultMemory = new MemoryStream(); bool fail = false;
        var fault = new PhysicalChunkCheckpoint(new TransferRecoveryLog(faultMemory, world, 8L << 20, () => { if (fail) throw new IOException("fault"); }));
        Check(fault.Request("alice", epoch, 1, "Store", host), "Fault harness prepares physical request."); fail = true;
        Reject<IOException>(() => fault.Observe("alice", epoch, 1, host, new[] { sample }), "Failed durable flush cannot publish a successful readback.");
        Check(!fault.Observed("alice", epoch, 1), "Memory cursor stays uncertain after flush failure.");
        Check(positive.SequenceEqual(Region(2, 5)), "Primary extraction does not rewrite input bytes.");
    }
    private static void Read(byte[] b) => PrimaryRegionChunk.Read(new MemoryStream(b, false), 2, 5);
    private static byte[] Mutate(byte[] b, int at, byte value) { var copy = (byte[])b.Clone(); copy[at] = value; return copy; }
    private static RecoveryRecord Host(Guid epoch, ProviderMutationEvidence p)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(1); for (int i = 0; i < 5; i++) w.Write(1); w.Write(0); w.Write(""); p.Write(w); w.Flush();
            return new RecoveryRecord("alice", epoch, 1, true, "Store", s.ToArray());
        }
    }
    private static byte[] Region(int x, int z, int? savedX = null, int decodedSize = 40)
    {
        byte[] payload;
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(new byte[] { 116, 116, 99, 0 }); w.Write(47);
            using (var deflate = new DeflateStream(s, CompressionMode.Compress, true))
            {
                var body = new byte[decodedSize]; Array.Copy(BitConverter.GetBytes(savedX ?? x), 0, body, 0, 4); Array.Copy(BitConverter.GetBytes(z), 0, body, 8, 4);
                deflate.Write(body, 0, body.Length);
            }
            payload = s.ToArray();
        }
        int sectors = (payload.Length + 16 + 4095) / 4096; var region = new byte[(3 + sectors) * 4096];
        Array.Copy(new byte[] { 55, 114, 103, 1 }, region, 4);
        // Fixture uses explicit inspected native slot formula independently from the production helper.
        int index = 4096 + 4 * (x % 32 + (x < 0 ? 31 : 0) + 32 * (z % 32 + (z < 0 ? 31 : 0)));
        region[index] = 3; region[index + 3] = (byte)sectors;
        Array.Copy(BitConverter.GetBytes(payload.Length), 0, region, 12288, 4); Array.Copy(payload, 0, region, 12304, payload.Length); return region;
    }
}
