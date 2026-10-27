using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class ClientEvidenceTests
{
    private const long Limit = 8L * 1024 * 1024;
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        var memory = new MemoryStream(); int flushes = 0;
        var log = new TransferRecoveryLog(memory, world, Limit, () => flushes++);
        var client = new ClientTransferEvidence(log, "alice");
        var request = new byte[] { 100 }; var before = new byte[] { 100, 0 }; var removed = new byte[] { 0, 0 };
        var reply = new byte[] { 60, 40 }; var applied = new byte[] { 40, 60 };
        Check(!client.SourceObserved(epoch, 1, "Store", removed), "Source evidence cannot precede a durable prepare record.");
        Check(!client.ReplyObserved(epoch, 1, "Store", reply, removed), "An unsolicited reply cannot create a client delivery record.");
        Check(!client.AppliedObserved(epoch, 1, "Store", applied), "Delivery completion cannot exist without a recorded reply.");
        Check(client.Prepare(epoch, 1, "Store", request, before) && flushes == 2, "Preparing source evidence flushes before permitting removal.");
        Check(!client.Prepare(epoch, 2, "Take", request, before), "Another request cannot pass an unobserved source transition.");
        Check(!client.SourceObserved(epoch, 1, "Take", removed), "Source observation must name the original operation.");
        Check(client.SourceObserved(epoch, 1, "Store", removed), "Post-removal backpack state is recorded before upload.");
        Check(!client.Prepare(epoch, 2, "Take", request, before), "A sent request stays pending until reply and application observations exist.");
        var awaiting = Reload(memory.ToArray(), world);
        Check(awaiting.Cursors.Single().Outcome && (awaiting.Cursors.Single().Id & 1) == 1, "Reload distinguishes source-observed waiting-for-reply evidence.");
        Check(!awaiting.Prepare(epoch, 2, "Store", request, before), "Reconnect never resumes or replaces an interrupted old-epoch request.");
        Check(awaiting.Prepare(Guid.NewGuid(), 1, "Take", request, before), "A new session can record its own evidence without replaying the old session.");
        Check(client.ReplyObserved(epoch, 1, "Store", reply, Array.Empty<byte>()), "A valid reply is durable even while the local player is unavailable.");
        int count = log.RecordCount;
        Check(client.ReplyObserved(epoch, 1, "Store", reply, applied) && log.RecordCount == count,
            "Deferred replay matching ignores later backpack changes and does not append the reply twice.");
        Check(!client.ReplyObserved(epoch, 1, "Store", new byte[] { 61, 39 }, applied), "Changed reply content cannot replace the first durable observation.");
        Check(!client.AppliedObserved(epoch, 1, "Take", applied), "An unrelated operation cannot finish a delivery observation.");
        var delivering = Reload(memory.ToArray(), world);
        Check(!delivering.Cursors.Single().Outcome && (delivering.Cursors.Single().Id & 1) == 0,
            "Reload distinguishes reply-observed from application-observed evidence without restoring items.");
        Check(client.AppliedObserved(epoch, 1, "Store", applied), "Post-delivery backpack state completes the evidence sequence.");
        Check(!client.AppliedObserved(epoch, 1, "Store", applied), "Duplicate delivery observations cannot append another completion.");
        var finished = Reload(memory.ToArray(), world);
        Check(finished.Cursors.Single().Outcome && finished.Cursors.Single().Id == 2, "Clean reload retains an application observation, not a native-save guarantee.");
        Check(finished.Prepare(epoch, 2, "Take", request, applied), "A completed request permits the next increasing request.");
        Reject<ArgumentOutOfRangeException>(() => finished.Prepare(epoch, long.MaxValue, "Take", request, before), "Two-step identities never overflow.");
        Reject<ArgumentException>(() => new ClientTransferEvidence(log, "bob"), "Another player's file cannot be used as current client evidence.");
        var hostStream = new MemoryStream(); var hostLog = new TransferRecoveryLog(hostStream, world, Limit, hostStream.Flush);
        hostLog.Append(new RecoveryRecord("alice", epoch, 1, false, "Store", request));
        Reject<ArgumentException>(() => new ClientTransferEvidence(hostLog, "alice"), "Host intent records cannot masquerade as client phase records.");
        var smallStream = new MemoryStream(); var small = new TransferRecoveryLog(smallStream, world, 4L * 1024 * 1024, smallStream.Flush);
        Check(!new ClientTransferEvidence(small, "alice").CanBegin, "Client capacity reserves four maximum-size frames before source removal.");

        // Fail each durable boundary in turn. Fully written but unconfirmed
        // frames may exist on reload; none of these readers execute inventory.
        for (int boundary = 2; boundary <= 5; boundary++)
        {
            int current = 0;
            var failedStream = new MemoryStream();
            var failedLog = new TransferRecoveryLog(failedStream, world, Limit, () => { if (++current == boundary) throw new IOException("simulated flush"); });
            var failed = new ClientTransferEvidence(failedLog, "alice");
            Reject<IOException>(() =>
            {
                failed.Prepare(epoch, 1, "Store", request, before);
                failed.SourceObserved(epoch, 1, "Store", removed);
                failed.ReplyObserved(epoch, 1, "Store", reply, removed);
                failed.AppliedObserved(epoch, 1, "Store", applied);
            }, "A failed client evidence flush never counts as a confirmed observation.");
            Check(!failed.CanBegin && failedLog.Faulted, "Evidence IO failure pauses subsequent requests.");
            var recovery = Reload(failedStream.ToArray(), world);
            Check(recovery.Cursors.Length == 1, "Reload retains the interrupted session for inspection, without speculative refund.");
        }
        var configured = RscSettings.Parse(new[] { new System.Collections.Generic.KeyValuePair<string, string>("ClientRecoveryFileMb", "128") }, null);
        Check(configured.ClientRecoveryFileMb == 128 && new RscSettings().ClientRecoveryFileMb == 64, "Client evidence has an independent local size cap.");
    }
    private static ClientTransferEvidence Reload(byte[] bytes, Guid world)
    {
        var memory = new MemoryStream(); memory.Write(bytes, 0, bytes.Length); memory.Position = 0;
        return new ClientTransferEvidence(new TransferRecoveryLog(memory, world, Limit, memory.Flush), "alice");
    }
}
