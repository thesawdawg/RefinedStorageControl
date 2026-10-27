using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class TransferRecoveryTests
{
    private const long Limit = 8L * 1024 * 1024;
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        var bytes = new byte[] { 1, 2, 3 };
        RecoveryRecord Row(long id, bool outcome, string op = "Store", string user = "alice") => new RecoveryRecord(user, epoch, id, outcome, op, bytes);
        var stream = new MemoryStream(); int flushes = 0;
        var log = new TransferRecoveryLog(stream, world, Limit, () => { stream.Flush(); flushes++; });
        Check(log.RecordCount == 0 && log.CanStart && flushes == 1, "New recovery logs durably initialize a world-bound header.");
        Check(!log.Append(Row(1, true)), "An outcome cannot exist without its matching intent.");
        Check(log.Append(Row(1, false)) && flushes == 2, "An intent is flushed before it authorizes a host mutation.");
        Check(!log.Append(Row(1, false)) && !log.Append(Row(2, false)), "Duplicate or overlapping requests cannot erase an uncertain intent.");
        Check(!log.Append(Row(1, true, "Take")), "An outcome must match the original operation.");
        Check(log.Append(Row(1, true)) && flushes == 3, "An observed outcome is flushed before replying.");
        Check(!log.Append(Row(1, true)) && !log.Append(Row(1, false)), "Recorded outcomes cannot be delivered as new host mutations.");
        var snapshot = stream.ToArray();
        var reopened = Open(snapshot, world);
        Check(reopened.RecordCount == 2 && !reopened.CanAppend(Row(1, false)), "Replay rejection survives a host restart and a new transport connection.");
        Check(reopened.Append(Row(2, false)) && !reopened.CanAppend(Row(3, false)), "New ids remain ordered behind unresolved work in the same epoch.");
        Check(reopened.Append(Row(2, true)), "The next matching outcome completes its evidence pair.");
        Check(reopened.CanAppend(Row(1, false, user: "bob")), "Another authenticated player's request sequence is independent.");
        var newEpoch = new RecoveryRecord("alice", Guid.NewGuid(), 1, false, "Store", bytes);
        Check(reopened.CanAppend(newEpoch), "A new epoch does not re-execute the previous epoch's uncertain request.");
        var pendingStream = new MemoryStream(); var pending = new TransferRecoveryLog(pendingStream, world, Limit, pendingStream.Flush);
        pending.Append(Row(1, false)); var pendingReload = Open(pendingStream.ToArray(), world);
        Check(!pendingReload.CanAppend(Row(1, false)) && !pendingReload.CanAppend(Row(2, false)), "Intent-only crash recovery remains uncertain and cannot replay inventory.");
        Check(pendingReload.Recent.Single().Evidence.SequenceEqual(bytes), "Original opaque evidence survives clean reload.");
        var copy = pendingReload.Recent.Single().Evidence; copy[0] = 99;
        Check(pendingReload.Recent.Single().Evidence[0] == 1, "Inspection cannot mutate recorded recovery evidence.");
        bytes[0] = 42;
        Check(pendingReload.Recent.Single().Evidence[0] == 1, "Original caller buffers are not retained by reference.");
        Reject<InvalidDataException>(() => Open(snapshot, Guid.NewGuid()), "A log cannot be opened as a different world.");
        var corrupt = (byte[])snapshot.Clone(); corrupt[40] ^= 1;
        Reject<InvalidDataException>(() => Open(corrupt, world), "Altered record contents fail chained checksums.");
        foreach (int amount in new[] { 1, 17, 33 })
            Reject<InvalidDataException>(() => Open(snapshot.Take(snapshot.Length - amount).ToArray(), world), "Incomplete final records fail closed without truncating or starting fresh.");
        var header = (byte[])snapshot.Clone(); header[4] = 99;
        Reject<InvalidDataException>(() => Open(header, world), "Unknown log versions are not silently migrated.");
        var cappedStream = new MemoryStream(); var capped = new TransferRecoveryLog(cappedStream, world, 1024, cappedStream.Flush);
        Check(!capped.CanStart, "Readiness reserves space for both a request and a maximum-size outcome.");
        Reject<IOException>(() => capped.Append(Row(1, false)), "Capacity limits refuse new history instead of rotating replay tombstones.");
        Check(capped.Faulted && capped.RecordCount == 0 && cappedStream.Length == 24, "Capacity rejection writes no partial intent.");

        var failureStream = new FaultStream(); var failed = new TransferRecoveryLog(failureStream, world, Limit, failureStream.Flush);
        failureStream.Fail = true;
        Reject<IOException>(() => failed.Append(Row(1, false)), "Partial write failure cannot authorize a native mutation.");
        Check(failed.Faulted && !failed.CanStart && !failed.Append(Row(2, false)), "A failed writer stays disabled for the session.");
        Reject<InvalidDataException>(() => Open(failureStream.ToArray(), world), "Restart preserves and rejects the incomplete write.");
        var flushStream = new MemoryStream(); bool failFlush = false;
        var badFlush = new TransferRecoveryLog(flushStream, world, Limit, () => { if (failFlush) throw new IOException("simulated flush"); });
        failFlush = true;
        Reject<IOException>(() => badFlush.Append(Row(1, false)), "Durable flush failures cannot count as successful intents.");
        Check(badFlush.Faulted && badFlush.RecordCount == 0, "In-memory replay state advances only after successful durable flush.");
        var uncertain = Open(flushStream.ToArray(), world);
        Check(!uncertain.CanAppend(Row(1, false)), "A fully written but unconfirmed intent is conservatively uncertain on restart.");
        var settings = RscSettings.Parse(new[] { new System.Collections.Generic.KeyValuePair<string, string>("RecoveryFileMb", "128") }, null);
        Check(settings.RecoveryFileMb == 128 && new RscSettings().RecoveryFileMb == 64, "Recovery size cap is host-configurable and defaults to 64 MB.");
    }

    private static TransferRecoveryLog Open(byte[] bytes, Guid world)
    {
        var memory = new MemoryStream(); memory.Write(bytes, 0, bytes.Length); memory.Position = 0;
        return new TransferRecoveryLog(memory, world, Limit, memory.Flush);
    }
    private sealed class FaultStream : MemoryStream
    {
        public bool Fail;
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (Fail) { base.Write(buffer, offset, Math.Min(count, 2)); throw new IOException("simulated partial write"); }
            base.Write(buffer, offset, count);
        }
    }
}
