using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Stock
{
    public sealed class StockWorkHint
    {
        public Guid World { get; }
        public Guid Controller { get; }
        public string ItemName { get; }
        public StockWorkHint(Guid world, Guid controller, string itemName)
        {
            if (world == Guid.Empty || controller == Guid.Empty || string.IsNullOrEmpty(itemName) || itemName.Length > 256
                || itemName.Trim() != itemName || itemName.Any(c => char.IsControl(c) || char.IsSurrogate(c))) throw new ArgumentException("Invalid work hint.");
            World = world; Controller = controller; ItemName = itemName;
        }
    }
    public sealed class StockWork
    {
        public Guid World { get; }
        public string Actor { get; }
        public Guid Controller { get; }
        public LoadoutItem Output { get; }
        public long Outstanding { get; }
        public StockWork(Guid world, string actor, Guid controller, LoadoutItem output, long outstanding)
        {
            if (world == Guid.Empty || controller == Guid.Empty || string.IsNullOrEmpty(actor) || output == null || outstanding < 0)
                throw new ArgumentException("Invalid attributed work.");
            World = world; Actor = actor; Controller = controller; Output = output; Outstanding = outstanding;
        }
    }
    public sealed class StockShortage
    {
        public StockTargetSet Scope { get; }
        public LoadoutLine Line { get; }
        public long Stored { get; }
        public long OwnInProgress { get; }
        public bool RelevantWork { get; }
        public bool Resolved { get; }
        public int Missing { get; }
        internal StockShortage(StockTargetSet scope, LoadoutLine line, long stored, long progress, bool relevant, bool resolved)
        {
            Scope = scope; Line = line; Resolved = resolved; Stored = resolved ? stored : 0;
            OwnInProgress = resolved ? progress : 0; RelevantWork = resolved && relevant;
            Missing = Stored >= line.Target ? 0 : line.Target - (int)Stored;
        }
    }
    public static class StockPreview
    {
        private static long Add(long a, long b) => a > long.MaxValue - b ? long.MaxValue : a + b;
        // Only currently authorized STORED stock and viewer-visible work may be supplied. No backpack input.
        public static StockShortage[] Build(StockTargetSet scope, IEnumerable<LoadoutCount> accessibleStored,
            IEnumerable<StockWork> visibleWork, Func<LoadoutItem, bool> resolve, IEnumerable<StockWorkHint> visibleHints = null)
        {
            if (scope == null || resolve == null) throw new ArgumentNullException();
            var totals = new Dictionary<LoadoutItem, long>();
            foreach (var c in accessibleStored ?? Array.Empty<LoadoutCount>())
            { if (c == null) throw new ArgumentException("Missing stock count."); totals.TryGetValue(c.Item, out var n); totals[c.Item] = Add(n, c.Count); }
            var work = (visibleWork ?? Array.Empty<StockWork>()).ToArray();
            if (work.Any(w => w == null)) throw new ArgumentException("Missing work record.");
            var hints = (visibleHints ?? Array.Empty<StockWorkHint>()).ToArray();
            if (hints.Any(h => h == null)) throw new ArgumentException("Missing work hint.");
            return scope.Lines.Select(line => {
                var related = work.Where(w => w.World == scope.World && w.Controller == scope.Controller && w.Output.Equals(line.Item) && w.Outstanding > 0).ToArray();
                long progress = 0; foreach (var w in related.Where(w => w.Actor == scope.Actor)) progress = Add(progress, w.Outstanding);
                bool warning = related.Length > 0 || hints.Any(h => h.World == scope.World && h.Controller == scope.Controller && h.ItemName == line.Item.ItemName);
                return new StockShortage(scope, line, totals.TryGetValue(line.Item, out var n) ? n : 0, progress, warning, resolve(line.Item));
            }).ToArray();
        }
    }
    public sealed class StockRecipe
    {
        public int Index { get; }
        public LoadoutItem Output { get; }
        public int PerCraft { get; }
        public int MaxNow { get; }
        public string Details { get; }
        public string NativeSignature { get; }
        public StockRecipe(int index, LoadoutItem output, int perCraft, int maxNow, string details, string nativeSignature)
        {
            if (index < 0 || output == null || perCraft < 1 || maxNow < 0 || details == null || details.Length > 4096
                || string.IsNullOrEmpty(nativeSignature) || nativeSignature.Length > 4096) throw new ArgumentException("Invalid stock recipe review.");
            Index = index; Output = output; PerCraft = perCraft; MaxNow = maxNow; Details = details; NativeSignature = nativeSignature;
        }
    }
    public sealed class StockCraftPlan
    {
        public StockShortage Shortage { get; }
        public StockRecipe Recipe { get; }
        public int NeededCrafts { get; }
        public int Crafts { get; }
        public int RequestLimit { get; }
        public long RoundedGoalOutput { get; }
        public long RequestedOutput { get; }
        public bool Limited => Crafts < NeededCrafts;
        public bool CanSubmit => Recipe.MaxNow >= Crafts;
        public StockCraftPlan(StockShortage shortage, StockRecipe recipe, int requestLimit, int explicitCrafts = 0)
        {
            if (shortage == null || recipe == null || !shortage.Resolved || shortage.Missing < 1 || !recipe.Output.Equals(shortage.Line.Item)
                || requestLimit < 1 || explicitCrafts < 0) throw new ArgumentException("Invalid manual shortage craft.");
            Shortage = shortage; Recipe = recipe; RequestLimit = requestLimit;
            NeededCrafts = (int)(((long)shortage.Missing + recipe.PerCraft - 1) / recipe.PerCraft);
            int bounded = Math.Min(NeededCrafts, requestLimit);
            if (explicitCrafts > bounded) throw new ArgumentException("Manual batch exceeds shortage/request limit.");
            Crafts = explicitCrafts == 0 ? bounded : explicitCrafts;
            RoundedGoalOutput = (long)NeededCrafts * recipe.PerCraft; RequestedOutput = (long)Crafts * recipe.PerCraft;
        }
        public static StockRecipe[] Candidates(StockShortage shortage, IEnumerable<StockRecipe> recipes)
        {
            if (shortage == null) throw new ArgumentNullException(nameof(shortage));
            return !shortage.Resolved || shortage.Missing == 0 ? Array.Empty<StockRecipe>()
                : (recipes ?? Array.Empty<StockRecipe>()).Where(r => r != null && r.Output.Equals(shortage.Line.Item)).ToArray();
        }
    }
    public sealed class StockCraftConfirmation
    {
        public StockCraftPlan Reviewed { get; }
        public bool Consumed { get; private set; }
        public StockCraftConfirmation(StockCraftPlan reviewed)
        { Reviewed = reviewed ?? throw new ArgumentNullException(nameof(reviewed)); }
        // Native refresh/request are trusted adapters. This token is never crafting or storage authority.
        public void Confirm(Guid world, string actor, Guid controller, Func<StockCraftPlan> refresh, Action<StockCraftPlan> request)
        {
            var old = Reviewed; var scope = old.Shortage.Scope;
            if (Consumed || world != scope.World || actor != scope.Actor || controller != scope.Controller)
                throw new InvalidOperationException("Craft review expired; review again.");
            if (refresh == null || request == null) throw new ArgumentNullException();
            var now = refresh();
            if (now == null || now.Shortage.Scope.World != world || now.Shortage.Scope.Actor != actor || now.Shortage.Scope.Controller != controller
                || now.Shortage.Scope.Revision != scope.Revision || now.Shortage.Line.Target != old.Shortage.Line.Target
                || !now.Shortage.Line.Item.Equals(old.Shortage.Line.Item) || now.Shortage.Missing != old.Shortage.Missing
                || now.Shortage.OwnInProgress != old.Shortage.OwnInProgress || now.Shortage.RelevantWork != old.Shortage.RelevantWork
                || now.Recipe.Index != old.Recipe.Index || !now.Recipe.Output.Equals(old.Recipe.Output) || now.Recipe.PerCraft != old.Recipe.PerCraft
                || now.Recipe.NativeSignature != old.Recipe.NativeSignature || now.Crafts != old.Crafts || now.RequestLimit != old.RequestLimit)
                throw new InvalidOperationException("Shortage, recipe or native conditions changed; review again.");
            if (!now.CanSubmit) throw new InvalidOperationException("Current recipe/station/ingredients cannot accept this batch.");
            Consumed = true; request(now); // Exactly one ordinary native manual request; never recursively replenish.
        }
    }
}
