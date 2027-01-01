using System;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Stock;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscStock : XUiController
    {
        private static XUiC_RscStock _active;
        private static Vector3i _pending;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;
        private static StockEditorContext _host = new StockEditorContext();
        private Guid _world, _window, _editController, _editSelection;
        private long _request, _editRevision;
        private Vector3i _pos;
        private bool _waiting, _targetDirty;
        private double _sent, _refresh;
        private XUiC_TextInput _target, _crafts, _search;
        private readonly ChosenButtons _chosen = new ChosenButtons();
        private StockEditorView _view = new StockEditorView();
        private string _status = "";
        private EntityPlayerLocal Player => xui.playerUI.entityPlayer;
        internal static void ResetSession() { _active = null; _epoch = Guid.NewGuid(); _next = 1; _host = new StockEditorContext(); }
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        { _pending = pos; var wm = LocalPlayerUI.GetUIForPlayer(player).windowManager; wm.Close("rscTerminal"); wm.Open("rscStock", true); }
        public override void Init()
        {
            base.Init(); _target = GetChildById("stockTarget") as XUiC_TextInput; _crafts = GetChildById("stockCrafts") as XUiC_TextInput;
            _search = GetChildById("stockSearch") as XUiC_TextInput;
            if (_target != null) _target.OnChangeHandler += (sender, text, fromCode) => {
                if (!fromCode && !_targetDirty) { _targetDirty = true; _editController = _view.Controller; _editSelection = _view.Selection; _editRevision = _view.Revision; }
            };
            for (int i = 0; i < StockEditorView.PageSize; i++)
            {
                int row = i;
                Button("target" + i, () => Pick(_view.Targets, row)); Button("stored" + i, () => Pick(_view.Stock, row));
                _chosen.Add(this, "target" + i, () => row < _view.Targets.Length && _view.Targets[row].Label == _view.SelectedLabel);
                _chosen.Add(this, "stored" + i, () => row < _view.Stock.Length && _view.Stock[row].Label == _view.SelectedLabel);
                _chosen.Add(this, "recipe" + i, () => row < _view.Recipes.Length && _view.Recipes[row].Index == _view.Recipe);
                Button("recipe" + i, () => { if (row < _view.Recipes.Length) { if (_crafts != null) _crafts.Text = "0"; Send(StockEditAction.SelectRecipe, _view.Recipes[row].Ticket); } });
            }
            Button("targetPrev", () => Page(0, -1)); Button("targetNext", () => Page(0, 1));
            Button("storedPrev", () => Page(1, -1)); Button("storedNext", () => Page(1, 1));
            Button("recipePrev", () => Page(2, -1)); Button("recipeNext", () => Page(2, 1));
            Button("detailPrev", () => Page(3, -1)); Button("detailNext", () => Page(3, 1));
            Button("saveTarget", () => Send(StockEditAction.SetTarget, _targetDirty ? _editSelection : _view.Selection));
            Button("review", () => Send(StockEditAction.Review, _view.Selection));
            Button("confirm", () => { if (_view.CanConfirm) Send(StockEditAction.Confirm, _view.Review); });
            Button("discard", () => Send(StockEditAction.Discard)); Button("refresh", () => Send(StockEditAction.Query));
            Button("search", () => { _view.StockStart = 0; Send(StockEditAction.Query); });
            Button("back", () => { xui.playerUI.windowManager.Close("rscStock"); XUiC_RscTerminal.Open(Player, _pos); });
        }
        private void Pick(StockEditorRow[] rows, int row)
        { if (_waiting || row >= rows.Length) return; _targetDirty = false; if (_crafts != null) _crafts.Text = "0"; Send(StockEditAction.SelectItem, rows[row].Ticket); }
        public override void OnOpen()
        {
            base.OnOpen(); _active = this; _pos = _pending; _window = Guid.NewGuid(); _waiting = _targetDirty = false;
            _view = new StockEditorView(); _status = ""; if (_target != null) _target.Text = "0"; if (_crafts != null) _crafts.Text = "0"; if (_search != null) _search.Text = "";
            Send(StockEditAction.Query);
        }
        public override void OnClose()
        { if (_active == this) { Send(StockEditAction.Close, closing: true); _active = null; } _window = Guid.Empty; base.OnClose(); }
        public override void Update(float dt)
        {
            base.Update(dt); _chosen.Refresh(); double now = Time.realtimeSinceStartupAsDouble;
            if (!IsOpen || now < _refresh) return; _refresh = now + 3;
            if (!_waiting || now - _sent >= 5) Send(StockEditAction.Query); // Never retry a mutation.
        }
        private void Send(StockEditAction action, Guid ticket = default(Guid), bool closing = false)
        {
            if (_waiting && !closing && (action != StockEditAction.Query || Time.realtimeSinceStartupAsDouble - _sent < 5)) return;
            try
            {
                _world = ConnectionManager.Instance.IsServer ? DiskFile.Store?.WorldId ?? Guid.Empty : ClientEvidenceFile.WorldId;
                if (_world == Guid.Empty) throw new InvalidOperationException("Waiting for world identity. Refresh shortly.");
                if (_next == long.MaxValue) throw new InvalidOperationException("Reconnect before further stock edits.");
                int target = 0, crafts = 0;
                if (action == StockEditAction.SetTarget && (!int.TryParse(_target?.Text, out target) || target < 0)) throw new InvalidOperationException("Enter a nonnegative whole target; 0 removes it.");
                if (action == StockEditAction.Review && (!int.TryParse(_crafts?.Text, out crafts) || crafts < 0)) throw new InvalidOperationException("Enter whole crafts; 0 uses the capped shortage batch.");
                bool edited = action == StockEditAction.SetTarget && _targetDirty;
                var q = new StockEditRequest { Action = action, Ticket = ticket, Controller = edited ? _editController : _view.Controller,
                    Revision = edited ? _editRevision : _view.Revision, Target = target, Crafts = crafts, TargetStart = _view.TargetStart,
                    StockStart = _view.StockStart, RecipeStart = _view.RecipeStart, DetailPage = _view.DetailPage, Search = closing ? "" : _search?.Text ?? "" };
                if (closing) q.TargetStart = q.StockStart = q.RecipeStart = q.DetailPage = 0;
                q = StockEditRequest.Read(q.Encode()); _request = _next++; _waiting = true; _sent = Time.realtimeSinceStartupAsDouble;
                if (action == StockEditAction.SetTarget) _targetDirty = false;
                if (ConnectionManager.Instance.IsServer) Accept(_world, _epoch, _window, _request,
                    StockEditorService.Handle(Player, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, _world, _window, q, _host));
                else ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscStockEdit>().Setup(_world, _epoch, _window, _request, _pos, q));
                RefreshBindings();
            }
            catch (Exception e) { _waiting = false; _status = e.Message; RefreshBindings(); }
        }
        internal static void Accept(Guid world, Guid epoch, Guid window, long id, StockEditorView view)
        {
            var a = _active;
            if (a == null || !a._waiting || a._world != world || _epoch != epoch || a._window != window || a._request != id
                || !ConnectionManager.Instance.IsServer && ClientEvidenceFile.WorldId != world) return;
            bool changed = a._view.Selection != view.Selection;
            a._view = view; a._waiting = false; a._status = view.Message;
            if (changed || !a._targetDirty) { if (a._target != null) a._target.Text = view.SelectedTarget.ToString(); a._targetDirty = false; }
            a.RefreshBindings();
        }
        private void Page(int kind, int delta)
        {
            if (_waiting) return;
            int start = kind == 0 ? _view.TargetStart : kind == 1 ? _view.StockStart : kind == 2 ? _view.RecipeStart : _view.DetailPage;
            int total = kind == 0 ? _view.TotalTargets : kind == 1 ? _view.TotalStock : kind == 2 ? _view.TotalRecipes : _view.DetailPages;
            int next = Math.Max(0, start + delta * (kind == 3 ? 1 : StockEditorView.PageSize)); if (delta > 0 && next >= total) return;
            if (kind == 0) _view.TargetStart = next; else if (kind == 1) _view.StockStart = next; else if (kind == 2) _view.RecipeStart = next; else _view.DetailPage = next;
            Send(StockEditAction.Query);
        }
        private static string Row(StockEditorRow row) => row.Label + " | " + (row.Target > 0 ? "goal " + row.Target + ", stored " + row.Stored + ", short " + row.Missing : "stored " + row.Stored)
            + (!row.Resolved ? " (unresolved)" : "") + (row.Warning ? " *work" : "");
        public override bool GetBindingValueInternal(ref string value, string name)
        {
            if (name.StartsWith("targetRow") && int.TryParse(name.Substring(9), out int t)) { value = t < _view.Targets.Length ? Row(_view.Targets[t]) : ""; return true; }
            if (name.StartsWith("storedRow") && int.TryParse(name.Substring(9), out int s)) { value = s < _view.Stock.Length ? Row(_view.Stock[s]) : ""; return true; }
            if (name.StartsWith("recipeRow") && int.TryParse(name.Substring(9), out int r)) { value = r < _view.Recipes.Length ? _view.Recipes[r].Label : ""; return true; }
            switch (name)
            {
                case "selection": value = _view.SelectedLabel; return true;
                case "summary": value = _view.Summary; return true;
                case "detail": value = _view.Detail; return true;
                case "canConfirm": value = (!_waiting && _view.CanConfirm).ToString(); return true;
                case "targetPage": value = PageText(_view.TargetStart, _view.TotalTargets); return true;
                case "storedPage": value = PageText(_view.StockStart, _view.TotalStock); return true;
                case "recipePage": value = PageText(_view.RecipeStart, _view.TotalRecipes); return true;
                case "detailPage": value = "Details " + (_view.DetailPage + 1) + "/" + _view.DetailPages + (_view.Review == Guid.Empty ? "" : " | reviewed snapshot"); return true;
                case "status": value = (_waiting ? "Waiting for host... " : "") + _status; return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }
        private static string PageText(int start, int total) => total == 0 ? "None" : (start + 1) + "-" + Math.Min(start + StockEditorView.PageSize, total) + "/" + total;
        private void Button(string id, Action run)
        {
            var child = GetChildById(id);
            if (child is XUiC_SimpleButton button) button.OnPressed += (sender, mouse) => run();
            else if (child != null) child.OnPress += (sender, mouse) => run();
        }
    }
}
