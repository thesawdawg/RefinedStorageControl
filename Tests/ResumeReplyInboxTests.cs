using System;
using System.Linq;
using System.Text;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class ResumeReplyInboxTests
{
    public static void Run()
    {
        var token = Guid.NewGuid(); var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        Reject<ArgumentException>(() => new ResumeReplyInbox(Guid.Empty, world, epoch, 7), "Missing token cannot own a response.");
        Reject<ArgumentException>(() => new ResumeReplyInbox(token, Guid.Empty, epoch, 7), "Missing world cannot own a response.");
        Reject<ArgumentException>(() => new ResumeReplyInbox(token, world, Guid.Empty, 7), "Missing epoch cannot own a response.");
        Reject<ArgumentException>(() => new ResumeReplyInbox(token, world, epoch, 0), "Invalid request cannot own a response.");
        var inbox = new ResumeReplyInbox(token, world, epoch, 7);
        Check(!inbox.HasObservation && !inbox.TryTake(true, world, out _), "No receipt is no authority to consume.");
        foreach (var wrong in new[] {
            new { Token = Guid.NewGuid(), World = world, Epoch = epoch, Id = 7L },
            new { Token = token, World = Guid.NewGuid(), Epoch = epoch, Id = 7L },
            new { Token = token, World = world, Epoch = Guid.NewGuid(), Id = 7L },
            new { Token = token, World = world, Epoch = epoch, Id = 8L } })
            Check(inbox.Observe(wrong.Token, wrong.World, wrong.Epoch, wrong.Id, new byte[] { 1 }) == ResumeReplyObservation.Ignored
                && !inbox.HasObservation, "Foreign frame cannot populate or poison the current recovery buffer.");
        var source = new byte[] { 1, 2, 3 };
        Check(inbox.Observe(token, world, epoch, 7, source) == ResumeReplyObservation.Accepted && inbox.HasObservation,
            "Original recovery response is retained and suppresses another dispatch.");
        source[0] = 99;
        Check(!inbox.TryTake(false, world, out _) && !inbox.TryTake(false, world, out _),
            "Temporary player absence does not consume a retained response.");
        Check(inbox.Observe(token, world, epoch, 7, new byte[] { 1, 2, 3 }) == ResumeReplyObservation.Duplicate,
            "Exact duplicate does not replace immutable received bytes.");
        Check(!inbox.TryTake(true, Guid.NewGuid(), out _), "A different loaded world cannot consume the response.");
        Check(inbox.TryTake(true, world, out var received) && received.SequenceEqual(new byte[] { 1, 2, 3 }),
            "Player return releases original cloned bytes for existing source/conservation checks.");
        Check(!inbox.TryTake(true, world, out _)
            && inbox.Observe(token, world, epoch, 7, new byte[] { 9 }) == ResumeReplyObservation.Ignored,
            "Consumption precedes application and late frames cannot deliver twice.");

        var conflict = new ResumeReplyInbox(token, world, epoch, 7);
        conflict.Observe(token, world, epoch, 7, new byte[] { 1 });
        Check(conflict.Observe(token, world, epoch, 7, new byte[] { 2 }) == ResumeReplyObservation.Conflict
            && conflict.Held && conflict.HasObservation && !conflict.TryTake(true, world, out _),
            "Conflicting original-identity frames hold delivery rather than selecting one.");
        Check(conflict.Observe(token, world, epoch, 7, new byte[] { 1 }) == ResumeReplyObservation.Ignored
            && !conflict.TryTake(true, world, out _), "Returning to the first payload cannot clear a conflict hold.");
        foreach (var invalid in new[] { null, new byte[16385] })
        {
            var bounded = new ResumeReplyInbox(token, world, epoch, 7);
            Check(bounded.Observe(token, world, epoch, 7, invalid) == ResumeReplyObservation.Conflict
                && !bounded.TryTake(true, world, out _), "Invalid or oversized payload cannot be queued or delivered.");
        }
        var maximum = new ResumeReplyInbox(token, world, epoch, 7);
        Check(maximum.Observe(token, world, epoch, 7, new byte[16384]) == ResumeReplyObservation.Accepted
            && maximum.TryTake(true, world, out var full) && full.Length == 16384, "The wire-size bound is accepted without truncation.");
        var denied = new ResumeReplyInbox(token, world, epoch, 7);
        Check(denied.Observe(token, world, epoch, 7, Array.Empty<byte>()) == ResumeReplyObservation.Accepted
            && !denied.TryTake(false, world, out _) && denied.TryTake(true, world, out var empty) && empty.Length == 0,
            "Empty unavailable response remains a correlated one-time response, never an item grant.");
        var nextSession = new ResumeReplyInbox(Guid.NewGuid(), world, epoch, 7);
        Check(nextSession.Observe(token, world, epoch, 7, new byte[] { 1 }) == ResumeReplyObservation.Ignored
            && !nextSession.TryTake(true, world, out _), "An old dispatch cannot populate a fresh session.");

        foreach (string operation in new[] { "Store", "Take", "CabinetInsert", "CabinetRemove" })
        {
            var dispatch = new ResumeDispatchCache(); var pending = new ResumeReplyInbox(token, world, epoch, 7); int grants = 0;
            byte[] Claim() { grants++; return Encoding.UTF8.GetBytes(operation); }
            var first = dispatch.Resolve(token, world, epoch, 7, operation, new byte[32], Claim);
            var repeated = dispatch.Resolve(token, world, epoch, 7, operation, new byte[32], Claim);
            Check(pending.Observe(token, world, epoch, 7, first) == ResumeReplyObservation.Accepted
                && pending.Observe(token, world, epoch, 7, repeated) == ResumeReplyObservation.Duplicate && grants == 1,
                "Each exchange type freezes one host grant across duplicate delivery.");
            Check(!pending.TryTake(false, world, out _) && pending.HasObservation, "Unavailable player leaves the exchange pending.");
            Check(pending.TryTake(true, world, out var payload) && Encoding.UTF8.GetString(payload) == operation
                && !pending.TryTake(true, world, out _) && grants == 1, "Player return neither repeats routing nor requests another grant.");
        }
    }
}
