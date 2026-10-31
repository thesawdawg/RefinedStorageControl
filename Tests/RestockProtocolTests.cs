using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Routing;
using static Harness;

internal static class RestockProtocolTests
{
    public static void Run()
    {
        var profile = Guid.NewGuid(); var runId = Guid.NewGuid(); var epoch = Guid.NewGuid();
        foreach (var action in new[] { RestockAction.Start, RestockAction.Poll, RestockAction.Cancel, RestockAction.Applied })
        {
            var q = new RestockCommand { Action = action, Profile = profile, Revision = 3, Run = runId, Ticket = 8, TransferEpoch = epoch, TransferId = 12, Applied = 4 };
            var copy = RestockCommand.Read(q.Encode());
            Check(copy.Action == action && copy.Profile == profile && copy.Revision == 3 && copy.Run == runId && copy.Ticket == 8
                && copy.TransferEpoch == epoch && copy.TransferId == 12 && copy.Applied == 4, "Restock command correlation roundtrip: " + action);
            Reject<Exception>(() => RestockCommand.Read(q.Encode().Take(7).ToArray()), "Truncated command is rejected.");
        }
        Reject<InvalidDataException>(() => new RestockCommand { Action = RestockAction.Start }.Encode(), "Start needs owned profile identity/revision.");
        Reject<InvalidDataException>(() => new RestockCommand { Action = RestockAction.Applied, Run = runId }.Encode(), "Applied receipt needs full durable identity.");
        var recovered = RestockCommand.Read(new RestockCommand { Action = RestockAction.Applied, TransferEpoch = epoch, TransferId = 12, Applied = 4 }.Encode());
        Check(recovered.Run == Guid.Empty && recovered.Ticket == 0, "Recovered Take can correlate by original durable identity without volatile run metadata.");
        Reject<InvalidDataException>(() => new RestockCommand { Action = (RestockAction)99 }.Encode(), "Unknown action is rejected.");
        Reject<InvalidDataException>(() => new RestockCommand { Applied = -1 }.Encode(), "Negative application cannot enter the protocol.");
        var room = RestockCommand.Read(new RestockCommand { TransferEpoch = epoch, TransferId = 1, Room = 0 }.Encode());
        Check(room.Room == 0 && room.TransferEpoch == epoch, "A zero-room heartbeat correlates with one pending durable transfer.");
        Reject<InvalidDataException>(() => new RestockCommand { Room = 10 }.Encode(), "Uncorrelated room updates are rejected.");
        var report = new RestockReport { Run = runId, Profile = profile, Revision = 3, State = RestockState.Waiting,
            Ticket = 9, Item = LoadoutTests.Item("wood", 1), Count = 4, Target = 100,
            Delivered = new[] { 3, 0 }, Lines = new[] { RestockLineState.Partial, RestockLineState.Pending }, Message = "Retained",
            ConfirmedEpoch = epoch, ConfirmedId = 11 };
        var frame = RestockReport.Read(report.Encode());
        Check(frame.Item.Equals(report.Item) && frame.Ticket == 9 && frame.Target == 100 && frame.Delivered.SequenceEqual(report.Delivered)
            && frame.Lines.SequenceEqual(report.Lines) && frame.ConfirmedEpoch == epoch && frame.ConfirmedId == 11, "Proposal, acknowledged identity and private progress survive a bounded frame.");
        report.Delivered = new int[200]; report.Lines = new RestockLineState[200];
        report.Item = new LoadoutItem("large", new RefinedStorageControl.Storage.ItemKey(new byte[16384]));
        Check(report.Encode().Length < 20000 && RestockReport.Read(report.Encode()).Lines.Length == 200, "Maximum results plus exact reference fit in a small standalone frame.");
        report.Lines = new RestockLineState[201];
        Reject<InvalidDataException>(() => report.Encode(), "Mismatched/oversized result arrays are rejected.");
        report.Lines = new RestockLineState[200]; report.Count = 101;
        Reject<InvalidDataException>(() => report.Encode(), "Proposal cannot exceed target.");
        report.Count = 4; report.State = RestockState.Cancelled;
        Reject<InvalidDataException>(() => report.Encode(), "Cancelled frames cannot propose a new take.");
        Check(RestockReport.Read(new RestockReport { Message = "No run" }.Encode()).Run == Guid.Empty, "No-run status is bounded without exposing profile data.");
        ReceiptSimulation();
    }
    private static void ReceiptSimulation()
    {
        var store = new LoadoutStore(Guid.NewGuid()); var item = LoadoutTests.Item("wood", 1);
        var profile = store.CreateFromLines("alice", "Supplies", new[] { new LoadoutLine(item, 15) });
        var session = new RestockSession(store.WorldId, "alice"); var run = session.Begin(profile);
        var proposal = run.Next(l => new RestockCheck(0, 100, int.MaxValue, 10)); var epoch = Guid.NewGuid();
        var binding = new RestockReceiptBinding(run, epoch, 4, proposal.Count);
        Check(!binding.Apply(run.Id, proposal.Sequence, epoch, 4, 10), "Acknowledgement cannot precede the durable source outcome.");
        binding.RecordOutcome(7, false);
        Check(run.Results[0].Delivered == 0 && run.State == RestockState.Waiting, "Source debit alone is not credited as backpack delivery.");
        Reject<InvalidOperationException>(() => binding.RecordOutcome(7, false), "Duplicate outcomes cannot rewrite transfer binding.");
        Check(!binding.Apply(Guid.NewGuid(), proposal.Sequence, epoch, 4, 7)
            && !binding.Apply(run.Id, proposal.Sequence + 1, epoch, 4, 7)
            && !binding.Apply(run.Id, proposal.Sequence, Guid.NewGuid(), 4, 7)
            && !binding.Apply(run.Id, proposal.Sequence, epoch, 5, 7)
            && !binding.Apply(run.Id, proposal.Sequence, epoch, 4, 6), "Foreign, stale, partial or mismatched applied receipts are inert.");
        var delivery = new RetainedDelivery(7); int bag = 0;
        Check(!delivery.TryApply(6, n => { bag += n; return 0; }) && run.Results[0].Delivered == 0, "Retained overflow remains uncredited and blocks a new run.");
        Reject<InvalidOperationException>(() => session.Begin(profile), "Repeated Start cannot replace a pending remote delivery.");
        run.Cancel();
        Check(run.State == RestockState.Stopping && delivery.TryApply(7, n => { bag += n; return 0; }), "Close/cancel preserves committed in-flight custody.");
        Check(binding.Apply(run.Id, proposal.Sequence, epoch, 4, delivery.Delivered) && run.State == RestockState.Cancelled
            && run.Results[0].Delivered == bag && bag == 7, "Late full application credits exactly once and closes cancellation.");
        Check(!binding.Apply(run.Id, proposal.Sequence, epoch, 4, 7) && run.Results[0].Delivered == 7, "Lost acknowledgement response can be retried without double credit.");
        run = session.Begin(profile); proposal = run.Next(l => new RestockCheck(7, 100, 100, 10));
        Check(proposal.Count == 8, "A new explicit run uses actual current backpack shortage.");
        Reject<ArgumentException>(() => new RestockReceiptBinding(run, epoch, 5, 9), "Binding cannot exceed the frozen proposal.");
        binding = new RestockReceiptBinding(run, epoch, 5, 8);
        Reject<InvalidOperationException>(() => binding.RecordOutcome(9, false), "Source outcome cannot exceed the admitted request.");
        run.MarkUncertain(run.Id, proposal.Sequence);
        Check(!binding.Apply(run.Id, proposal.Sequence, epoch, 5, 0) && run.State == RestockState.RecoveryRequired,
            "Unknown source outcome cannot be converted into an assumed zero receipt.");
        Reject<InvalidOperationException>(() => session.Begin(profile), "Uncertain delivery blocks replacement.");
        run = new RestockSession(store.WorldId, "alice").Begin(profile);
        proposal = run.Next(l => new RestockCheck(0, 100, 100, 10));
        binding = new RestockReceiptBinding(run, epoch, 6, 10); binding.RecordOutcome(0, true, RestockLineState.NoRoom);
        Check(binding.Apply(run.Id, proposal.Sequence, epoch, 6, 0) && run.Results[0].State == RestockLineState.NoRoom,
            "Known zero-room refusal is attributable and ends the line without an endless reproposal loop.");
    }
}
