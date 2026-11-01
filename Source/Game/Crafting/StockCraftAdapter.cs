using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using RefinedStorageControl.Crafting;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Crafting
{
    internal static partial class CraftService
    {
        private sealed class StockStationStamp { internal readonly Guid Id = Guid.NewGuid(); }
        private static readonly ConditionalWeakTable<TileEntityWorkstation, StockStationStamp> StockStations =
            new ConditionalWeakTable<TileEntityWorkstation, StockStationStamp>();

        // Native-only entry points. The caller must establish authenticated actor, terminal reach,
        // current network/controller identity and private target scope; a recipe is never authority.
        internal static List<StockRecipe> StockRecipes(PlatformUserIdentifierAbs user, EntityPlayer player,
            TransferService.Network net, LoadoutItem target)
        {
            var result = new List<StockRecipe>(); var all = CraftingManager.GetAllRecipes();
            if (!LoadoutService.Resolve(target, out var desired)) return result;
            for (int i = 0; i < all.Count; i++)
            {
                var r = all[i];
                if (r != null && !r.IsScrap && r.itemValueType == desired.type
                    && LoadoutService.TryItem(new ItemValue(r.itemValueType), out var output) && output.Equals(target))
                    result.Add(StockRecipeFor(user, player, net, target, i, 1));
            }
            return result;
        }

        internal static StockRecipe StockRecipeFor(PlatformUserIdentifierAbs user, EntityPlayer player,
            TransferService.Network net, LoadoutItem target, int index, int crafts)
        {
            var all = CraftingManager.GetAllRecipes();
            if (Jobs == null || user == null || player == null || crafts < 1 || crafts > MaxCraftsPerRequest
                || index < 0 || index >= all.Count || all[index] == null || all[index].IsScrap)
                throw new InvalidOperationException("Crafting review is unavailable.");
            var recipe = all[index];
            if (!LoadoutService.TryItem(new ItemValue(recipe.itemValueType), out var output) || !output.Equals(target))
                throw new InvalidOperationException("The selected recipe no longer makes this exact supply.");
            var eff = Resolve(recipe, player, timing: true);
            bool unlocked = recipe.IsUnlocked(player);
            var candidates = Evaluate(GameManager.Instance.World, net, user, eff, crafts);
            var one = crafts == 1 ? candidates : Evaluate(GameManager.Instance.World, net, user, eff, 1);
            var supplies = NetworkSupplies(net, user); int max = 0;
            foreach (var c in one.Where(c => c.Problem == null))
            {
                int possible = c.Station.DrawsFromStation
                    ? IngredientPlanner.MaxCrafts(eff.Needs, c.Station.InputSupplies(),
                        k => Pending.ReservedMaterial(c.Station.SortKey, ItemKeys.ToItemValue(k).type), MaxCraftsPerRequest)
                    : IngredientPlanner.MaxCrafts(eff.Needs, supplies, k => Pending.ReservedInput(net.Controller.Value, k), MaxCraftsPerRequest);
                max = Math.Max(max, possible);
            }
            if (!unlocked) max = 0;
            int pick = unlocked ? StationChooser.Choose(candidates.Select(c => c.Info).ToList()) : -1;
            var chosen = pick < 0 ? null : candidates[pick];
            if (chosen == null) max = Math.Min(max, crafts - 1); // Report smaller available batches without claiming this one is ready.
            string status = !unlocked ? "You have not learned this recipe."
                : chosen != null ? "Station: " + chosen.Station.Label + " at " + chosen.Station.Position
                : candidates.FirstOrDefault()?.Problem ?? "No connected compatible station.";
            string info = recipe.GetName() + "; " + eff.PerCraft + " output/craft; " + crafts + " crafts; "
                + IngredientText(eff) + " per craft; " + eff.Time.ToString("0.##", CultureInfo.InvariantCulture) + "s per craft. " + status;
            if (info.Length > 4096) throw new InvalidOperationException("Recipe details exceed the review limit.");
            return new StockRecipe(index, output, eff.PerCraft, max, info,
                StockSignature(recipe, index, eff, crafts, max, unlocked, chosen));
        }

        private static string StockSignature(Recipe recipe, int index, Effective eff, int crafts, int max, bool unlocked, Candidate chosen)
        {
            using (var m = new MemoryStream())
            {
                var w = new BinaryWriter(m); w.Write(index); w.Write(recipe.GetName()); w.Write(eff.Tier);
                w.Write(eff.Time); w.Write(eff.PerCraft); w.Write(crafts); w.Write(max); w.Write(unlocked); w.Write(recipe.craftingToolType);
                w.Write(eff.Stacks.Count);
                foreach (var s in eff.Stacks) { WriteStockKey(w, ItemKeys.FromItemValue(s.itemValue)); w.Write(s.count); }
                w.Write(chosen != null);
                if (chosen != null)
                {
                    var s = chosen.Station;
                    w.Write(StockStations.GetValue(s.Te, _ => new StockStationStamp()).Id.ToByteArray());
                    w.Write(s.SortKey); w.Write(s.BlockName); w.Write(chosen.Iface.x); w.Write(chosen.Iface.y); w.Write(chosen.Iface.z);
                    w.Write(s.UsesFuel); w.Write(s.HasFuel); w.Write(s.DrawsFromStation);
                    w.Write(s.Te.Queue.Length);
                    foreach (var q in s.Te.Queue)
                    {
                        bool active = q?.Recipe != null && q.Multiplier > 0; w.Write(active);
                        if (active) { w.Write(q.Recipe.itemValueType); w.Write(q.Recipe.count); w.Write(q.Multiplier); w.Write(q.Quality); w.Write(q.StartingEntityId); }
                    }
                    // Continuous fuel/time countdowns are deliberately excluded; readiness, structure,
                    // chosen station, effective cost/time and the exact planned inputs are rechecked.
                    w.Write(s.Te.Tools.Length);
                    foreach (var t in s.Te.Tools)
                    { bool present = !GridEndpoint.IsEmpty(t); w.Write(present); if (present) { WriteStockKey(w, ItemKeys.FromItemValue(t.itemValue)); w.Write(t.count); } }
                    w.Write(chosen.Plan?.Count ?? 0);
                    if (chosen.Plan != null) foreach (var p in chosen.Plan.OrderBy(p => Convert.ToBase64String(p.Key.ToArray()), StringComparer.Ordinal))
                    { WriteStockKey(w, p.Key); w.Write(p.Value); }
                    w.Write(chosen.Materials?.Count ?? 0);
                    if (chosen.Materials != null) foreach (var p in chosen.Materials.OrderBy(p => p.Key)) { w.Write(p.Key); w.Write(p.Value); }
                }
                w.Flush(); using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(m.ToArray()));
            }
        }
        private static void WriteStockKey(BinaryWriter w, ItemKey key) { var b = key.ToArray(); w.Write(b.Length); w.Write(b); }

        internal static void StockWorkFor(PlatformUserIdentifierAbs user, TransferService.Network net, Guid controller,
            out List<StockWork> work, out List<StockWorkHint> hints)
        {
            work = new List<StockWork>(); hints = new List<StockWorkHint>();
            if (Jobs == null) throw new InvalidOperationException("Craft progress is unavailable.");
            var world = DiskFile.Store.WorldId;
            var stations = Station.Around(GameManager.Instance.World, net.Interfaces).ToDictionary(s => s.station.SortKey, s => s.station);
            foreach (var pending in Pending.For(user.CombinedString).Where(p => p.Controller == net.Controller.Value))
            {
                var d = (Details)pending.Payload;
                if (d.World == world && (d.ControllerId == Guid.Empty || d.ControllerId == controller)
                    && TryRecipe(d.RecipeIndex, d.ItemName, out var recipe))
                    hints.Add(new StockWorkHint(world, controller, recipe.GetOutputItemClass().GetItemName()));
            }
            // Preserve the existing own-only crafting view. Other players' private jobs are not exposed.
            foreach (var job in Jobs.Jobs.Where(j => j.Requester == user.CombinedString && j.Controller == net.Controller.Value))
            {
                var b = job.Attribution; stations.TryGetValue(job.Station, out var station);
                if (b != null && (b.World != world || b.Controller != controller)) continue;
                if (b == null && station == null) continue; // Legacy position/name cannot establish attribution.
                if (b == null || station == null || station.InUse || !LoadoutService.Resolve(b.Output, out _))
                { hints.Add(new StockWorkHint(world, controller, job.OutputItem)); continue; }
                try
                {
                    int tag = CraftTags.ToTag(job.Id); var queued = new List<LoadoutCount>(); var done = new List<LoadoutCount>();
                    foreach (var q in station.Te.Queue)
                        if (q?.Recipe != null && q.Multiplier > 0 && q.StartingEntityId == tag)
                        {
                            if (q.Recipe.count != b.PerCraft || !LoadoutService.TryItem(new ItemValue(q.Recipe.itemValueType), out var item))
                                throw new InvalidOperationException("Tagged recipe output changed.");
                            queued.Add(new LoadoutCount(item, (long)q.Multiplier * b.PerCraft));
                        }
                    foreach (var c in station.Te.CraftCompleteList ?? new List<CraftCompleteData>())
                        if (c.CrafterEntityID == tag)
                        {
                            if (GridEndpoint.IsEmpty(c.CraftedItemStack) || !LoadoutService.TryItem(c.CraftedItemStack.itemValue, out var item))
                                throw new InvalidOperationException("Tagged completion output changed.");
                            done.Add(new LoadoutCount(item, c.CraftedItemStack.count));
                        }
                    long present = 0;
                    foreach (var s in station.Te.output)
                        if (!GridEndpoint.IsEmpty(s) && LoadoutService.TryItem(s.itemValue, out var item) && item.Equals(b.Output)) present += s.count;
                    long count = StockProgress.Outstanding(b, queued, done, job.Owed, present);
                    work.Add(new StockWork(world, user.CombinedString, controller, b.Output, count));
                }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is OverflowException)
                { hints.Add(new StockWorkHint(world, controller, job.OutputItem)); }
            }
        }
    }
}
