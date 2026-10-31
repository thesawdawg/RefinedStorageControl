using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Loadouts;
using UnityEngine;

namespace RefinedStorageControl.Game.Net
{
    internal static class RemoteRestockService
    {
        private sealed class State
        {
            public RestockSession Session;
            public ClientInfo Connection;
            public Guid Window;
            public Vector3i Pos;
            public double Seen;
            public RestockReceiptBinding Binding;
            public Guid ConfirmedEpoch;
            public long ConfirmedId;
            public int Room, RoomLimit;
            public string Note = "";
            public RestockRun Run => Session.Active;
        }
        private static readonly Dictionary<string, State> States = new Dictionary<string, State>();
        public static void Reset() { States.Clear(); }
        private static double Now => Time.realtimeSinceStartupAsDouble;
        private static void Cancel(State s)
        {
            s.Run?.Cancel();
            if (s.Binding == null && s.Run?.Pending != null)
                s.Run.Complete(s.Run.Id, s.Run.Pending.Sequence, 0, true); // No Take was bound: no inventory changed.
        }
        public static void Tick()
        {
            foreach (var s in States.Values) if (!Connected(s) || Now - s.Seen > 6) Cancel(s);
        }
        private static bool Connected(State s) => s.Connection != null && !s.Connection.disconnecting
            && ReferenceEquals(ConnectionManager.Instance.Clients.ForClientNumber(s.Connection.ClientNumber), s.Connection);
        private static IEnumerable<LoadoutCount> Backpack(State s)
        {
            var data = s.Connection.latestPlayerData;
            if (data == null || data.id != s.Connection.entityId || data.bagData == null || data.bagData.Length > LoadoutBackpackReader.MaxBytes)
                throw new InvalidOperationException("Current native backpack snapshot is unavailable.");
            return LoadoutService.SnapshotBackpack(data.bagData.ToArray());
        }
        private static void Authorize(State s)
        {
            if (DiskFile.Store?.WorldId != s.Session.World || !Connected(s) || Now - s.Seen > 6
                || !RemoteGuard.TryAuthorize(s.Connection, s.Pos, NodeKind.Terminal, out _, out _))
                throw new InvalidOperationException("Restock terminal unavailable, closed or out of reach.");
        }
        public static RestockReport Handle(ClientInfo sender, Guid world, Guid window, Vector3i pos, RestockCommand q)
        {
            State s = null; bool observing = false;
            try
            {
                if (sender?.InternalId == null || world == Guid.Empty || DiskFile.Store?.WorldId != world)
                    throw new InvalidOperationException("Restock world changed; reopen the terminal.");
                string user = sender.InternalId.CombinedString;
                if (!States.TryGetValue(user, out s))
                {
                    if (States.Count >= LoadoutStore.MaxPlayers) throw new InvalidOperationException("Restock session capacity reached.");
                    States.Add(user, s = new State { Session = new RestockSession(world, user) });
                }
                if (q.Action == RestockAction.Applied)
                {
                    var binding = s.Binding;
                    if (binding != null && binding.Epoch == q.TransferEpoch && binding.Id == q.TransferId)
                    {
                        if (!Connected(s) || s.Connection != sender || s.Window != window) Cancel(s);
                        var r = s.Run;
                        if (binding.Apply(q.Run == Guid.Empty ? r.Id : q.Run, q.Run == Guid.Empty ? binding.Ticket : q.Ticket,
                            q.TransferEpoch, q.TransferId, q.Applied))
                        { s.Binding = null; s.ConfirmedEpoch = q.TransferEpoch; s.ConfirmedId = q.TransferId; s.Note = "Full backpack delivery confirmed."; }
                    }
                    else if (q.Run == Guid.Empty) // An ordinary/recovered Take may have no live restock metadata; it grants no inventory.
                    { s.ConfirmedEpoch = q.TransferEpoch; s.ConfirmedId = q.TransferId; }
                    if (s.Connection == sender && s.Window == window) s.Seen = Now;
                }
                else if (q.Action == RestockAction.Start)
                {
                    if (s.Binding != null) throw new InvalidOperationException("Previous delivery needs its applied receipt; preserve recovery evidence.");
                    if (TransferQueue.PendingFor(sender.InternalId) > 0) throw new InvalidOperationException("Wait for the queued transfer.");
                    if (!RemoteGuard.TryAuthorize(sender, pos, NodeKind.Terminal, out _, out var reason)) throw new InvalidOperationException(reason);
                    var profile = LoadoutFile.Store?.Get(user, q.Profile);
                    if (LoadoutFile.Store?.WorldId != world || profile == null || profile.Revision != q.Revision)
                        throw new InvalidOperationException("Profile changed; refresh before restocking.");
                    s.Session.Begin(profile); s.Connection = sender; s.Window = window; s.Pos = pos; s.Seen = Now; s.Note = "";
                }
                else if (s.Connection == sender && s.Window == window)
                {
                    if (q.Action == RestockAction.Cancel) Cancel(s);
                    if (q.Action == RestockAction.Poll && q.Room >= 0 && s.Binding?.Epoch == q.TransferEpoch
                        && s.Binding.Id == q.TransferId && !s.Binding.Outcome.HasValue) s.Room = Math.Min(s.RoomLimit, q.Room);
                    s.Seen = Now;
                }
                if (s.Connection == sender && s.Window == window && s.Run?.State == RestockState.Ready)
                {
                    observing = true;
                    Authorize(s);
                    if (!TransferService.TryList(sender.InternalId, s.Pos, out var stock, out var reason)) throw new InvalidOperationException(reason);
                    var bag = Backpack(s).ToArray();
                    s.Run.Next(line => new RestockCheck(bag.Where(c => c.Item.Equals(line.Item)).Sum(c => c.Count),
                        stock.Where(e => e.Key == line.Item.Key).Sum(e => (long)e.Count), int.MaxValue,
                        LoadoutService.Resolve(line.Item, out var value) ? value.ItemClass.MaxCount : 1,
                        LoadoutService.Resolve(line.Item, out _) ? RestockGate.Ready : RestockGate.Unresolved));
                }
                return Report(s, s.Connection == sender && s.Window == window);
            }
            catch (Exception e)
            {
                if (s != null) { if (observing) Cancel(s); s.Note = e.Message; return Report(s, false); }
                return new RestockReport { Message = Short(e.Message) };
            }
        }
        private static string Short(string s) => s.Length > 256 ? s.Substring(0, 256) : s;
        private static RestockReport Report(State s, bool proposal)
        {
            var r = s.Run;
            if (r == null) return new RestockReport { Message = Short(s.Note), ConfirmedEpoch = s.ConfirmedEpoch, ConfirmedId = s.ConfirmedId };
            var rows = r.Results;
            var v = new RestockReport { Run = r.Id, Profile = r.ProfileId, Revision = r.ProfileRevision, State = r.State,
                Ticket = r.Pending?.Sequence ?? 0, Delivered = rows.Select(x => x.Delivered).ToArray(), Lines = rows.Select(x => x.State).ToArray(), Message = Short(s.Note),
                ConfirmedEpoch = s.ConfirmedEpoch, ConfirmedId = s.ConfirmedId };
            if (proposal && s.Binding == null && r.Pending != null && r.State == RestockState.Waiting)
            { v.Item = r.Pending.Item; v.Count = r.Pending.Count; v.Target = rows[r.Pending.Line].Line.Target; }
            return v;
        }
        // Called only after the existing durable Take admission. Every path writes an outcome or stays uncertain.
        public static void Take(ClientInfo sender, Guid runId, long ticket, Guid epoch, long id, Vector3i pos,
            RefinedStorageControl.Storage.ItemKey key, int requested, int room)
        {
            State s = null; ItemValue taken = null;
            try
            {
                if (!States.TryGetValue(sender.InternalId.CombinedString, out s) || s.Connection != sender || s.Pos != pos
                    || s.Run?.Id != runId || s.Run.Pending?.Sequence != ticket || s.Run.State != RestockState.Waiting
                    || s.Binding != null || s.Run.Pending.Item.Key != key || requested != s.Run.Pending.Count || room < 0)
                    throw new InvalidOperationException("Stale or already bound restock proposal.");
                Authorize(s);
                var binding = s.Binding = new RestockReceiptBinding(s.Run, epoch, id, requested);
                s.Room = s.RoomLimit = room;
                TransferQueue.EnqueueWork(sender.InternalId, () => s.Binding == binding && s.Run.State == RestockState.Waiting && Connected(s) && Now - s.Seen <= 6,
                    () => {
                        bool mutating = false;
                        try {
                        Authorize(s);
                        var line = s.Run.Results[s.Run.Pending.Line].Line;
                        if (!LoadoutService.Resolve(line.Item, out _)) return TransferService.Result.Fail("Supply reference is no longer eligible.");
                        long held = Backpack(s).Where(c => c.Item.Equals(line.Item)).Sum(c => c.Count);
                        int missing = held >= line.Target ? 0 : line.Target - (int)held;
                        int count = Math.Min(requested, Math.Min(s.Room, missing));
                        mutating = count > 0;
                        return count == 0 ? new TransferService.Result(true, 0, 0, "No current shortage or room.")
                            : TransferService.TakeItem(sender.InternalId, pos, key, count, out taken);
                        } catch (Exception e) {
                            if (mutating) s.Run.MarkUncertain(runId, ticket); else s.Run.Cancel();
                            s.Note = e.Message; return TransferService.Result.Fail(e.Message);
                        }
                    }, result => {
                        if (s.Run.State == RestockState.RecoveryRequired) return;
                        if (!TransferRecoveryFile.Complete(sender, epoch, id, "Take", pos, result.Moved, result.Moved,
                            taken, result.Reason, result.ProviderEvidence))
                        { s.Run.MarkUncertain(runId, ticket); s.Note = "Recovery outcome unavailable; preserve evidence."; return; }
                        binding.RecordOutcome(result.Moved, !result.Ok || s.Room == 0,
                            s.Room == 0 ? RestockLineState.NoRoom : !result.Ok ? (RestockLineState?)RestockLineState.Unavailable : null);
                        s.Note = result.Reason ?? "Waiting for full backpack application.";
                        var reply = NetPackageManager.GetPackage<NetPackageRscGive>().Setup(taken, result.Moved, result.Reason, id, false,
                            new RefinedStorageControl.View.TransferReceipt(requested, result.Moved, result.Reason, result.Routes), epoch);
                        LiveReplyRecovery.Remember(sender, epoch, id, "Take", reply); sender.SendPackage(reply);
                    });
            }
            catch (Exception e)
            {
                // No native mutation occurs in the admission path. Refuse without touching an unrelated active run.
                if (s?.Connection == sender && s.Run?.Id == runId && s.Run.Pending?.Sequence == ticket && s.Binding == null) Cancel(s);
                if (!TransferRecoveryFile.Complete(sender, epoch, id, "Take", pos, 0, 0, null, e.Message, null)) return;
                var reply = NetPackageManager.GetPackage<NetPackageRscGive>().Setup(null, 0, e.Message, id, false,
                    new RefinedStorageControl.View.TransferReceipt(requested, 0, e.Message), epoch);
                LiveReplyRecovery.Remember(sender, epoch, id, "Take", reply); sender.SendPackage(reply);
            }
        }
    }
}
