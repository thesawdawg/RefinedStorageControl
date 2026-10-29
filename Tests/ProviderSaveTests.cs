using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;
using static Harness;

internal static class ProviderSaveTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var key = new ItemKey(new byte[] { 1, 2, 3 });
        var store = new DiskStore(world); var disk = store.Create(DiskTier.K1, "alice");
        store.Install(42, 0, disk.Id); disk.Insert(key, 10);
        string identity = DigitalProviderFingerprint.Identity(disk.Id, 42, 0);
        var before = DigitalProviderFingerprint.Compute(identity, disk); disk.Extract(key, 5);
        var after = DigitalProviderFingerprint.Compute(identity, disk);
        var change = new ProviderMutationEvidence.Change(identity, before, after);
        var physical = new ProviderMutationEvidence.Change("container:5", new byte[32], new byte[32]);
        var providers = new ProviderMutationEvidence(3, new[] { change, physical });
        var host = Outcome(epoch, 1, providers); var fileHash = new byte[32]; fileHash[0] = 8;
        var bytes = Save(store); var saved = Load(bytes); int flushes = 0;
        var memory = new MemoryStream(); var log = new TransferRecoveryLog(memory, world, 8L << 20, () => flushes++);
        var checkpoints = new ProviderSaveCheckpoint(log, world);
        Check(!before.SequenceEqual(after), "Digital fingerprints distinguish pre/post-transfer counts.");
        Check(DigitalProviderFingerprint.Matches(saved, change), "Primary roundtrip matches the exact recorded disk/provider identity.");
        Check(!DigitalProviderFingerprint.TryIdentity(identity.Replace(":slot:0", ":slot:6"), out _, out _, out _), "Out-of-range slot rejected.");
        Check(!DigitalProviderFingerprint.TryIdentity(identity.Replace(":cabinet:42", ":cabinet:+42"), out _, out _, out _), "Noncanonical cabinet identity rejected.");
        Check(!DigitalProviderFingerprint.TryIdentity(identity.Replace(":slot:0", ":slot:00"), out _, out _, out _), "Noncanonical slot identity rejected.");
        Check(!DigitalProviderFingerprint.TryIdentity("disk:" + Guid.Empty.ToString("N") + ":cabinet:42:slot:0", out _, out _, out _), "Empty disk id rejected.");
        Check(!DigitalProviderFingerprint.Matches(saved, physical), "Physical fingerprints cannot masquerade as digital readback.");
        Check(!checkpoints.Request("bob", epoch, 1, "Store", host), "Transport user cannot borrow another player's provider evidence.");
        Check(!checkpoints.Request("alice", epoch, 2, "Store", host), "Request id must match host evidence exactly.");
        Check(!checkpoints.Request("alice", epoch, 1, "Take", host), "Different operation rejected.");
        Check(!checkpoints.Request("alice", Guid.NewGuid(), 1, "Store", host), "Different epoch rejected.");
        Check(!checkpoints.Request("alice", epoch, 1, "Store", new RecoveryRecord("alice", epoch, 1, false, "Store", host.Evidence)), "Intent-only mutation never enables a provider checkpoint.");
        Check(checkpoints.Request("alice", epoch, 1, "Store", host) && flushes == 2, "Provider intent is durable before primary-file readback.");
        Check(checkpoints.Request("alice", epoch, 1, "Store", host) && flushes == 2, "Exact repeated request is idempotent.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, new DiskStore(Guid.NewGuid()), store, fileHash), "Wrong-world primary refuses readback.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, saved, new DiskStore(Guid.NewGuid()), fileHash), "Wrong-world live store refuses readback.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, saved, store, new byte[31]), "Partial primary hash rejected.");
        Check(!checkpoints.Observe("bob", epoch, 1, host, saved, store, fileHash), "Another user's readback cannot complete an intent.");
        var old = Load(bytes); old.Get(disk.Id).Insert(key, 5);
        Check(!checkpoints.Observe("alice", epoch, 1, host, old, store, fileHash), "Rolled-back primary content refuses a match.");
        var moved = Load(bytes); moved.Uninstall(42, 0); moved.Install(42, 1, disk.Id);
        Check(!checkpoints.Observe("alice", epoch, 1, host, moved, store, fileHash), "Same contents at another cabinet slot do not prove original provider state.");
        var removed = Load(bytes); removed.Uninstall(42, 0); removed.Destroy(disk.Id);
        Check(!checkpoints.Observe("alice", epoch, 1, host, removed, store, fileHash), "Missing primary disk refuses readback.");
        var acl = Load(bytes); acl.Get(disk.Id).Acl.ForceOwner("bob");
        Check(!checkpoints.Observe("alice", epoch, 1, host, acl, store, fileHash), "Changed primary ACL is a changed provider fingerprint.");
        disk.Insert(key, 1);
        Check(!checkpoints.Observe("alice", epoch, 1, host, saved, store, fileHash), "Matching saved bytes with changed live contents remain uncertain.");
        disk.Extract(key, 1);
        Check(!checkpoints.Observe("alice", epoch, 1, Outcome(epoch, 2, providers), saved, store, fileHash), "A newer host cursor cannot complete the old checkpoint.");
        Check(checkpoints.Describe("alice", epoch, 1).Contains("no matching digital readback"), "Mismatches retain uncertainty without rewriting evidence.");
        Check(checkpoints.Observe("alice", epoch, 1, host, saved, store, fileHash) && flushes == 3, "Exact saved/live digital matches record a durable historical outcome.");
        Check(checkpoints.Describe("alice", epoch, 1).Contains("1 captured digital") && checkpoints.Describe("alice", epoch, 1).Contains("2/3")
            && checkpoints.Describe("alice", epoch, 1).Contains("Physical/uncaptured"), "Partial mixed-provider evidence cannot imply all providers were saved.");
        Check(!checkpoints.Observe("alice", epoch, 1, host, saved, store, fileHash) && flushes == 3, "Readback outcome cannot be repeatedly replaced.");
        var loaded = new ProviderSaveCheckpoint(new TransferRecoveryLog(new MemoryStream(memory.ToArray()), world, 8L << 20, () => { }), world);
        Check(loaded.Describe("alice", epoch, 1).Contains("historical checkpoint"), "Historical readback survives restart independently of current provider contents.");
        Check(loaded.Describe("bob", epoch, 1).Contains("No exact"), "Readback descriptions isolate users.");
        Check(loaded.Describe("alice", Guid.NewGuid(), 1).Contains("No exact"), "Readback descriptions isolate epochs.");
        Check(loaded.Describe("alice", epoch, 2).Contains("No exact"), "Readback descriptions isolate requests.");
        Check(Save(store).SequenceEqual(bytes), "Checkpoint operations never alter provider bytes.");
        var noDigital = Outcome(Guid.NewGuid(), 1, new ProviderMutationEvidence(1, new[] { physical }));
        Check(!checkpoints.Request("alice", noDigital.Epoch, 1, "Store", noDigital), "Physical-only outcomes are not promoted into digital checkpoints.");
        var invalid = new RecoveryRecord("alice", Guid.NewGuid(), 1, true, "Store", new byte[] { 1 });
        Check(!checkpoints.Request("alice", invalid.Epoch, 1, "Store", invalid), "Malformed original provider evidence cannot be retained as proof.");
        Check(checkpoints.Request("alice", epoch, 1, "Store", host) && flushes == 3, "Completed request remains idempotent after observation.");
        Check(checkpoints.Observed("alice", epoch, 1) && !checkpoints.Observed("bob", epoch, 1), "Only exact historical success can skip repeated primary IO.");
        var largeStore = new DiskStore(world); var large = largeStore.Create(DiskTier.K10, "alice"); largeStore.Install(43, 0, large.Id);
        string largeIdentity = DigitalProviderFingerprint.Identity(large.Id, 43, 0);
        var smallFingerprint = DigitalProviderFingerprint.Compute(largeIdentity, large);
        var largeChange = new ProviderMutationEvidence.Change(largeIdentity, smallFingerprint, smallFingerprint);
        for (int i = 0; i < 1025; i++) large.Insert(new ItemKey(BitConverter.GetBytes(i)), 1);
        Check(!DigitalProviderFingerprint.Matches(largeStore, largeChange), "Large changed disk is an uncertain readback, not a checkpoint-storage fault.");
        var oversizedStore = new DiskStore(world); var oversized = oversizedStore.Create(DiskTier.K1, "alice"); oversizedStore.Install(44, 0, oversized.Id);
        string oversizedIdentity = DigitalProviderFingerprint.Identity(oversized.Id, 44, 0);
        var emptyHash = DigitalProviderFingerprint.Compute(oversizedIdentity, oversized);
        oversized.Insert(new ItemKey(new byte[ProviderMutationEvidence.SnapshotLimit + 1]), 1);
        Check(!DigitalProviderFingerprint.Matches(oversizedStore, new ProviderMutationEvidence.Change(oversizedIdentity, emptyHash, emptyHash)), "Oversized serialized state refuses a match without interrupting normal storage.");
        Reject<ArgumentException>(() => new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, epoch, 1, providerSave: new string('x', 513)), "Wire readback summary is bounded.");
        Reject<InvalidDataException>(() => new ProviderSaveCheckpoint(new TransferRecoveryLog(new MemoryStream(memory.ToArray()), Guid.NewGuid(), 8L << 20, () => { }), world), "World-bound checkpoint file refuses another world.");
        var badStream = new MemoryStream(); var badLog = new TransferRecoveryLog(badStream, world, 8L << 20, () => { });
        badLog.Append(new RecoveryRecord("alice", epoch, 1, false, "Wrong.ProviderSave", new byte[1]));
        Reject<InvalidDataException>(() => new ProviderSaveCheckpoint(badLog, world), "Unknown checkpoint operations fail closed.");
        var failStream = new MemoryStream(); bool fail = false;
        var faulted = new ProviderSaveCheckpoint(new TransferRecoveryLog(failStream, world, 8L << 20, () => { if (fail) throw new IOException("flush fault"); }), world);
        Check(faulted.Request("alice", epoch, 1, "Store", host), "Fault harness stages a durable provider intent.");
        fail = true;
        Reject<IOException>(() => faulted.Observe("alice", epoch, 1, host, saved, store, fileHash), "Failed readback outcome flush never reports success.");
        Check(faulted.Describe("alice", epoch, 1).Contains("no matching digital readback"), "Flush failure cannot publish an in-memory success.");
    }
    private static RecoveryRecord Outcome(Guid epoch, long id, ProviderMutationEvidence p)
    {
        using (var s = new MemoryStream())
        {
            var w = new BinaryWriter(s); w.Write(1); for (int i = 0; i < 5; i++) w.Write(5); w.Write(0); w.Write("result"); p.Write(w); w.Flush();
            return new RecoveryRecord("alice", epoch, id, true, "Store", s.ToArray());
        }
    }
    private static byte[] Save(DiskStore store)
    { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); DiskStoreSerializer.Write(w, store); w.Flush(); return s.ToArray(); } }
    private static DiskStore Load(byte[] bytes) => DiskStoreSerializer.Read(new BinaryReader(new MemoryStream(bytes)));
}
