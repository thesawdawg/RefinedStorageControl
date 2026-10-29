using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class PlayerSaveCheckpointTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var memory = new MemoryStream(); int flushes = 0;
        var checkpoints = new PlayerSaveCheckpoint(new TransferRecoveryLog(memory, world, 8L << 20, () => flushes++));
        var bag = new byte[] { 1, 2, 3 }; var digest = PlayerSaveCheckpoint.Digest(bag); var file = new byte[32];
        var intent = new RecoveryRecord("alice", epoch, 1, false, "Take", new byte[0]);
        var host = new RecoveryRecord("alice", epoch, 1, true, "Take", new byte[0]);
        Check(!checkpoints.Request("alice", epoch, 1, "Take", digest, null), "Missing host evidence never authorizes a checkpoint.");
        Check(!checkpoints.Request("alice", epoch, 1, "Take", digest, intent), "An uncertain host intent cannot authorize a completion checkpoint.");
        Check(!checkpoints.Request("bob", epoch, 1, "Take", digest, host), "Another user's outcome cannot authorize a checkpoint.");
        Check(!checkpoints.Request("alice", Guid.NewGuid(), 1, "Take", digest, host), "Session mismatch is refused.");
        Check(!checkpoints.Request("alice", epoch, 2, "Take", digest, host), "A future request cannot borrow a past outcome.");
        Check(!checkpoints.Request("alice", epoch, 1, "Store", digest, host), "Operation mismatch is refused.");
        Check(!checkpoints.Request("alice", epoch, 1, "Unknown", digest, host), "Unknown operations do not create save evidence.");
        Check(!checkpoints.Request("alice", epoch, 1, "Take", new byte[31], host), "Only a complete SHA256 digest is accepted.");
        Check(checkpoints.Request("alice", epoch, 1, "Take", digest, host) && flushes == 2, "Checkpoint request is durably flushed before readback.");
        Check(checkpoints.Request("alice", epoch, 1, "Take", digest, host) && flushes == 2, "Repeated checks do not duplicate an intent.");
        Check(!checkpoints.Request("alice", epoch, 1, "Take", new byte[32], host), "A checkpoint cannot replace its original snapshot digest.");
        Check(!checkpoints.Observe("alice", epoch, 1, new byte[] { 1, 2, 4 }, file), "A changed native bag is not reported saved.");
        Check(!checkpoints.Observe("bob", epoch, 1, bag, file), "A readback is scoped to the authenticated player.");
        Check(!checkpoints.Observe("alice", epoch, 2, bag, file), "Readback cannot complete another request.");
        Check(!checkpoints.Observe("alice", epoch, 1, bag, new byte[31]), "Readback needs a full file fingerprint.");
        Check(checkpoints.Describe("alice", epoch, 1).Contains("no matching"), "Pending readback stays uncertain.");
        Check(checkpoints.Observe("alice", epoch, 1, bag, file) && flushes == 3, "Matching actual native bag records a durably flushed observation.");
        Check(!checkpoints.Observe("alice", epoch, 1, bag, file) && flushes == 3, "Duplicate readback never appends another completion.");
        var bytes = memory.ToArray(); var copy = new MemoryStream(); copy.Write(bytes, 0, bytes.Length);
        var reloaded = new PlayerSaveCheckpoint(new TransferRecoveryLog(copy, world, 8L << 20, copy.Flush));
        Check(reloaded.Find("alice", epoch).Outcome && reloaded.Find("alice", epoch).Evidence.Length == 72, "Reload retains bag/file hashes and observation time.");
        Check(reloaded.Find("alice", epoch).Evidence.Take(32).SequenceEqual(digest), "The observed bag digest survives restart exactly.");
        Check(reloaded.Request("alice", epoch, 1, "Take", digest, null), "Existing exact checkpoint identity can be inspected without inventing a newer host result.");
        Check(reloaded.Describe("alice", epoch, 1).Contains("historical") && reloaded.Describe("alice", epoch, 1).Contains("No refund"), "Matched readback is historical evidence, never a delivery entitlement.");
        Check(reloaded.Describe("alice", epoch, 1).Contains("overflow drops"), "A backpack checkpoint cannot establish overflow-drop or provider ownership.");
        Check(reloaded.Describe("bob", epoch, 1).Contains("No exact"), "Other users' checkpoint details are not projected.");
        Check(reloaded.Describe("alice", epoch, 2).Contains("No exact"), "A request cannot substitute an older checkpoint.");
        var next = new RecoveryRecord("alice", epoch, 2, true, "CabinetRemove", new byte[0]);
        Check(reloaded.Request("alice", epoch, 2, "CabinetRemove", digest, next), "Cabinet acknowledgements use the same scoped checkpoint rules.");
        Check(reloaded.Describe("alice", epoch, 1).Contains("No exact"), "A newer cursor never impersonates an old readback.");
        var failing = new MemoryStream(); int calls = 0;
        var failed = new PlayerSaveCheckpoint(new TransferRecoveryLog(failing, world, 8L << 20, () => { if (++calls == 3) throw new IOException("flush failed"); }));
        Check(failed.Request("alice", epoch, 1, "Take", digest, host), "Failure fixture prepares an intent.");
        Reject<IOException>(() => failed.Observe("alice", epoch, 1, bag, file), "A failed checkpoint flush does not return success.");
        Check(!failed.Find("alice", epoch).Outcome, "Failed flush does not advance in-memory readback authority.");
        Check(!failed.Request("alice", epoch, 1, "Take", digest, host), "Faulted evidence cannot re-arm a checkpoint.");
        Reject<ArgumentException>(() => PlayerSaveCheckpoint.Digest(new byte[0]), "Unavailable backpack bytes are not a saved empty inventory.");
        var tiny = new MemoryStream(); var capped = new PlayerSaveCheckpoint(new TransferRecoveryLog(tiny, world, 1024, tiny.Flush));
        Check(!capped.Request("alice", epoch, 1, "Take", digest, host), "A full evidence stream refuses new checkpoints without deleting history.");
        var wrong = new MemoryStream(); var wrongLog = new TransferRecoveryLog(wrong, world, 8L << 20, wrong.Flush);
        wrongLog.Append(new RecoveryRecord("alice", epoch, 1, false, "Take", digest));
        Reject<InvalidDataException>(() => new PlayerSaveCheckpoint(wrongLog), "Transfer history cannot masquerade as native readback history.");
        var wrongSize = new MemoryStream(); var wrongSizeLog = new TransferRecoveryLog(wrongSize, world, 8L << 20, wrongSize.Flush);
        wrongSizeLog.Append(new RecoveryRecord("alice", epoch, 1, false, "Take.PlayerSave", new byte[1]));
        Reject<InvalidDataException>(() => new PlayerSaveCheckpoint(wrongSizeLog), "Malformed checkpoint payloads are preserved and refused.");
        copy.Position = 0;
        Reject<InvalidDataException>(() => new TransferRecoveryLog(copy, Guid.NewGuid(), 8L << 20, copy.Flush), "Checkpoint history cannot be opened for another world.");
        var observation = new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, epoch, 1, 1, "Take", 1, 1,
            checkpoints.Describe("alice", epoch, 1));
        var applied = new RecoveryRecord("alice", epoch, 2, true, "Take.Deliver", bag);
        Check(RecoveryComparison.Describe(applied, observation).Contains("Player save: Exact"), "Recovery displays an exact checkpoint as separate evidence.");
        Reject<ArgumentException>(() => new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, epoch, 1, playerSave: new string('x', 513)), "Network checkpoint descriptions remain bounded.");
    }
}
