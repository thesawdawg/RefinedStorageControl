using System;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using static Harness;

internal static class TransferProtocolTests
{
    public static void Run()
    {
        var epoch = Guid.NewGuid();
        var other = Guid.NewGuid();
        var key = new ItemKey(new byte[] { 1, 2, 3 });
        var variant = new ItemKey(new byte[] { 1, 2, 4 });
        var host = new TransferRequestSequence();
        Check(!host.TryAccept(Guid.Empty, 1) && !host.TryAccept(epoch, 0) && !host.TryAccept(epoch, -1),
            "Empty session identities and nonpositive requests never authorize mutation.");
        Check(host.TryAccept(epoch, 1), "First request binds a connection epoch.");
        Check(!host.TryAccept(epoch, 1), "Duplicate store/take requests cannot enter routing twice.");
        Check(!host.TryAccept(other, 2), "A connection cannot silently switch its request epoch.");
        Check(host.TryAccept(epoch, 2), "A budget retry has a fresh increasing identity.");
        Check(!host.TryAccept(epoch, 1), "Old identities stay rejected after later work completes.");
        Check(host.TryAccept(epoch, long.MaxValue) && !host.TryAccept(epoch, 3), "High-water tracking cannot wrap or evict old tombstones.");
        var reconnected = new TransferRequestSequence();
        Check(reconnected.TryAccept(other, 1), "A separate transport connection can start a new session.");

        var store = new TransferReplyGuard(epoch, 1, key, 100, true);
        Check(!store.Matches(other, 1, key, 40, 100, 60, false), "Old-connection replies cannot authorize current delivery.");
        Check(!store.Matches(epoch, 2, key, 40, 100, 60, false), "Wrong request ids do not authorize delivery.");
        Check(!store.Matches(epoch, 1, variant, 40, 100, 60, false), "Returned item state must match the exact requested variant.");
        Check(!store.Matches(epoch, 1, null, 40, 100, 60, false), "Positive returns require a valid item key.");
        Check(!store.Matches(epoch, 1, key, 41, 100, 60, false), "Excess returned items fail conservation checks.");
        Check(!store.Matches(epoch, 1, key, 39, 100, 60, false), "Missing returned items fail conservation checks.");
        Check(!store.Matches(epoch, 1, key, 40, 99, 60, false), "Replies must account for the original demand.");
        Check(!store.Matches(epoch, 1, key, -1, 100, 101, false), "Negative quantities or over-acceptance are rejected.");
        Check(!store.Matches(epoch, 1, key, 40, 100, 60, true), "Budget refusals cannot claim partial acceptance.");
        Check(!store.Consumed && store.Matches(epoch, 1, key, 40, 100, 60, false), "Validation alone preserves delivery while the local player is absent.");
        Check(store.TryConsume(epoch, 1, key, 40, 100, 60, false), "One valid partial-store return authorizes delivery.");
        Check(!store.TryConsume(epoch, 1, key, 40, 100, 60, false), "Replayed replies cannot add the return a second time.");
        Check(!store.Matches(epoch, 1, key, 40, 100, 60, false), "A consumed guard rejects delayed delivery after UI close.");

        var full = new TransferReplyGuard(epoch, 2, key, 100, true);
        Check(full.TryConsume(epoch, 2, null, 0, 100, 100, false), "Fully accepted stores need no returned item payload.");
        var refused = new TransferReplyGuard(epoch, 3, key, 100, true);
        Check(refused.TryConsume(epoch, 3, key, 100, 100, 0, true), "Budget refusal returns the entire exact stack once.");
        var retry = new TransferReplyGuard(epoch, 4, key, 100, true);
        Check(!retry.TryConsume(epoch, 3, key, 100, 100, 0, true), "A previous refusal cannot complete the next budget attempt.");
        Check(retry.TryConsume(epoch, 4, key, 100, 100, 0, false), "Permission rejection also returns the whole stack once.");
        var take = new TransferReplyGuard(epoch, 5, key, 100, false);
        Check(!take.TryConsume(epoch, 5, key, 41, 100, 40, false), "Take deliveries cannot exceed the host's committed withdrawal.");
        Check(!take.TryConsume(epoch, 5, key, 39, 100, 40, false), "Take deliveries cannot silently omit committed units.");
        Check(!take.TryConsume(epoch, 5, key, 40, 100, 40, true), "Only stores use the automatic budget-return retry path.");
        Check(take.TryConsume(epoch, 5, key, 40, 100, 40, false), "Partial withdrawals retain original demand and deliver exactly moved units.");
        Check(!take.TryConsume(epoch, 5, key, 40, 100, 40, false), "Duplicate withdrawals cannot insert twice.");
        var deniedTake = new TransferReplyGuard(epoch, 6, key, 100, false);
        Check(deniedTake.TryConsume(epoch, 6, null, 0, 100, 0, false), "Zero-item failure replies release the pending take.");
        var huge = new TransferReplyGuard(epoch, 7, key, int.MaxValue, true);
        Check(!huge.TryConsume(epoch, 7, key, int.MaxValue, int.MaxValue, int.MaxValue, false), "Conservation checks cannot overflow a stack integer.");
        Reject<ArgumentException>(() => new TransferReplyGuard(Guid.Empty, 1, key, 1, true), "Pending delivery needs a nonempty session.");
        Reject<ArgumentException>(() => new TransferReplyGuard(epoch, 0, key, 1, true), "Pending delivery needs a positive request id.");
        Reject<ArgumentException>(() => new TransferReplyGuard(epoch, 1, key, 0, true), "Pending delivery needs positive demand.");
        Reject<ArgumentException>(() => new TransferReplyGuard(epoch, 1, default, 1, true), "Pending delivery needs an exact item key.");

        // Simulate routing and delivery around the SAME gates used by the game.
        // This is protocol evidence, not a native packet/co-op acceptance test.
        var simulation = new TransferRequestSequence();
        int bag = 100, storage = 0;
        bag -= 100;
        for (int duplicate = 0; duplicate < 4; duplicate++)
            if (simulation.TryAccept(epoch, 1)) storage += 60;
        var delivery = new TransferReplyGuard(epoch, 1, key, 100, true);
        for (int duplicate = 0; duplicate < 4; duplicate++)
            if (delivery.TryConsume(epoch, 1, key, 40, 100, 60, false)) bag += 40;
        Check(storage == 60 && bag == 40 && storage + bag == 100, "Repeated upload and return delivery conserve a partially deposited stack.");
        for (int duplicate = 0; duplicate < 4; duplicate++)
            if (simulation.TryAccept(epoch, 2)) storage -= 30;
        var withdrawal = new TransferReplyGuard(epoch, 2, key, 50, false);
        for (int duplicate = 0; duplicate < 4; duplicate++)
            if (withdrawal.TryConsume(epoch, 2, key, 30, 50, 30, false)) bag += 30;
        Check(storage == 30 && bag == 70 && storage + bag == 100, "Repeated withdrawal and delivery conserve the same inventory total.");
    }
}
