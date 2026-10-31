using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using static Harness;

internal static class StockPlanningTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var controller = Guid.NewGuid(); var store = new StockTargetStore(world);
        var item = LoadoutTests.Item("resourceConcreteMix", 1); var variant = LoadoutTests.Item("resourceConcreteMix", 2);
        var empty = store.Get("alice", controller);
        Check(empty.Revision == 0 && empty.Lines.Count == 0 && !store.Dirty, "Reading personal stock plans creates no persisted scope or inventory.");
        var scope = store.Set("alice", controller, 0, item, 101); store.Dirty = false;
        Check(scope.Revision == 1 && scope.Lines[0].Target == 101 && store.Get("bob", controller).Lines.Count == 0,
            "Two players have independent plans for the same controller.");
        Check(store.Get("alice", Guid.NewGuid()).Lines.Count == 0, "A new controller identity never inherits another controller's targets by coordinates.");
        Reject<InvalidOperationException>(() => store.Set("alice", controller, 0, item, 50), "Stale target revisions cannot overwrite a plan.");
        Check(!store.Dirty, "Failed mutation leaves metadata clean.");
        var same = store.Set("alice", controller, 1, item, 101);
        Check(same.Revision == 1 && !store.Dirty, "No-op targets do not create revisions.");
        var next = store.Set("alice", controller, 1, variant, 7);
        Check(scope.Lines.Count == 1 && next.Lines.Count == 2 && next.Revision == 2, "Exact variants remain separate and old target snapshots immutable.");
        Reject<NotSupportedException>(() => ((System.Collections.Generic.IList<LoadoutLine>)next.Lines).Clear(), "Public target lines are immutable.");
        next = store.Set("alice", controller, 2, variant, 0); next = store.Set("alice", controller, 3, item, 0);
        Check(next.Revision == 4 && next.Lines.Count == 0, "Removing the last target retains the controller revision tombstone.");
        Reject<InvalidOperationException>(() => store.Set("alice", controller, 0, item, 101), "Revision-zero create cannot replay after all targets were removed.");
        scope = store.Set("alice", controller, 4, item, 101);
        var stock = new[] { new LoadoutCount(item, 20), new LoadoutCount(item, 5), new LoadoutCount(variant, 999) };
        var work = new[] { new StockWork(world, "alice", controller, item, 500), new StockWork(world, "bob", controller, item, 100),
            new StockWork(Guid.NewGuid(), "alice", controller, item, 999), new StockWork(world, "alice", Guid.NewGuid(), item, 999),
            new StockWork(world, "alice", controller, variant, 999) };
        var line = StockPreview.Build(scope, stock, work, _ => true).Single();
        Check(line.Stored == 25 && line.Missing == 76 && line.OwnInProgress == 500 && line.RelevantWork,
            "Only accessible stored exact state satisfies targets; work is separate and never deducted from shortage.");
        var other = StockPreview.Build(scope, stock, new[] { work[1] }, _ => true).Single();
        Check(other.OwnInProgress == 0 && other.RelevantWork && other.Missing == 76, "Visible other-player work is a warning, never an owned reservation or stock grant.");
        var unresolved = StockPreview.Build(scope, stock, work, _ => false).Single();
        Check(!unresolved.Resolved && unresolved.Stored == 0 && unresolved.OwnInProgress == 0 && unresolved.Missing == 101,
            "Unresolved references never become substitute items or accessible quantities.");
        var huge = StockPreview.Build(scope, new[] { new LoadoutCount(item, long.MaxValue), new LoadoutCount(item, 1) },
            new[] { new StockWork(world, "alice", controller, item, long.MaxValue), new StockWork(world, "alice", controller, item, 1) }, _ => true).Single();
        Check(huge.Stored == long.MaxValue && huge.OwnInProgress == long.MaxValue && huge.Missing == 0, "Visible stock and progress totals saturate without overflow.");
        var a = new StockRecipe(4, item, 10, 100, "Workbench; immediate ingredients available", "effective-A");
        var b = new StockRecipe(7, item, 25, 100, "Mixer; immediate ingredients available", "effective-B");
        var wrong = new StockRecipe(9, variant, 10, 100, "Other state", "effective-C");
        Check(StockCraftPlan.Candidates(line, new[] { a, b, wrong }).Select(r => r.Index).SequenceEqual(new[] { 4, 7 }),
            "Multiple exact-output recipes remain explicit choices; variants are not silently substituted.");
        Check(StockCraftPlan.Candidates(huge, new[] { a }).Length == 0 && StockCraftPlan.Candidates(unresolved, new[] { a }).Length == 0,
            "Satisfied or unresolved targets do not offer shortage crafting.");
        var plan = new StockCraftPlan(line, b, 100);
        Check(plan.NeededCrafts == 4 && plan.Crafts == 4 && plan.RoundedGoalOutput == 100 && plan.CanSubmit, "Selected recipe batch rounds up shortage without choosing a recipe automatically.");
        var limited = new StockCraftPlan(line, a, 3);
        Check(limited.NeededCrafts == 8 && limited.Crafts == 3 && limited.RequestedOutput == 30 && limited.RoundedGoalOutput == 80 && limited.Limited,
            "Normal request limits cap one manual batch while retaining full rounded goal for display.");
        var blocked = new StockCraftPlan(line, new StockRecipe(4, item, 10, 2, "Missing ingredients or station", "effective-A"), 100);
        Check(!blocked.CanSubmit && blocked.Crafts == 8, "Missing immediate ingredients/station are not bypassed or recursively crafted.");
        Check(new StockCraftPlan(line, blocked.Recipe, 100, 2).CanSubmit, "A deliberately selected smaller manual batch can be offered explicitly.");
        Reject<ArgumentException>(() => new StockCraftPlan(line, a, 3, 4), "Explicit batch cannot exceed normal request cap.");
        Reject<ArgumentException>(() => new StockCraftPlan(line, wrong, 100), "Recipe cannot produce a different exact target state.");
        Confirm(store, scope, line, a, stock, world, controller, item);
        var boundStore = new StockTargetStore(world); var id = Guid.NewGuid(); var rows = boundStore.Get("alice", id);
        for (int i = 0; i < StockTargetStore.MaxLines; i++) rows = boundStore.Set("alice", id, rows.Revision, LoadoutTests.Item("item" + i, (byte)i), 1);
        boundStore.Dirty = false;
        Reject<InvalidOperationException>(() => boundStore.Set("alice", id, rows.Revision, LoadoutTests.Item("tooMany", 255), 1), "Target line quota is enforced before publication.");
        Check(!boundStore.Dirty && boundStore.Get("alice", id).Lines.Count == StockTargetStore.MaxLines, "Quota failure never leaves a partial target line.");
        var maxSet = new StockTargetStore(world).Set("alice", controller, 0, item, int.MaxValue);
        var maxLine = StockPreview.Build(maxSet, null, null, _ => true).Single();
        var maxPlan = new StockCraftPlan(maxLine, new StockRecipe(1, item, 1500000000, int.MaxValue, "Ready", "max"), int.MaxValue);
        Check(maxPlan.Crafts == 2 && maxPlan.RoundedGoalOutput == 3000000000L, "Batch rounding uses long arithmetic beyond int output quantities.");
        var contexts = new StockTargetStore(world);
        for (int i = 0; i < StockTargetStore.MaxPerPlayer; i++) contexts.Set("alice", Guid.NewGuid(), 0, item, 1);
        Reject<InvalidOperationException>(() => contexts.Set("alice", Guid.NewGuid(), 0, item, 1), "Personal controller scopes are bounded.");
        Reject<ArgumentException>(() => new StockTargetStore(Guid.Empty), "World identity is mandatory.");
        Reject<ArgumentException>(() => store.Get("alice", Guid.Empty), "Controller identity is mandatory.");
    }
    private static void Confirm(StockTargetStore store, StockTargetSet scope, StockShortage line, StockRecipe recipe,
        LoadoutCount[] stock, Guid world, Guid controller, LoadoutItem item)
    {
        int sent = 0; var preview = new StockCraftConfirmation(new StockCraftPlan(line, recipe, 100));
        var changed = StockPreview.Build(scope, new[] { new LoadoutCount(item, 26) }, null, _ => true).Single();
        Reject<InvalidOperationException>(() => preview.Confirm(world, "alice", controller, () => new StockCraftPlan(changed, recipe, 100), _ => sent++),
            "Changed live shortage forces a new review before requesting crafting.");
        Reject<InvalidOperationException>(() => preview.Confirm(world, "bob", controller, () => preview.Reviewed, _ => sent++), "Another actor cannot confirm the review.");
        Reject<InvalidOperationException>(() => preview.Confirm(Guid.NewGuid(), "alice", controller, () => preview.Reviewed, _ => sent++), "Another world cannot confirm the review.");
        Reject<InvalidOperationException>(() => preview.Confirm(world, "alice", Guid.NewGuid(), () => preview.Reviewed, _ => sent++), "Another controller cannot confirm the review.");
        var nativeChanged = new StockRecipe(recipe.Index, item, recipe.PerCraft, 100, "New cost/tool/fuel", "changed-effective-inputs");
        Reject<InvalidOperationException>(() => preview.Confirm(world, "alice", controller, () => new StockCraftPlan(line, nativeChanged, 100), _ => sent++),
            "Changed native review signature forces new cost/station review.");
        Check(sent == 0 && !preview.Consumed, "Refresh and scope failures never queue or reserve work.");
        var changedWork = StockPreview.Build(scope, stock, null, _ => true).Single();
        Reject<InvalidOperationException>(() => preview.Confirm(world, "alice", controller, () => new StockCraftPlan(changedWork, recipe, 100), _ => sent++),
            "Changed progress/warning state requires review rather than hiding relevant work at confirmation.");
        preview.Confirm(world, "alice", controller, () => preview.Reviewed, _ => sent++);
        Check(sent == 1 && preview.Consumed, "Explicit confirmation submits one ordinary manual batch only.");
        Reject<InvalidOperationException>(() => preview.Confirm(world, "alice", controller, () => preview.Reviewed, _ => sent++), "Repeated confirmation cannot repeat a batch.");
        var blocked = new StockCraftConfirmation(new StockCraftPlan(line, new StockRecipe(recipe.Index, item, recipe.PerCraft, 0, "No station", recipe.NativeSignature), 100));
        Reject<InvalidOperationException>(() => blocked.Confirm(world, "alice", controller, () => blocked.Reviewed, _ => sent++), "Readiness is rechecked and cannot be bypassed by a plan token.");
        preview = new StockCraftConfirmation(new StockCraftPlan(line, recipe, 100));
        Reject<IOException>(() => preview.Confirm(world, "alice", controller, () => preview.Reviewed, _ => { sent++; throw new IOException("request outcome uncertain"); }),
            "Failed native request outcome is surfaced without automatic compensation.");
        Check(preview.Consumed && sent == 2, "Publisher failure cannot be blindly replayed.");
        var edited = store.Set("alice", controller, scope.Revision, LoadoutTests.Item("unrelated", 3), 1);
        var revised = StockPreview.Build(edited, stock, new[] { new StockWork(world, "alice", controller, item, 500) }, _ => true)
            .Single(s => s.Line.Item.Equals(item));
        preview = new StockCraftConfirmation(new StockCraftPlan(line, recipe, 100));
        Reject<InvalidOperationException>(() => preview.Confirm(world, "alice", controller, () => new StockCraftPlan(revised, recipe, 100), _ => sent++),
            "Concurrent edits to the controller target set invalidate an older review revision.");
        store.Dirty = false;
        Check(StockPreview.Build(scope, stock, null, _ => true).Single().Missing == 76 && !store.Dirty, "Crossing/observing a shortage never changes targets or triggers a request automatically.");
    }
}
