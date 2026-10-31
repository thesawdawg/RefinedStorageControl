using System;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Loadouts;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    // Local host only. Remote players must use durable client delivery, not server EntityPlayer.bag.
    internal static class HostRestockService
    {
        private static RestockSession _session;
        private static bool _queued;
        private static string _note = "";
        public static RestockRun Run => _session?.Active;
        public static string Status => Run == null ? "" : "Restock: " + Run.State + " | delivered "
            + Run.Results.Sum(r => (long)r.Delivered) + " | " + _note;
        public static void Reset() { Run?.Cancel(); _session = null; _queued = false; _note = ""; }
        public static void Cancel() { Run?.Cancel(); }

        public static void Start(EntityPlayerLocal player, Vector3i pos, Guid profileId, long revision, Func<bool> windowOpen)
        {
            if (!ConnectionManager.Instance.IsServer) throw new InvalidOperationException("Remote restock delivery is not available yet.");
            var world = DiskFile.Store?.WorldId ?? Guid.Empty;
            var actor = Platform.PlatformManager.InternalLocalUserIdentifier;
            if (!Valid(player, pos, world, windowOpen)) throw new InvalidOperationException("Terminal unavailable or out of reach.");
            if (_queued || TransferQueue.PendingFor(actor) > 0) throw new InvalidOperationException("Wait for the pending transfer.");
            var store = LoadoutFile.Store;
            var profile = store?.WorldId == world ? store.Get(actor.CombinedString, profileId) : null;
            if (profile == null || profile.Revision != revision) throw new InvalidOperationException("Profile changed; refresh before restocking.");
            if (_session == null || _session.World != world || _session.Actor != actor.CombinedString)
                _session = new RestockSession(world, actor.CombinedString);
            var run = _session.Begin(profile); _note = "";
            bool Live() => Run == run && Valid(player, pos, world, windowOpen);
            RestockCheck Observe(LoadoutLine line)
            {
                if (!Live()) throw new InvalidOperationException("Terminal closed or unavailable.");
                if (!TransferService.TryList(actor, pos, out var stock, out string error)) throw new InvalidOperationException(error);
                if (!LoadoutService.Resolve(line.Item, out var value)) return new RestockCheck(0, 0, 0, 1, RestockGate.Unresolved);
                long held = LoadoutService.Backpack(player).Where(c => c.Item.Equals(line.Item)).Sum(c => c.Count);
                long available = stock.Where(e => e.Key == line.Item.Key).Sum(e => (long)e.Count);
                return new RestockCheck(held, available, new BagEndpoint(player).RoomFor(line.Item.Key, value.ItemClass.MaxCount), value.ItemClass.MaxCount);
            }
            void QueueNext()
            {
                if (run.State != RestockState.Ready || !Live()) { if (!Live()) run.Cancel(); return; }
                _queued = true;
                TransferQueue.EnqueueWork(actor, () => Live() && (run.State == RestockState.Ready || run.State == RestockState.Waiting), () => {
                    bool mutationStarted = false;
                    try
                    {
                        var attempt = run.Pending ?? run.Next(Observe);
                        if (attempt == null) return new TransferService.Result(true, 0, 0, null);
                        // Re-read after every budget wait. A proposal is never permission to use stale room/counts.
                        var check = Observe(new LoadoutLine(attempt.Item, profile.Lines[attempt.Line].Target));
                        int missing = check.Held >= profile.Lines[attempt.Line].Target ? 0 : profile.Lines[attempt.Line].Target - (int)check.Held;
                        int count = (int)Math.Min(attempt.Count, Math.Min((long)missing, Math.Min(check.Available, check.Room)));
                        if (check.Gate != RestockGate.Ready || count == 0)
                        { run.Complete(run.Id, attempt.Sequence, 0); return new TransferService.Result(true, 0, 0, null); }
                        mutationStarted = true;
                        var result = TransferService.Withdraw(actor, pos, attempt.Item.Key, count, new BagEndpoint(player));
                        if (!result.BudgetLimited) run.Complete(run.Id, attempt.Sequence, result.Moved, stopLine: !result.Ok);
                        _note = result.Reason ?? "";
                        return result;
                    }
                    catch (Exception e)
                    {
                        // No guessed rollback if native mutation threw. Keep pending intent blocked for inspection.
                        if (mutationStarted && run.Pending != null) run.MarkUncertain(run.Id, run.Pending.Sequence);
                        else
                        {
                            run.Cancel();
                            if (run.Pending != null) run.Complete(run.Id, run.Pending.Sequence, 0, stopLine: true);
                        }
                        _note = e.Message;
                        return TransferService.Result.Fail(e.Message);
                    }
                }, result => {
                    if (Run != run) return;
                    _queued = false;
                    if (!result.Ok) { run.Cancel(); _note = result.Reason ?? ""; }
                    if (!Live() || run.State == RestockState.Stopping)
                    {
                        run.Cancel();
                        if (run.Pending != null && run.State != RestockState.RecoveryRequired)
                            run.Complete(run.Id, run.Pending.Sequence, 0, stopLine: true); // Cancelled queued intent never executed.
                    }
                    if (run.State == RestockState.Ready) QueueNext();
                });
            }
            QueueNext();
        }
        private static bool Valid(EntityPlayerLocal player, Vector3i pos, Guid world, Func<bool> open)
            => player != null && world != Guid.Empty && DiskFile.Store?.WorldId == world && GameManager.Instance.World != null && open()
            && Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * .5f) <= 8f
            && RscBlocks.TryGetRole(GameManager.Instance.World.GetBlock(pos).Block, out var role, out _) && role == NodeKind.Terminal;
    }
}
