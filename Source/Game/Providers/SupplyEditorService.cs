using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Supply;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class SupplyEditorContext
    {
        internal Guid World, Window, Controller, Selected;
        internal string Actor, Message = "";
        internal EntityPlayer Player;
        internal object Terminal;
        internal double Expires;
        internal readonly Dictionary<Guid, LoadoutItem> Stock = new Dictionary<Guid, LoadoutItem>();
        internal void Clear() { Stock.Clear(); Selected = Guid.Empty; Message = ""; }
    }
    internal static class SupplyEditorService
    {
        private static Guid _catalogWorld;
        private static LoadoutItem[] _catalog = Array.Empty<LoadoutItem>();
        private static LoadoutItem[] Catalog(Guid world)
        {
            if (_catalogWorld == world) return _catalog;
            var items = new List<LoadoutItem>();
            foreach (var c in ItemClass.list)
                if (c != null && c.CanStack() && c.MaxCount > 1 && !c.HasQuality && !(c is ItemClassArmor) && !(c is ItemClassModifier) && !(c is ItemClassQuest)
                    && LoadoutService.TryItem(new ItemValue(c.Id), out var item)) items.Add(item);
            _catalog = items.Distinct().ToArray(); _catalogWorld = world; return _catalog;
        }
        internal static SupplyView Handle(EntityPlayer player, PlatformUserIdentifierAbs actor, Vector3i pos, Guid world,
            Guid window, SupplyEditRequest request, SupplyEditorContext ctx)
        {
            try
            {
                var q = SupplyEditRequest.Read(request.Encode());
                if (actor == null || window == Guid.Empty || world == Guid.Empty || world != DiskFile.Store?.WorldId)
                    throw new InvalidOperationException("Supply world/player unavailable. Reopen the terminal.");
                if (ctx.Actor != null && (ctx.Actor != actor.CombinedString || ctx.World != world)) throw new InvalidOperationException("Supply session identity changed.");
                if (q.Action == SupplyAction.Close)
                { SupplyContributions.Close(actor.CombinedString, window); if (ctx.Window == window) { ctx.Clear(); ctx.Window = Guid.Empty; } return new SupplyView(); }
                SupplyContributions.Tick(); var scope = SupplyAccess.Resolve(actor, player, pos, world); var store = SupplyBoardFile.Require();
                if (ctx.Window != window || ctx.Controller != scope.Controller || ctx.Player != player || !ReferenceEquals(ctx.Terminal, scope.Terminal)
                    || Time.realtimeSinceStartupAsDouble > ctx.Expires)
                { SupplyContributions.Close(actor.CombinedString, ctx.Window); ctx.Clear(); }
                ctx.Actor = actor.CombinedString; ctx.World = world; ctx.Window = window; ctx.Controller = scope.Controller;
                ctx.Player = player; ctx.Terminal = scope.Terminal; ctx.Expires = Time.realtimeSinceStartupAsDouble + 15;
                bool exists = store.Exists(scope.Controller);
                if (q.Action == SupplyAction.CreateBoard)
                {
                    if (q.Controller != scope.Controller) throw new InvalidOperationException("Controller changed. Refresh first.");
                    if (!DeviceInspection.MayConfigure(actor, scope.ControllerPosition, NodeKind.Controller, out string authority)) throw new InvalidOperationException(authority);
                    store.CreateBoard(actor.CombinedString, scope.Controller); SupplyBoardFile.Commit(); exists = true;
                    ctx.Message = "Private supply board created. Owner manages membership separately from storage access.";
                }
                if (!exists) return new SupplyView { Available = true, Controller = scope.Controller, Message = "No supply board. Create one with native controller build permission." };
                if (!store.IsMember(actor.CombinedString, scope.Controller))
                { ctx.Clear(); return new SupplyView { Available = true, Controller = scope.Controller, BoardExists = true, BoardRevision = 1,
                    Message = "Supply board is private. Ask its owner to add your exact player name/ID. Board membership grants no storage access." }; }
                var board = store.Get(actor.CombinedString, scope.Controller);
                if (q.Action != SupplyAction.Query && q.Action != SupplyAction.CreateBoard
                    && (q.Controller != scope.Controller || q.BoardRevision != board.Revision)) throw new InvalidOperationException("Supply board changed. Refresh before editing/contributing.");
                SupplyRequest selected = q.Request == Guid.Empty ? null : board.Requests.FirstOrDefault(r => r.Id == q.Request);
                if (q.Action != SupplyAction.Query && q.Action != SupplyAction.CreateBoard && q.Action != SupplyAction.SetMember
                    && (selected == null || selected.Revision != q.RequestRevision) && q.Action != SupplyAction.CreateRequest)
                    throw new InvalidOperationException("Supply request changed. Select it again.");
                SupplyGrant prepared = null;
                switch (q.Action)
                {
                    case SupplyAction.SetMember:
                        string member = board.Members.Contains(q.Person) ? q.Person : SupplyAccess.PlayerId(q.Person);
                        store.SetMember(actor.CombinedString, scope.Controller, board.Revision, member, q.Allow); SupplyBoardFile.Commit();
                        if (!q.Allow) SupplyContributions.Revoke(member, scope.Controller);
                        ctx.Message = q.Allow ? "Board member added. Storage permissions are unchanged." : "Membership revoked; unconsumed approvals withdrawn."; break;
                    case SupplyAction.CreateRequest:
                        ctx.Selected = store.CreateRequest(actor.CombinedString, scope.Controller, board.Revision, q.Title, Array.Empty<LoadoutLine>(), _ => true).Id;
                        SupplyBoardFile.Commit(); ctx.Message = "Open project created. Select visible stock and add its material/count lines."; break;
                    case SupplyAction.SelectRequest: ctx.Selected = selected.Id; ctx.Message = "Project selected. Contributions are historical deposits, not reserved supplies."; break;
                    case SupplyAction.AddLine:
                        if (!ctx.Stock.TryGetValue(q.Ticket, out var item) || (!Catalog(world).Contains(item) && !Visible(scope, actor).Any(c => c.Item.Equals(item))))
                            throw new InvalidOperationException("Material selection changed. Refresh and select again.");
                        store.AddLine(actor.CombinedString, scope.Controller, board.Revision, selected.Id, selected.Revision, item, q.Target, i => LoadoutService.Resolve(i, out _));
                        SupplyBoardFile.Commit(); ctx.Selected = selected.Id; ctx.Message = "Exact material line added; existing stock is not credited."; break;
                    case SupplyAction.Cancel:
                        store.CancelRequest(actor.CombinedString, scope.Controller, board.Revision, selected.Id, selected.Revision); SupplyBoardFile.Commit();
                        ctx.Message = "Request cancelled. Deposited items and receipt history remain unchanged."; break;
                    case SupplyAction.Prepare:
                        prepared = SupplyContributions.Prepare(actor, player, pos, window, scope, selected, q.Line, q.Count);
                        ctx.Selected = selected.Id; ctx.Message = "Contribution approved for one matching unlocked backpack stack; excess stays in its slot."; break;
                }
                board = store.Get(actor.CombinedString, scope.Controller);
                var view = Build(board, scope, actor, ctx, q); if (prepared != null)
                { view.Permit = prepared.Id; view.ContributionItem = prepared.Item; view.ContributionCount = prepared.Count; }
                view.Encode(); return view;
            }
            catch (Exception e) { ctx.Stock.Clear(); ctx.Message = e.Message; return new SupplyView { Message = Limit(e.Message, 512) }; }
        }
        private static string Limit(string s, int n) => StockEditorService.Limit(s, n);
        private static string Label(LoadoutItem item) => Limit(LoadoutService.Resolve(item, out var value) ? value.ItemClass.GetLocalizedItemName() : item.ItemName + " (unresolved)", 256);
        private static List<LoadoutCount> Visible(SupplyScope scope, PlatformUserIdentifierAbs actor)
        {
            var totals = new Dictionary<LoadoutItem, long>();
            foreach (var provider in scope.Network.Providers.Where(p => !p.InUse && p.CanView(actor)))
            {
                var entries = new Dictionary<ItemKey, TransferService.Entry>(); provider.AddEntries(entries);
                foreach (var entry in entries.Values)
                    if (entry.Count > 0 && LoadoutService.TryItem(entry.Sample, out var item))
                    { totals.TryGetValue(item, out long n); totals[item] = n > long.MaxValue - entry.Count ? long.MaxValue : n + entry.Count; }
            }
            return totals.Select(t => new LoadoutCount(t.Key, t.Value)).OrderBy(t => Label(t.Item), StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => Convert.ToBase64String(t.Item.Key.ToArray()), StringComparer.Ordinal).ToList();
        }
        private static int Start(int wanted, int total) => Math.Min(wanted / SupplyView.PageSize, Math.Max(0, (total - 1) / SupplyView.PageSize)) * SupplyView.PageSize;
        private static SupplyView Build(SupplyBoard board, SupplyScope scope, PlatformUserIdentifierAbs actor, SupplyEditorContext ctx, SupplyEditRequest q)
        {
            var selected = board.Requests.FirstOrDefault(r => r.Id == ctx.Selected);
            var totals = Visible(scope, actor).ToDictionary(c => c.Item, c => c.Count);
            var labels = Catalog(board.World).Concat(totals.Keys).Concat(selected?.Lines.Select(l => l.Item) ?? Enumerable.Empty<LoadoutItem>()).Distinct()
                .GroupBy(i => i.ItemName).SelectMany(g => g.OrderBy(i => Convert.ToBase64String(i.Key.ToArray()), StringComparer.Ordinal)
                    .Select((item, index) => new { Item = item, Text = Limit(Label(item) + (g.Count() > 1 ? " (variant " + (index + 1) + "/" + g.Count() + ")" : ""), 256) }))
                .ToDictionary(i => i.Item, i => i.Text);
            string ScopedLabel(LoadoutItem item) => labels.TryGetValue(item, out var text) ? text : Label(item);
            var stock = Catalog(board.World).Concat(totals.Keys).Distinct()
                .Where(item => q.Search.Length == 0 || Label(item).IndexOf(q.Search, StringComparison.OrdinalIgnoreCase) >= 0
                    || item.ItemName.IndexOf(q.Search, StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(item => new LoadoutCount(item, totals.TryGetValue(item, out var count) ? count : 0))
                .OrderBy(c => Label(c.Item), StringComparer.OrdinalIgnoreCase).ThenBy(c => Convert.ToBase64String(c.Item.Key.ToArray()), StringComparer.Ordinal).ToList();
            if (stock.Count > 1000000) throw new InvalidOperationException("Visible supply reference limit exceeded.");
            int rs = Start(q.RequestStart, board.Requests.Count), ss = Start(q.StockStart, stock.Count), ls = Start(q.LineStart, selected?.Lines.Count ?? 0);
            var previous = ctx.Stock.ToDictionary(p => p.Value, p => p.Key);
            ctx.Stock.Clear(); var rows = stock.Skip(ss).Take(SupplyView.PageSize).Select(c => {
                var token = previous.TryGetValue(c.Item, out var old) ? old : Guid.NewGuid(); ctx.Stock.Add(token, c.Item);
                return new SupplyStockRow { Ticket = token, Label = Limit(ScopedLabel(c.Item) + " | visible stored " + c.Count, 256) };
            }).ToArray();
            bool owner = actor.CombinedString == board.Owner;
            return new SupplyView { Available = board.Available, BoardExists = true, Member = true, Owner = owner, Controller = board.Controller,
                BoardRevision = board.Revision, Request = selected?.Id ?? Guid.Empty, RequestRevision = selected?.Revision ?? 0,
                ProjectTitle = selected?.Title ?? "", OwnerName = SupplyAccess.Name(board.Owner), Message = Limit(ctx.Message, 512),
                RequestStart = rs, TotalRequests = board.Requests.Count, StockStart = ss, TotalStock = stock.Count, LineStart = ls, TotalLines = selected?.Lines.Count ?? 0,
                Members = owner ? board.Members.Select(m => Limit(SupplyAccess.Name(m) + " | " + m, 256)).ToArray() : Array.Empty<string>(),
                Requests = board.Requests.Skip(rs).Take(SupplyView.PageSize).Select(r => new SupplyRequestRow { Id = r.Id, Revision = r.Revision,
                    Title = r.Title, Requester = SupplyAccess.Name(r.Requester), State = r.Status == SupplyRequestStatus.InProgress ? "In progress" : r.Status.ToString() }).ToArray(),
                Lines = selected == null ? Array.Empty<SupplyLineRow>() : selected.Lines.Skip(ls).Take(SupplyView.PageSize).Select((l, i) => new SupplyLineRow {
                    Index = ls + i, Label = ScopedLabel(l.Item), Target = l.Target, Credited = l.Contributed, Outstanding = l.Outstanding, Pending = l.Reserved }).ToArray(), Stock = rows };
        }
    }
}
