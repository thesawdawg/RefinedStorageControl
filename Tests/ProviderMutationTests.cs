using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class ProviderMutationTests
{
    public static void Run()
    {
        var before = SnapshotDigest.Compute(w => { w.Write(10); w.Write("original-item-state"); }, 1024);
        var after = SnapshotDigest.Compute(w => { w.Write(5); w.Write("original-item-state"); }, 1024);
        var change = new ProviderMutationEvidence.Change("container:42", before, after);
        var evidence = new ProviderMutationEvidence(1, new[] { change });
        before[0] ^= 255; after[0] ^= 255;
        Check(!change.Before.SequenceEqual(before) && !change.After.SequenceEqual(after), "Provider hashes clone caller buffers.");
        var leaked = change.Before; leaked[0] ^= 255;
        Check(!change.Before.SequenceEqual(leaked), "Returned provider hashes cannot mutate retained state.");
        var entries = evidence.Changes; entries[0] = null;
        Check(evidence.Changes[0] != null && evidence.Complete, "Provider entry arrays remain independent.");
        var copy = Decode(Encode(evidence));
        Check(copy.Touched == 1 && copy.Complete && copy.Changes[0].Identity == "container:42"
            && copy.Changes[0].Before.SequenceEqual(change.Before) && copy.Changes[0].After.SequenceEqual(change.After), "Exact provider provenance roundtrips.");
        Check(!copy.Changes[0].Before.SequenceEqual(copy.Changes[0].After), "A changed quantity changes the fingerprint.");
        Check(!new ProviderMutationEvidence(2, new[] { change }).Complete, "Missing provider captures explicitly remain incomplete.");
        Check(new ProviderMutationEvidence(17, new[] { change }).Describe().Contains("1/17"), "Truncation preserves total touched count.");
        Check(new ProviderMutationEvidence(0, Array.Empty<ProviderMutationEvidence.Change>()).Complete, "An explicitly captured zero-provider set is representable.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence(-1, new[] { change }), "Negative counts rejected.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence(0, new[] { change }), "More entries than touched rejected.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence(2, new[] { change, change }), "Duplicate provider identities rejected.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence(1, new ProviderMutationEvidence.Change[] { null }), "Null provider entries rejected.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence.Change("", new byte[32], new byte[32]), "Empty identities rejected.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence.Change(new string('x', 161), new byte[32], new byte[32]), "Long identities rejected.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence.Change("x", new byte[31], new byte[32]), "Partial hash rejected.");
        var full = Enumerable.Range(0, 16).Select(i => new ProviderMutationEvidence.Change("disk:" + i, new byte[32], new byte[32])).ToArray();
        Check(Decode(Encode(new ProviderMutationEvidence(16, full))).Changes.Length == 16, "Maximum capture roundtrips.");
        Reject<ArgumentException>(() => new ProviderMutationEvidence(17, full.Concat(new[] { change })), "Seventeenth capture is bounded.");
        var encoded = Encode(evidence);
        for (int i = 0; i < encoded.Length; i++)
        {
            var truncated = encoded.Take(i).ToArray();
            Reject<IOException>(() => Decode(truncated), "Every truncated provider record is rejected at byte " + i);
        }
        var badMagic = (byte[])encoded.Clone(); badMagic[0] ^= 255;
        Reject<InvalidDataException>(() => Decode(badMagic), "Unknown provider evidence version rejected.");
        var tooMany = (byte[])encoded.Clone(); Array.Copy(BitConverter.GetBytes(17), 0, tooMany, 8, 4);
        Reject<InvalidDataException>(() => Decode(tooMany), "Malformed input cannot allocate unbounded entries.");
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        RecoveryRecord Row(byte[] trailer, string user = "alice", string op = "Store", bool outcome = true) =>
            new RecoveryRecord(user, epoch, 1, outcome, op, Outcome(trailer));
        var row = Row(encoded);
        Check(ProviderMutationEvidence.DescribeOutcome(row).Contains("1/1 captured"), "Provider trailer is found after native outcome metadata.");
        Check(ProviderMutationEvidence.DescribeOutcome(Row(null)).Contains("No provider fingerprints"), "Old outcomes are readable without claiming captures.");
        Check(ProviderMutationEvidence.DescribeOutcome(Row(encoded.Concat(new byte[] { 0 }).ToArray())).Contains("unreadable"), "Unexpected trailing data fails closed.");
        Check(ProviderMutationEvidence.DescribeOutcome(Row(badMagic)).Contains("unreadable"), "Corrupt trailer is never reported complete.");
        Check(ProviderMutationEvidence.DescribeOutcome(Row(encoded, outcome: false)) == "", "Intents do not invent provider changes.");
        Check(ProviderMutationEvidence.DescribeOutcome(Row(encoded, op: "CabinetRemove")) == "", "Cabinet outcome keeps its separate protocol.");
        var projected = RecoveryComparison.Project(world, world, true, "alice", epoch, 1, row);
        Check(projected.ProviderState.Contains("Native provider saves are unproven"), "Own exact outcome explains that live hashes do not prove saves.");
        Check(RecoveryComparison.Project(world, world, true, "bob", epoch, 1, row).ProviderState == "", "Foreign player provenance is redacted.");
        Check(RecoveryComparison.Project(Guid.NewGuid(), world, true, "alice", epoch, 1, row).ProviderState == "", "Wrong-world provenance is redacted.");
        Check(RecoveryComparison.Project(world, world, true, "alice", epoch, 2, row).ProviderState == "", "Older outcome cannot represent a newer request.");
        Check(RecoveryComparison.Project(world, world, true, "alice", epoch, 1, new RecoveryRecord("alice", epoch, 2, true, "Store", Outcome(encoded))).ProviderState == "", "Newer cursor cannot represent the requested transfer.");
        Reject<ArgumentException>(() => new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, epoch, 1, providerState: new string('x', 513)), "Network provider summary is bounded.");
        var stream = new MemoryStream();
        var log = new TransferRecoveryLog(stream, world, 8L << 20, () => { });
        Check(log.Append(new RecoveryRecord("alice", epoch, 1, false, "Store", Array.Empty<byte>())) && log.Append(row), "Existing durable log stores the extended outcome.");
        var loaded = new TransferRecoveryLog(new MemoryStream(stream.ToArray()), world, 8L << 20, () => { });
        Check(ProviderMutationEvidence.DescribeOutcome(loaded.Find("alice", epoch)).Contains("1/1 captured"), "Provider evidence survives full log reload without altering replay identity.");
    }
    private static byte[] Encode(ProviderMutationEvidence value)
    { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); value.Write(w); w.Flush(); return s.ToArray(); } }
    private static ProviderMutationEvidence Decode(byte[] bytes)
    { using (var r = new BinaryReader(new MemoryStream(bytes))) return ProviderMutationEvidence.Read(r); }
    private static byte[] Outcome(byte[] trailer)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(1); w.Write(1); w.Write(2); w.Write(3); w.Write(5); w.Write(0);
            w.Write(3); w.Write(new byte[] { 7, 8, 9 }); w.Write("status"); if (trailer != null) w.Write(trailer); w.Flush(); return s.ToArray();
        }
    }
}
