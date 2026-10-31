using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using static Harness;

internal static class RetainedDeliveryTests
{
    public static void Run()
    {
        var held = new RetainedDelivery(10); int inserted = 0, calls = 0;
        int Insert(int count) { calls++; inserted += count; return 0; }
        Check(!held.TryApply(9, Insert) && calls == 0 && held.Remaining == 10, "Insufficient room retains the whole reply without touching the bag.");
        Check(!held.TryApply(0, Insert) && calls == 0, "Repeated room waits never apply or drop items.");
        Check(held.TryApply(10, Insert) && inserted == 10 && calls == 1 && held.Remaining == 0, "Space admits one complete retained delivery.");
        Check(held.TryApply(10, Insert) && inserted == 10 && calls == 1, "Placement retry after completion cannot insert again.");
        Check(new RetainedDelivery(0).TryApply(0, null), "Zero-item rejection completes without an item or placement callback.");
        Reject<ArgumentOutOfRangeException>(() => new RetainedDelivery(-1), "Negative retained quantities are invalid.");
        Reject<ArgumentOutOfRangeException>(() => new RetainedDelivery(1).TryApply(-1, Insert), "Negative room never authorizes insertion.");
        held = new RetainedDelivery(10);
        Check(!held.TryApply(10, count => 6) && held.Delivered == 4 && held.Remaining == 6,
            "Unexpected partial native placement retains only the exact remainder.");
        Check(!held.TryApply(5, Insert) && inserted == 10, "Partial remainder still waits for full room.");
        Check(held.TryApply(6, count => { inserted += count; return 0; }) && inserted == 16 && held.Delivered == 10,
            "Completing a partial delivery never reapplies its prefix.");
        held = new RetainedDelivery(int.MaxValue);
        Check(held.TryApply(int.MaxValue, count => 0) && held.Delivered == int.MaxValue, "Maximum quantity accounting does not overflow.");
        foreach (int bad in new[] { -1, 11 })
        {
            held = new RetainedDelivery(10);
            Reject<InvalidOperationException>(() => held.TryApply(10, count => bad), "Invalid native remainder marks outcome uncertain.");
            Check(held.Uncertain && !held.TryApply(10, Insert), "Uncertain application is never retried or guessed.");
        }
        held = new RetainedDelivery(10);
        Reject<IOException>(() => held.TryApply(10, count => { inserted += 3; throw new IOException("native failure"); }), "Mutation failure is surfaced.");
        int afterFailure = inserted;
        Check(held.Uncertain && !held.TryApply(10, Insert) && inserted == afterFailure, "A failed native mutation blocks even when space is available.");
        held = new RetainedDelivery(10);
        Check(held.TryApply(10, count => {
            Check(!held.TryApply(10, Insert), "Reentrant callbacks cannot apply the same remainder twice."); return 0;
        }), "Original insertion can complete after rejected reentrancy.");
        EvidenceBoundary();
    }
    private static void EvidenceBoundary()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var key = new ItemKey(new byte[] { 1 });
        var stream = new MemoryStream(); var log = new TransferRecoveryLog(stream, world, 8L << 20, stream.Flush);
        var evidence = new ClientTransferEvidence(log, "alice");
        var before = new byte[] { 0 }; var reply = new byte[] { 10 }; var after = new byte[] { 10 };
        Check(evidence.Prepare(epoch, 1, "Take", reply, before) && evidence.SourceObserved(epoch, 1, "Take", before)
            && evidence.ReplyObserved(epoch, 1, "Take", reply, before), "Reply evidence is durable before retained inventory placement.");
        var guard = new TransferReplyGuard(epoch, 1, key, 10, false);
        Check(guard.TryConsume(epoch, 1, key, 10, 10, 10, false), "One authenticated reply creates the retained delivery.");
        var held = new RetainedDelivery(10); int bag = 0;
        Check(!held.TryApply(9, count => { bag += count; return 0; }) && bag == 0 && !evidence.Cursors.Single().Outcome,
            "Room wait is not recorded as an applied observation.");
        Check(!guard.TryConsume(epoch, 1, key, 10, 10, 10, false), "Wire duplicates cannot create a second held payload.");
        Check(evidence.ReplyObserved(epoch, 1, "Take", reply, new byte[] { 5 }) && evidence.Cursors.Single().Id == 2,
            "Repeated reply observation preserves its original durable intent rather than inventing a new grant.");
        Check(!evidence.Prepare(epoch, 2, "Take", reply, before), "An unresolved retained delivery cannot be followed by another evidence request.");
        Check(held.TryApply(10, count => { bag += count; return 0; }) && evidence.AppliedObserved(epoch, 1, "Take", after),
            "Only full placement permits the applied observation.");
        Check(bag == 10 && evidence.Cursors.Single().Outcome && evidence.Prepare(epoch, 2, "Take", reply, after),
            "Full application releases pending work without duplicating quantities.");
    }
}
