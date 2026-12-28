using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using RefinedStorageControl.Storage;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class StockNativeSnapshot
    {
        internal TransferService.Network Network;
        internal object TerminalStamp;
        public StockTargetSet Scope { get; internal set; }
        public IReadOnlyList<LoadoutCount> Stored { get; internal set; }
        public IReadOnlyList<StockShortage> Shortages { get; internal set; }
    }
    internal sealed class StockNativeReview
    {
        internal readonly Vector3i Terminal;
        internal readonly EntityPlayer Player;
        internal readonly object TerminalStamp;
        internal readonly StockCraftConfirmation Confirmation;
        public StockCraftPlan Plan => Confirmation.Reviewed;
        internal StockNativeReview(Vector3i terminal, EntityPlayer player, StockNativeSnapshot snapshot, StockCraftPlan plan)
        { Terminal = terminal; Player = player; TerminalStamp = snapshot.TerminalStamp; Confirmation = new StockCraftConfirmation(plan); }
    }

    // Host main-thread boundary. Actor/player must come from authenticated Sender or the host's
    // local identity, never uploaded actor/controller fields. No UI/RPC publishes these yet.
    internal static class StockService
    {
        public static StockNativeSnapshot Read(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i terminal, Guid world)
        {
            var native = GameManager.Instance?.World;
            if (!ConnectionManager.Instance.IsServer || native == null || actor == null || player == null
                || native.GetEntity(player.entityId) != player || world == Guid.Empty || DiskFile.Store?.WorldId != world
                || !(Vector3.Distance(player.position, terminal.ToVector3() + Vector3.one * .5f) <= 8f)
                || native.GetBlock(terminal).ischild
                || !RscBlocks.TryGetRole(native.GetBlock(terminal).Block, out var role, out _) || role != NodeKind.Terminal)
                throw new InvalidOperationException("The terminal, player or world is unavailable. Reopen it.");
            if (!TransferService.TryResolveNetwork(terminal, out var net, out string reason)) throw new InvalidOperationException(reason);
            if (!BlockIdentity.Controllers.TryResolve(RscBlocks.FromNodeId(net.Controller), out var controller, out reason)) throw new InvalidOperationException(reason);
            var store = StockTargetFile.Store ?? throw new InvalidOperationException(StockTargetFile.Error ?? "Keep-stock plans are unavailable.");
            if (store.World != world) throw new InvalidOperationException("Keep-stock world changed. Reopen the terminal.");
            var stamp = native.GetTileEntity(terminal) ?? throw new InvalidOperationException("The terminal entity is unavailable.");
            var counts = new Dictionary<LoadoutItem, long>();
            foreach (var provider in net.Providers)
                if (!provider.InUse && provider.CanView(actor))
                {
                    // Aggregate each provider separately so int-based terminal totals cannot overflow
                    // before the stock planner's long/saturating totals see them. No backpack input.
                    var entries = new Dictionary<ItemKey, TransferService.Entry>(); provider.AddEntries(entries);
                    foreach (var e in entries.Values)
                    {
                        if (e.Count < 0) throw new InvalidOperationException("Stored count overflow; stock is unavailable.");
                        if (!LoadoutService.TryItem(e.Sample, out var item)) continue;
                        counts.TryGetValue(item, out long n); counts[item] = n > long.MaxValue - e.Count ? long.MaxValue : n + e.Count;
                    }
                }
            var stored = counts.Select(c => new LoadoutCount(c.Key, c.Value)).ToArray();
            var scope = store.Get(actor.CombinedString, controller);
            CraftService.StockWorkFor(actor, net, controller, out var work, out var hints);
            return new StockNativeSnapshot { Network = net, TerminalStamp = stamp, Scope = scope, Stored = Array.AsReadOnly(stored),
                Shortages = Array.AsReadOnly(StockPreview.Build(scope, stored, work, item => LoadoutService.Resolve(item, out _), hints)) };
        }

        private static void Match(StockNativeSnapshot snapshot, Guid controller, long revision)
        {
            if (controller == Guid.Empty || snapshot.Scope.Controller != controller || snapshot.Scope.Revision != revision)
                throw new InvalidOperationException("Controller or targets changed. Refresh first.");
        }
        public static StockTargetSet SetTarget(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i terminal,
            Guid world, Guid controller, long revision, LoadoutItem item, int target)
        {
            var snapshot = Read(actor, player, terminal, world); Match(snapshot, controller, revision);
            if (item == null || target < 0) throw new ArgumentException("Invalid target.");
            bool existing = snapshot.Scope.Lines.Any(l => l.Item.Equals(item));
            if (target > 0 && (!LoadoutService.Resolve(item, out _) || (!existing && !snapshot.Stored.Any(c => c.Item.Equals(item) && c.Count > 0))))
                throw new InvalidOperationException("Choose an eligible supply currently visible in storage.");
            return StockTargetFile.Store.Set(actor.CombinedString, snapshot.Scope.Controller, revision, item, target);
        }

        public static IReadOnlyList<StockRecipe> Recipes(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i terminal,
            Guid world, Guid controller, long revision, LoadoutItem item)
        {
            var snapshot = Read(actor, player, terminal, world); Match(snapshot, controller, revision);
            var shortage = snapshot.Shortages.FirstOrDefault(s => s.Line.Item.Equals(item));
            if (shortage == null || !shortage.Resolved || shortage.Missing == 0) return Array.Empty<StockRecipe>();
            return CraftService.StockRecipes(actor, player, snapshot.Network, item).AsReadOnly();
        }
        private static StockCraftPlan Plan(PlatformUserIdentifierAbs actor, EntityPlayer player, StockNativeSnapshot snapshot,
            LoadoutItem item, int recipeIndex, int explicitCrafts)
        {
            var shortage = snapshot.Shortages.FirstOrDefault(s => s.Line.Item.Equals(item))
                ?? throw new InvalidOperationException("Target was removed. Refresh first.");
            var recipe = CraftService.StockRecipeFor(actor, player, snapshot.Network, item, recipeIndex, 1);
            var first = new StockCraftPlan(shortage, recipe, CraftService.MaxCraftsPerRequest, explicitCrafts);
            recipe = CraftService.StockRecipeFor(actor, player, snapshot.Network, item, recipeIndex, first.Crafts);
            return new StockCraftPlan(shortage, recipe, CraftService.MaxCraftsPerRequest, explicitCrafts);
        }
        public static StockNativeReview Review(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i terminal,
            Guid world, Guid controller, long revision, LoadoutItem item, int recipeIndex, int explicitCrafts = 0)
        {
            var snapshot = Read(actor, player, terminal, world); Match(snapshot, controller, revision);
            return new StockNativeReview(terminal, player, snapshot, Plan(actor, player, snapshot, item, recipeIndex, explicitCrafts));
        }
        public static string Confirm(PlatformUserIdentifierAbs actor, EntityPlayer player, StockNativeReview review)
        {
            if (review == null || player != review.Player || actor == null || actor.CombinedString != review.Plan.Shortage.Scope.Actor)
                throw new InvalidOperationException("Craft review is not yours or the player session changed.");
            var old = review.Plan; var scope = old.Shortage.Scope;
            var snapshot = Read(actor, player, review.Terminal, scope.World);
            if (!ReferenceEquals(review.TerminalStamp, snapshot.TerminalStamp)) throw new InvalidOperationException("Terminal reloaded or was replaced. Review again.");
            string message = null;
            review.Confirmation.Confirm(snapshot.Scope.World, actor.CombinedString, snapshot.Scope.Controller,
                () => Plan(actor, player, snapshot, old.Shortage.Line.Item, old.Recipe.Index, old.Crafts),
                plan => {
                    var recipes = CraftingManager.GetAllRecipes();
                    if (!CraftService.Request(actor, player, review.Terminal, plan.Recipe.Index, recipes[plan.Recipe.Index].GetName(),
                        plan.Crafts, out message, scope.Controller)) throw new InvalidOperationException(message);
                });
            return message;
        }
    }
}
