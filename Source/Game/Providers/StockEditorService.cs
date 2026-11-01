using System;
using System.Linq;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class StockEditorContext
    {
        internal readonly StockEditorSession Session = new StockEditorSession();
        internal StockNativeReview NativeReview;
        internal EntityPlayer Player;
        internal object Terminal;
        internal Guid Window;
        internal string Message = "";
    }
    internal static class StockEditorService
    {
        internal static StockEditorView Handle(EntityPlayer player, PlatformUserIdentifierAbs actor, Vector3i pos,
            Guid world, Guid window, StockEditRequest request, StockEditorContext ctx)
        {
            try
            {
                var q = StockEditRequest.Read(request.Encode());
                if (window == Guid.Empty || actor == null || world == Guid.Empty || world != DiskFile.Store?.WorldId)
                    throw new InvalidOperationException("World/player changed. Reopen Keep stock.");
                if (q.Action == StockEditAction.Close) { ctx.Session.Close(window); if (ctx.Session.Review == Guid.Empty) ctx.NativeReview = null; return new StockEditorView(); }
                if (ctx.Window != window) { ctx.Window = window; ctx.Message = ""; }
                var snapshot = StockService.Read(actor, player, pos, world);
                if (ctx.Player != player || !ReferenceEquals(ctx.Terminal, snapshot.TerminalStamp)) ctx.Session.Clear();
                ctx.Player = player; ctx.Terminal = snapshot.TerminalStamp;
                Bind(ctx, snapshot, actor, window);
                if (q.Action != StockEditAction.Query && q.Action != StockEditAction.Discard
                    && (q.Controller != snapshot.Scope.Controller || q.Revision != snapshot.Scope.Revision))
                    throw new InvalidOperationException("Controller or targets changed. Refresh and select again.");
                switch (q.Action)
                {
                    case StockEditAction.SelectItem:
                        ctx.Session.Select(q.Ticket); ctx.Message = "Set a personal target, then choose a recipe for a shortage."; q.RecipeStart = q.DetailPage = 0; break;
                    case StockEditAction.SetTarget:
                        ctx.Session.AssertSelection(q.Ticket); ctx.Session.Discard(); ctx.NativeReview = null;
                        StockService.SetTarget(actor, player, pos, world, q.Controller, q.Revision, ctx.Session.Selected, q.Target);
                        ctx.Message = "Target updated. Plans persist on world save; no items reserved."; q.DetailPage = 0; break;
                    case StockEditAction.SelectRecipe:
                        ctx.Session.SelectRecipe(q.Ticket); ctx.Message = "Recipe selected. Review the rounded batch before confirming."; q.DetailPage = 0; break;
                    case StockEditAction.Review:
                        ctx.Session.AssertSelection(q.Ticket);
                        var review = StockService.Review(actor, player, pos, world, q.Controller, q.Revision, ctx.Session.Selected, ctx.Session.Recipe, q.Crafts);
                        ctx.Session.Stage(q.Ticket); ctx.NativeReview = review; q.DetailPage = 0;
                        ctx.Message = review.Plan.CanSubmit ? "Batch reviewed. Read the details, then Confirm once. Confirmation rechecks current conditions." : "Batch blocked. Inspect details or explicitly choose a smaller batch."; break;
                    case StockEditAction.Confirm:
                        var saved = ctx.NativeReview; ctx.Session.Consume(q.Ticket); ctx.NativeReview = null;
                        ctx.Message = StockService.Confirm(actor, player, saved); q.DetailPage = 0; break;
                    case StockEditAction.Discard: ctx.Session.Discard(); ctx.NativeReview = null; ctx.Message = "Review discarded. No additional craft request."; break;
                }
                snapshot = StockService.Read(actor, player, pos, world); Bind(ctx, snapshot, actor, window);
                var view = Build(actor, player, pos, snapshot, q, ctx);
                view.Encode(); // Host and remote paths enforce identical bounded/strict display invariants.
                return view;
            }
            catch (Exception e)
            {
                ctx.Session.Discard(); ctx.NativeReview = null; ctx.Message = e.Message;
                return new StockEditorView { Message = Limit(e.Message, 512) };
            }
        }
        private static void Bind(StockEditorContext ctx, StockNativeSnapshot snapshot, PlatformUserIdentifierAbs actor, Guid window)
        {
            ctx.Session.Bind(snapshot.Scope.World, actor.CombinedString, window, snapshot.Scope.Controller, snapshot.Scope.Revision, Time.realtimeSinceStartupAsDouble);
            if (ctx.Session.Review == Guid.Empty) ctx.NativeReview = null;
        }
        private static int Start(int wanted, int total) => Math.Min(wanted / StockEditorView.PageSize, Math.Max(0, (total - 1) / StockEditorView.PageSize)) * StockEditorView.PageSize;
        internal static string Limit(string s, int max)
        { s = s ?? ""; int n = Math.Min(s.Length, max); if (n > 0 && char.IsHighSurrogate(s[n - 1])) n--; return s.Substring(0, n); }
        private static string Label(LoadoutItem item) => Limit(LoadoutService.Resolve(item, out var value) ? value.ItemClass.GetLocalizedItemName() : item.ItemName, 256);
        private static StockEditorView Build(PlatformUserIdentifierAbs actor, EntityPlayer player, Vector3i pos, StockNativeSnapshot snapshot, StockEditRequest q, StockEditorContext ctx)
        {
            var s = ctx.Session; s.BeginPage();
            var labels = snapshot.Stored.Select(c => c.Item).Concat(snapshot.Scope.Lines.Select(l => l.Item)).Distinct()
                .GroupBy(i => i.ItemName).SelectMany(g => g.OrderBy(i => Convert.ToBase64String(i.Key.ToArray()), StringComparer.Ordinal)
                    .Select((item, index) => new { Item = item, Text = Limit(Label(item) + (g.Count() > 1 ? " (variant " + (index + 1) + "/" + g.Count() + ")" : ""), 256) }))
                .ToDictionary(i => i.Item, i => i.Text);
            string ScopedLabel(LoadoutItem item) => labels.TryGetValue(item, out var label) ? label : Label(item);
            var stock = snapshot.Stored.Where(c => c.Count > 0 && (q.Search.Length == 0 || Label(c.Item).IndexOf(q.Search, StringComparison.OrdinalIgnoreCase) >= 0
                || c.Item.ItemName.IndexOf(q.Search, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderBy(c => Label(c.Item), StringComparer.OrdinalIgnoreCase).ThenBy(c => Convert.ToBase64String(c.Item.Key.ToArray()), StringComparer.Ordinal).ToArray();
            var targets = snapshot.Shortages.ToArray();
            if (stock.Length > 1000000) throw new InvalidOperationException("Stock list exceeds the display limit.");
            var selected = targets.FirstOrDefault(t => t.Line.Item.Equals(s.Selected));
            var recipes = s.Selected == null || selected == null || selected.Missing == 0 || !selected.Resolved ? Array.Empty<StockRecipe>()
                : StockService.Recipes(actor, player, pos, snapshot.Scope.World, snapshot.Scope.Controller, snapshot.Scope.Revision, s.Selected).ToArray();
            if (recipes.Length > 100000) throw new InvalidOperationException("Recipe list exceeds the display limit.");
            if (!recipes.Any(r => r.Index == s.Recipe)) { s.DiscardRecipe(); ctx.NativeReview = null; }
            var chosen = recipes.FirstOrDefault(r => r.Index == s.Recipe);
            var plan = ctx.NativeReview?.Plan;
            if (plan != null && (selected == null || selected.Missing != plan.Shortage.Missing || selected.Resolved != plan.Shortage.Resolved
                || selected.OwnInProgress != plan.Shortage.OwnInProgress || selected.RelevantWork != plan.Shortage.RelevantWork))
            { s.Discard(); ctx.NativeReview = null; plan = null; ctx.Message = "Stock or relevant work changed. Review the batch again."; }
            string details = plan?.Recipe.Details ?? chosen?.Details ?? "Select an item, save a target, then select an exact-output recipe. No job is created until Review and Confirm.";
            var pages = StockDetailPages.Split(details); int page = Math.Min(q.DetailPage, pages.Length - 1);
            string summary = selected == null ? "No saved target selected." : "Target " + selected.Line.Target + " | Stored " + selected.Stored + " | Short " + selected.Missing
                + " | Own outstanding " + selected.OwnInProgress + (selected.RelevantWork ? " | Existing/unknown work: inspect station" : "");
            if (plan != null) summary += "\nReviewed: " + plan.Crafts + " crafts / " + plan.RequestedOutput + " output. Rounded full goal: " + plan.RoundedGoalOutput
                + (plan.Limited ? " (one request is capped or explicitly smaller)" : "") + (plan.CanSubmit ? "" : " | BLOCKED");
            int ts = Start(q.TargetStart, targets.Length), ss = Start(q.StockStart, stock.Length), rs = Start(q.RecipeStart, recipes.Length);
            return new StockEditorView { Available = true, Controller = snapshot.Scope.Controller, Revision = snapshot.Scope.Revision,
                Selection = s.Selection, Review = s.Review, CanConfirm = plan != null && plan.CanSubmit && s.Review != Guid.Empty,
                SelectedLabel = s.Selected == null ? "Choose a target or visible stored supply" : ScopedLabel(s.Selected), SelectedTarget = selected?.Line.Target ?? 0,
                Recipe = s.Recipe, Message = Limit(ctx.Message + (StockTargetFile.Error == null ? "" : " " + StockTargetFile.Error), 512), Summary = Limit(summary, 512),
                Detail = pages[page], DetailPage = page, DetailPages = pages.Length, TargetStart = ts, StockStart = ss, RecipeStart = rs,
                TotalTargets = targets.Length, TotalStock = stock.Length, TotalRecipes = recipes.Length,
                Targets = targets.Skip(ts).Take(StockEditorView.PageSize).Select(t => new StockEditorRow { Ticket = s.ItemTicket(t.Line.Item), Label = ScopedLabel(t.Line.Item),
                    Target = t.Line.Target, Stored = t.Stored, Missing = t.Missing, Work = t.OwnInProgress, Resolved = t.Resolved, Warning = t.RelevantWork }).ToArray(),
                Stock = stock.Skip(ss).Take(StockEditorView.PageSize).Select(c => new StockEditorRow { Ticket = s.ItemTicket(c.Item), Label = ScopedLabel(c.Item), Stored = c.Count, Resolved = true }).ToArray(),
                Recipes = recipes.Skip(rs).Take(StockEditorView.PageSize).Select(r => new StockRecipeRow { Ticket = s.RecipeTicket(r.Index), Index = r.Index, Batch = r.PerCraft, Max = r.MaxNow,
                    Label = Limit((r.Index == s.Recipe ? "* " : "") + "#" + r.Index + " | " + r.PerCraft + "/craft | max " + r.MaxNow + " | " + Limit(r.Details.Split(';')[0], 48), 256) }).ToArray() };
        }
    }
}
