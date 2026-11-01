using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Supply;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class SupplyGrant
    {
        internal Guid Id, World, Controller, Request, Window;
        internal string Actor;
        internal EntityPlayer Player;
        internal Vector3i TerminalPosition;
        internal object Terminal;
        internal LoadoutItem Item;
        internal int Count;
        internal double Expires;
    }
    internal static class SupplyContributions
    {
        private const int MaxPermits = 4096;
        private static readonly Dictionary<Guid, SupplyGrant> Permits = new Dictionary<Guid, SupplyGrant>();
        internal static void Reset() { Permits.Clear(); HostSupplyContribution.Status = ""; }
        internal static void Shutdown()
        { foreach (var grant in Permits.Values.ToArray()) Release(grant); Reset(); }
        internal static SupplyGrant Prepare(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i pos, Guid window,
            SupplyScope scope, SupplyRequest request, int line, int count)
        {
            Tick(); var store = SupplyBoardFile.Require();
            if (window == Guid.Empty || line < 0 || line >= request.Lines.Count || count < 1 || Permits.Count >= MaxPermits)
                throw new InvalidOperationException("Contribution selection/amount or approval capacity unavailable.");
            var item = request.Lines[line].Item;
            if (!LoadoutService.Resolve(item, out _)) throw new InvalidOperationException("Requested exact item is unresolved.");
            var board = store.Get(actor.CombinedString, scope.Controller); var id = Guid.NewGuid();
            var start = store.BeginContribution(id, actor.CombinedString, scope.Controller, request.Id, item, count,
                board.Revision, request.Revision, reference => LoadoutService.Resolve(reference, out _));
            if (!start.IsNew) throw new InvalidOperationException("Contribution identity already used.");
            SupplyBoardFile.Commit(); // Reserve metadata headroom durably before ANY client source debit.
            var grant = new SupplyGrant { Id = id, World = store.World, Controller = scope.Controller, Request = request.Id, Window = window,
                Actor = actor.CombinedString, Player = player, TerminalPosition = pos, Terminal = scope.Terminal,
                Item = item, Count = start.Operation.Allowance, Expires = Time.realtimeSinceStartupAsDouble + 15 };
            Permits.Add(id, grant); return grant;
        }
        internal static void Close(string actor, Guid window)
        {
            foreach (var grant in Permits.Values.Where(g => g.Actor == actor && g.Window == window).ToArray()) Release(grant);
        }
        internal static void Revoke(string actor, Guid controller)
        { foreach (var grant in Permits.Values.Where(g => g.Actor == actor && g.Controller == controller).ToArray()) Release(grant); }
        internal static void Tick()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            foreach (var grant in Permits.Values.Where(g => now > g.Expires).ToArray()) Release(grant);
        }
        private static void Release(SupplyGrant grant)
        {
            Permits.Remove(grant.Id);
            try { SupplyBoardFile.Require().CompleteContribution(grant.Id, 0); SupplyBoardFile.Commit(); }
            catch (Exception e) { RscLog.Warning("Unused supply approval remains pending; no routing/replay: " + e.Message); }
        }
        internal static SupplyGrant Consume(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i pos, Guid permit, LoadoutItem item, int count)
        {
            Tick();
            if (!Permits.TryGetValue(permit, out var grant) || actor == null || grant.Actor != actor.CombinedString || player != grant.Player)
                throw new InvalidOperationException("Contribution approval expired or belongs to another player. No routing repeated.");
            Permits.Remove(permit); // One use even if current authority refuses it.
            try
            {
                if (pos != grant.TerminalPosition || count < 1 || count > grant.Count || !grant.Item.Equals(item))
                    throw new InvalidOperationException("Contribution item, amount or terminal changed.");
                var scope = SupplyAccess.Resolve(actor, player, pos, grant.World);
                if (scope.Controller != grant.Controller || !ReferenceEquals(scope.Terminal, grant.Terminal))
                    throw new InvalidOperationException("Controller/terminal instance changed.");
                var board = SupplyBoardFile.Require().Get(actor.CombinedString, grant.Controller);
                var request = board.Requests.FirstOrDefault(r => r.Id == grant.Request);
                if (!board.Available || request == null || request.Status == SupplyRequestStatus.Cancelled || request.Status == SupplyRequestStatus.Fulfilled)
                    throw new InvalidOperationException("Supply request is no longer open.");
                return grant;
            }
            catch { Release(grant); throw; }
        }
        internal static void Complete(SupplyGrant grant, int accepted)
        {
            if (grant == null) return;
            SupplyBoardFile.Require().CompleteContribution(grant.Id, accepted); SupplyBoardFile.Commit();
        }
    }
    internal static class HostSupplyContribution
    {
        internal static string Status = "";
        internal static void Contribute(EntityPlayerLocal player, Vector3i pos, Guid permit, LoadoutItem item, int approved)
        {
            try
            {
                var actor = Platform.PlatformManager.InternalLocalUserIdentifier;
                var bag = new BagEndpoint(player); int slot = -1;
                for (int i = 0; i < bag.Grid.Length; i++)
                    if (!bag.SlotLocked(i) && bag.KeyAt(i).HasValue && bag.KeyAt(i).Value == item.Key) { slot = i; break; }
                if (slot < 0) throw new InvalidOperationException("No unlocked matching backpack stack; approval will expire without moving items.");
                int count = Math.Min(approved, bag.Grid[slot].count);
                var grant = SupplyContributions.Consume(actor, player, pos, permit, item, count);
                var scope = SupplyAccess.Resolve(actor, player, pos, grant.World);
                var result = TransferService.DepositCore(scope.Network, actor, bag.Grid, bag.Grid[slot].itemValue, count, "explicit supply contribution", captureEvidence: true);
                int moved = result.Ok ? result.Moved : 0;
                if (moved > 0) { bag.Take(slot, moved); bag.MarkModified(); }
                // Begin is already durable; exceptions after routing leave a pending receipt, never a retry/refund.
                SupplyContributions.Complete(grant, moved);
                Status = "Contributed " + moved + "; " + (count - moved) + " left in backpack. " + (result.Reason ?? "");
            }
            catch (Exception e) { Status = "Contribution stopped; inspect board/backpack before another attempt. " + e.Message; }
        }
    }
}
