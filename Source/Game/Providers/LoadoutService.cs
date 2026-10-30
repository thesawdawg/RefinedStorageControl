using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Loadouts;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal static class LoadoutService
    {
        public static bool TryItem(ItemValue value, out LoadoutItem item)
        {
            item = null; var c = value?.ItemClass;
            if (value == null || value.IsEmpty() || c == null || !LoadoutItemRules.Allows(c.CanStack(), c.MaxCount, c.HasQuality,
                DiskItems.TryGetTier(value, out _), c is ItemClassArmor || c is ItemClassModifier || c is ItemClassQuest)) return false;
            try { item = new LoadoutItem(c.GetItemName(), ItemKeys.FromItemValue(value)); return true; }
            catch (ArgumentException) { return false; }
        }
        public static bool Resolve(LoadoutItem reference, out ItemValue value)
        {
            value = null;
            try
            {
                if (!LoadoutItemRules.HasCanonicalType(reference, type => type > 0 && type < ItemClass.list.Length
                    ? ItemClass.list[type]?.GetItemName() : null)) return false;
                // Validate untrusted/unknown serialized state without native object instantiation first.
                using (var r = new BinaryReader(new MemoryStream(reference.Key.ToArray())))
                {
                    SkipItem(r);
                    if (r.BaseStream.Position != r.BaseStream.Length) return false;
                }
                var candidate = ItemKeys.ToItemValue(reference.Key);
                if (!TryItem(candidate, out var actual) || !actual.Equals(reference)) return false;
                value = candidate; return true;
            }
            catch (Exception) { return false; } // Unknown references stay intact, never become substitute items.
        }
        public static List<LoadoutCount> Backpack(EntityPlayer player)
        {
            var result = new List<LoadoutCount>(); var grid = player?.bag?.ItemGrid;
            if (grid == null) return result;
            for (int i = 0; i < grid.Length; i++)
                if (!GridEndpoint.IsEmpty(grid[i]) && TryItem(grid[i].itemValue, out var item))
                    result.Add(new LoadoutCount(item, Math.Max(0, grid[i].count)));
            return result;
        }
        private static void SkipItem(BinaryReader r) => CompositeStorageReader.SkipItem(r, type => {
            if (type <= 0 || type >= ItemClass.list.Length || ItemClass.list[type] == null) throw new InvalidDataException("Unknown item type.");
            return ItemClass.list[type] is ItemClassModifier;
        });
        internal static bool SnapshotContains(byte[] bytes, LoadoutItem reference)
        {
            try
            {
                foreach (var row in LoadoutBackpackReader.Read(bytes, SkipItem))
                {
                    var raw = new LoadoutItem(reference.ItemName, row.Key);
                    if (!LoadoutItemRules.HasCanonicalType(raw, type => type > 0 && type < ItemClass.list.Length ? ItemClass.list[type]?.GetItemName() : null)) continue;
                    if (TryItem(ItemKeys.ToItemValue(row.Key), out var actual) && actual.Equals(reference)) return true;
                }
            }
            catch (Exception) { } // Invalid/stale snapshots cannot authorize new profile references.
            return false;
        }
        internal static IEnumerable<LoadoutCount> SnapshotBackpack(byte[] bytes)
        {
            var counts = new List<LoadoutCount>();
            try
            {
                foreach (var row in LoadoutBackpackReader.Read(bytes, SkipItem))
                    if (TryItem(ItemKeys.ToItemValue(row.Key), out var item)) counts.Add(new LoadoutCount(item, row.Count));
                return counts;
            }
            catch (Exception) { throw new InvalidOperationException("Backpack snapshot unavailable or unsupported. Refresh, then capture again."); }
        }
        private static string Label(LoadoutItem item)
        {
            string label = Resolve(item, out var value) ? value.ItemClass.GetLocalizedItemName() : item.ItemName;
            return label.Length > 256 ? label.Substring(0, 256) : label;
        }
        public static LoadoutEditorView Handle(EntityPlayer player, PlatformUserIdentifierAbs actor, Vector3i pos, Guid world,
            LoadoutEditRequest q, LoadoutDraftSession capture, Guid window, Func<LoadoutItem, bool> remoteBackpack = null,
            Func<IEnumerable<LoadoutCount>> remoteCapture = null)
        {
            var view = new LoadoutEditorView();
            try
            {
                if (player == null || actor == null || world == Guid.Empty || DiskFile.Store?.WorldId != world
                    || Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * .5f) > 8f
                    || !RscBlocks.TryGetRole(GameManager.Instance.World.GetBlock(pos).Block, out var role, out _) || role != NodeKind.Terminal)
                    throw new InvalidOperationException("The terminal is unavailable or out of reach. Reopen it.");
                var store = LoadoutFile.Store ?? throw new InvalidOperationException(LoadoutFile.Error ?? "Loadout profiles are unavailable.");
                if (store.WorldId != world) throw new InvalidOperationException("Loadout world changed; reopen the terminal.");
                string user = actor.CombinedString;
                capture.Bind(world, user, window);
                var stock = new List<LoadoutCount>();
                string stockError = null;
                if (TransferService.TryList(actor, pos, out var entries, out stockError))
                    foreach (var e in entries)
                        if (TryItem(e.Sample, out var item)) stock.Add(new LoadoutCount(item, Math.Max(0, e.Count)));
                var profile = store.Get(user, q.Profile);
                try
                {
                    var result = LoadoutEdits.Apply(store, user, q, item => (stock.Any(c => c.Item.Equals(item))
                        || (remoteBackpack != null ? remoteBackpack(item) : Backpack(player).Any(c => c.Item.Equals(item)))) && Resolve(item, out _),
                        capture, () => remoteCapture != null ? remoteCapture() : Backpack(player));
                    q.Profile = result.Selected; view.Message = result.Message;
                }
                catch (Exception editError) when (editError is ArgumentException || editError is InvalidOperationException)
                { view.Message = editError.Message; }
                var profiles = store.List(user);
                view.Profiles = profiles.Select(p => new LoadoutSummary { Id = p.Id, Name = p.Name, Revision = p.Revision, Lines = p.Lines.Count }).ToList();
                profile = profiles.FirstOrDefault(p => p.Id == q.Profile) ?? profiles.FirstOrDefault();
                view.Selected = profile?.Id ?? Guid.Empty;
                var draft = capture.Draft;
                view.DraftId = draft?.Id ?? Guid.Empty; view.DraftRevision = draft?.Revision ?? 0;
                profile = draft ?? profile;
                view.TotalLines = profile?.Lines.Count ?? 0;
                view.LineStart = Math.Min(q.LineStart, Math.Max(0, view.TotalLines - 1));
                if (profile != null)
                {
                    var preview = LoadoutPreview.Build(profile, null, stock, item => Resolve(item, out _));
                    view.Lines = LoadoutEditorView.Page(preview.Skip(view.LineStart).Select((row, i) => new LoadoutEditorRow {
                        Index = view.LineStart + i, Item = row.Line.Item, Label = Label(row.Line.Item), Target = row.Line.Target,
                        Available = row.Available, Resolved = row.Resolved }));
                }
                view.NextLine = view.LineStart + view.Lines.Count;
                view.TotalStock = draft == null ? Math.Min(stock.Count, 1000000) : 0; view.StockStart = Math.Min(q.StockStart, Math.Max(0, view.TotalStock - 1));
                view.Stock = LoadoutEditorView.Page(stock.Skip(view.StockStart).Take(view.TotalStock - view.StockStart).Select((c, i) => new LoadoutEditorRow {
                    Index = view.StockStart + i, Item = c.Item, Label = Label(c.Item), Available = c.Count, Resolved = true }));
                view.NextStock = view.StockStart + view.Stock.Count;
                if (stockError != null) view.Message += " Stock unavailable: " + stockError;
                if (LoadoutFile.Error != null) view.Message += " " + LoadoutFile.Error;
                if (view.Message.Length > 256) view.Message = view.Message.Substring(0, 256);
            }
            catch (Exception e) { view = new LoadoutEditorView { Message = e.Message.Length > 256 ? e.Message.Substring(0, 256) : e.Message }; }
            return view;
        }
    }
}
