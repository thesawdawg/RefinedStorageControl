using System;
using System.Linq;
using RefinedStorageControl.Loadouts;
using static Harness;

internal static class RestockRunTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var store = new LoadoutStore(world);
        var wood = LoadoutTests.Item("wood", 1); var ammo = LoadoutTests.Item("ammo", 2);
        var profile = store.CreateFromLines("alice", "Supplies", new[] { new LoadoutLine(wood, 20), new LoadoutLine(ammo, 10) });
        var session = new RestockSession(world, "alice"); var run = session.Begin(profile);
        var bytes = LoadoutTests.Save(store); store.Dirty = false;
        var first = run.Next(l => new RestockCheck(5, 100, 100, 4));
        Check(first.Line == 0 && first.Count == 4 && first.Item.Equals(wood), "Restock bounds each intent by current stack batch and exact reference.");
        int calls = 0;
        Check(run.Next(l => { calls++; return new RestockCheck(0, 100, 100, 10); }) == null && calls == 0,
            "Pending receipt blocks another attempt and observation.");
        Reject<InvalidOperationException>(() => session.Begin(profile), "Repeated begin cannot replace an active operation.");
        Check(!run.Complete(Guid.NewGuid(), first.Sequence, 4) && !run.Complete(run.Id, first.Sequence + 1, 4), "Foreign/stale receipt identities are inert.");
        Reject<ArgumentOutOfRangeException>(() => run.Complete(run.Id, first.Sequence, 5), "Receipt cannot credit more than the dispatched batch.");
        Check(run.Pending == first && run.Results[0].Delivered == 0, "Invalid receipt preserves pending state without credit.");
        Check(run.Complete(run.Id, first.Sequence, 3), "Partial actual delivery credits only acknowledged items.");
        Check(!run.Complete(run.Id, first.Sequence, 3) && run.Results[0].Delivered == 3, "Duplicate receipt cannot double-credit delivery.");
        var second = run.Next(l => new RestockCheck(8, 100, 1, 100));
        Check(second.Line == 1 && second.Count == 1, "Round robin reaches the next line and respects current room/shortage.");
        run.Complete(run.Id, second.Sequence, 1);
        var third = run.Next(l => new RestockCheck(19, 100, 100, 100));
        Check(third.Line == 0 && third.Count == 1, "Rechecks held counts before every batch instead of trusting initial preview.");
        run.Complete(run.Id, third.Sequence, 1);
        run.Next(l => new RestockCheck(long.MaxValue, long.MaxValue, int.MaxValue, int.MaxValue));
        Check(run.State == RestockState.Completed && run.Results.All(r => r.State == RestockLineState.Filled), "Over-target held counts finish without overflow or surplus clearing.");
        Check(run.Results.Sum(r => r.Delivered) == 5 && !store.Dirty && LoadoutTests.Save(store).SequenceEqual(bytes), "Execution accounting is independent of profile metadata.");
        var snapshot = run.Results; snapshot[0] = null;
        Check(run.Results[0] != null, "Result arrays cannot mutate internal run state.");

        run = session.Begin(profile);
        Check(run.Next(l => new RestockCheck(0, 100, 100, 5, RestockGate.BudgetWait)) == null && run.State == RestockState.Ready && run.Pending == null,
            "Budget exhaustion defers without consuming an attempt or ending the run.");
        first = run.Next(l => new RestockCheck(0, 100, 100, 5));
        run.Cancel();
        Check(run.State == RestockState.Stopping && run.Pending == first, "Cancel preserves the outstanding receipt rather than assuming rollback.");
        Reject<InvalidOperationException>(() => session.Begin(profile), "Cancelled in-flight work still blocks replacement.");
        Check(run.Next(l => throw new Exception()) == null, "Cancellation prevents any new observation or dispatch.");
        run.Complete(run.Id, first.Sequence, 2);
        Check(run.State == RestockState.Cancelled && run.Results.Sum(r => r.Delivered) == 2 && run.Pending == null, "Late confirmed delivery survives cancellation exactly once.");

        run = session.Begin(profile); first = run.Next(l => new RestockCheck(0, 10, 10, 10));
        Check(!run.MarkUncertain(Guid.NewGuid(), first.Sequence), "Foreign uncertainty cannot change the run.");
        Check(run.MarkUncertain(run.Id, first.Sequence) && run.State == RestockState.RecoveryRequired, "Uncertain delivery stops instead of replaying withdrawal.");
        run.Cancel();
        Check(run.State == RestockState.RecoveryRequired && run.Next(l => throw new Exception()) == null, "Cancel cannot erase recovery uncertainty.");
        Reject<InvalidOperationException>(() => session.Begin(profile), "Recovery pending blocks repeated starts.");
        run.Complete(run.Id, first.Sequence, 4);
        Check(run.State == RestockState.Cancelled && run.Results[0].Delivered == 4, "Recovered receipt closes the run without automatic continuation.");

        foreach (var gate in new[] { RestockGate.Denied, RestockGate.Unresolved, RestockGate.NoRoom, RestockGate.Unavailable })
        {
            run = session.Begin(profile);
            Check(run.Next(l => new RestockCheck(0, 100, 100, 100, gate)) == null && run.State == RestockState.Completed
                && run.Results.All(r => r.Delivered == 0 && r.State.ToString() == gate.ToString()), "Blocked line has attributable result without delivery: " + gate);
        }
        run = session.Begin(profile);
        first = run.Next(l => l.Item.Equals(wood) ? new RestockCheck(0, 0, 10, 10) : new RestockCheck(0, 100, 10, 10));
        Check(first.Line == 1 && run.Results[0].State == RestockLineState.Unavailable, "Unavailable early line does not block later supplies.");
        run.Complete(run.Id, first.Sequence, 3, stopLine: true);
        Check(run.State == RestockState.Completed && run.Results[1].State == RestockLineState.Partial && run.Results[1].Delivered == 3, "Final partial result retains actual delivery and ends the line.");
        run = session.Begin(profile); run.Next(l => new RestockCheck(0, 100, 0, 10));
        Check(run.State == RestockState.Completed && run.Results.All(r => r.State == RestockLineState.NoRoom), "No room produces no transfer and no overflow drop.");
        run = session.Begin(profile);
        Reject<InvalidOperationException>(() => run.Next(l => throw new InvalidOperationException("offline")), "Failed read cancels before any dispatch.");
        Check(run.State == RestockState.Cancelled && run.Pending == null, "Read failure never invents an in-flight delivery.");
        run = session.Begin(profile);
        Check(run.Next(l => { run.Cancel(); return new RestockCheck(0, 100, 100, 10); }) == null && run.State == RestockState.Cancelled,
            "Cancellation during revalidation prevents dispatch.");
        Reject<ArgumentException>(() => new RestockSession(Guid.Empty, "alice"), "Session requires world identity.");
        Reject<ArgumentException>(() => new RestockCheck(-1, 1, 1, 1), "Negative observations are invalid.");
        Reject<ArgumentException>(() => new RestockCheck(0, 1, 1, 0), "Batch maximum must be positive.");
        var empty = store.Create("alice", "Empty");
        Check(session.Begin(empty).State == RestockState.Completed, "Empty profile completes without dispatch.");
        BoundedConsumption(store, wood);
    }
    private static void BoundedConsumption(LoadoutStore store, LoadoutItem item)
    {
        var random = new Random(42);
        for (int i = 0; i < 75; i++)
        {
            int target = random.Next(1, 500), held = random.Next(0, target + 20), initialHeld = held;
            var profile = new LoadoutProfile(Guid.NewGuid(), "Frozen", 1, new[] { new LoadoutLine(item, target) });
            var run = new RestockSession(store.WorldId, "alice").Begin(profile); int delivered = 0, batches = 0;
            while (run.State == RestockState.Ready)
            {
                int room = random.Next(1, 25), stock = random.Next(1, 25), batch = random.Next(1, 25);
                var attempt = run.Next(l => new RestockCheck(held, stock, room, batch));
                if (attempt == null) break;
                Check(attempt.Count <= Math.Min(target - held, Math.Min(stock, Math.Min(room, batch))), "Simulated batch fits all fresh constraints.");
                int actual = random.Next(1, attempt.Count + 1); held += actual; delivered += actual; batches++;
                run.Complete(run.Id, attempt.Sequence, actual);
                if (random.Next(2) == 0) held = Math.Max(0, held - random.Next(1, 30)); // Consumption must not create an endless run.
                Check(delivered <= Math.Max(0, target - initialHeld), "A run cannot chase consumption beyond its initial shortage.");
                if (batches > target) throw new Exception("Unbounded restock run.");
            }
            Check(run.State == RestockState.Completed && run.Results[0].Delivered == delivered, "Finite simulated run preserves exact delivered total.");
        }
    }
}
