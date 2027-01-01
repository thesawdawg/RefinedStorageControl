using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Loadouts;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscLoadouts : XUiController
    {
        private static XUiC_RscLoadouts _active;
        private static Vector3i _pendingPos;
        private static Guid _epoch = Guid.NewGuid();
        private static long _nextId = 1;
        private Guid _window, _world;
        private long _request;
        private LoadoutEditAction _sentAction;
        private Vector3i _pos;
        private LoadoutEditorView _view = new LoadoutEditorView();
        private LoadoutDraftSession _capture = new LoadoutDraftSession();
        private XUiC_TextInput _name, _target;
        private bool _waiting, _backpackMode, _nameDirty;
        private long _nameRevision, _editRevision;
        private Guid _editProfile;
        private int _line = -1, _lineStart, _stockStart, _bagStart;
        private LoadoutItem _picked;
        private readonly ChosenButtons _chosen = new ChosenButtons();
        private string _selection = "", _message = "";
        private double _sentAt, _nextRefresh;
        private double _nextRunRefresh;
        private List<LoadoutCount> _bag = new List<LoadoutCount>();
        private EntityPlayerLocal Player => xui.playerUI.entityPlayer;
        private LoadoutSummary Profile => _view.Profiles.FirstOrDefault(p => p.Id == _view.Selected);
        private bool Capturing => _view.DraftId != Guid.Empty;
        private LoadoutSummary Editing => Capturing ? new LoadoutSummary { Id = _view.DraftId, Revision = _view.DraftRevision } : Profile;

        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pendingPos = pos; var manager = LocalPlayerUI.GetUIForPlayer(player).windowManager;
            manager.Close(XUiC_RscTerminal.WindowGroup); manager.Open("rscLoadouts", true);
        }
        internal static void ResetSession()
        { _active = null; _epoch = Guid.NewGuid(); _nextId = 1; }
        public override void Init()
        {
            base.Init(); _name = GetChildById("profileName") as XUiC_TextInput; _target = GetChildById("targetCount") as XUiC_TextInput;
            if (_name != null) _name.OnChangeHandler += (sender, text, fromCode) => {
                if (!fromCode && !_nameDirty) { _nameDirty = true; _nameRevision = Profile?.Revision ?? 0; }
            };
            Button("create", () => Send(LoadoutEditAction.Create));
            Button("rename", () => Send(LoadoutEditAction.Rename));
            Button("copy", () => Send(LoadoutEditAction.Duplicate));
            Button("delete", () => Send(LoadoutEditAction.Delete));
            Button("refresh", () => Send(LoadoutEditAction.Query));
            Button("restock", () => {
                if (_waiting || Capturing || Profile == null) return;
                var window = _window;
                if (ConnectionManager.Instance.IsServer)
                    HostRestockService.Start(Player, _pos, Profile.Id, Profile.Revision,
                        () => _active == this && IsOpen && _window == window);
                else RemoteRestockClient.Start(Profile.Id, Profile.Revision);
                LocalRefresh();
            });
            Button("restockCancel", () => { if (ConnectionManager.Instance.IsServer) HostRestockService.Cancel(); else RemoteRestockClient.Cancel(); LocalRefresh(); });
            Button("profilePrev", () => MoveProfile(-1)); Button("profileNext", () => MoveProfile(1));
            Button("linePrev", () => { _lineStart = Math.Max(0, _view.LineStart - 6); Send(LoadoutEditAction.Query); });
            Button("lineNext", () => { if (_view.NextLine < _view.TotalLines) { _lineStart = _view.NextLine; Send(LoadoutEditAction.Query); } });
            Button("stock", () => { _backpackMode = false; _stockStart = 0; Send(LoadoutEditAction.Query); });
            _chosen.Add(this, "stock", () => !_backpackMode); _chosen.Add(this, "backpack", () => _backpackMode);
            Button("backpack", () => { _backpackMode = true; _bagStart = 0; LocalRefresh(); });
            Button("sourcePrev", () => MoveSource(-1)); Button("sourceNext", () => MoveSource(1));
            Button("apply", () => Apply(false)); Button("remove", () => Apply(true));
            Button("capture", () => { _lineStart = 0; Send(LoadoutEditAction.BeginCapture); });
            Button("captureSave", () => Send(LoadoutEditAction.ConfirmCapture, new LoadoutEditRequest {
                Action = LoadoutEditAction.ConfirmCapture, Profile = _view.DraftId, Revision = _view.DraftRevision, Name = _name?.Text ?? "" }));
            Button("captureDiscard", () => Send(LoadoutEditAction.DiscardCapture, new LoadoutEditRequest {
                Action = LoadoutEditAction.DiscardCapture, Profile = _view.DraftId, Revision = _view.DraftRevision }));
            Button("back", () => { xui.playerUI.windowManager.Close("rscLoadouts"); XUiC_RscTerminal.Open(Player, _pos); });
            for (int i = 0; i < 6; i++)
            {
                int row = i; Button("line" + i, () => PickLine(row)); Button("source" + i, () => PickSource(row));
            }
        }
        public override void OnOpen()
        {
            base.OnOpen(); _active = this; _pos = _pendingPos; _window = Guid.NewGuid();
            _view = new LoadoutEditorView(); _capture = new LoadoutDraftSession(); _waiting = _nameDirty = _backpackMode = false;
            _lineStart = _stockStart = _bagStart = 0; _line = -1; _picked = null; _selection = ""; _message = "";
            if (_name != null) _name.Text = ""; if (_target != null) _target.Text = "1";
            if (!ConnectionManager.Instance.IsServer) { ClientSession.OpenTerminal(_pos); RemoteRestockClient.Open(_pos, _window); }
            Send(LoadoutEditAction.Query);
        }
        public override void OnClose()
        {
            if (_active == this) {
                if (ConnectionManager.Instance.IsServer) HostRestockService.Cancel();
                else { RemoteRestockClient.Close(); ClientSession.CloseTerminal(); }
                _active = null;
            }
            _window = Guid.Empty; base.OnClose();
        }
        public override void Update(float dt)
        {
            base.Update(dt); _chosen.Refresh(); if (!IsOpen) return;
            if (Time.realtimeSinceStartupAsDouble >= _nextRunRefresh)
            { _nextRunRefresh = Time.realtimeSinceStartupAsDouble + .5; LocalRefresh(); }
            if (Time.realtimeSinceStartupAsDouble >= _nextRefresh)
            {
                _nextRefresh = Time.realtimeSinceStartupAsDouble + 2;
                if (!_waiting) Send(LoadoutEditAction.Query);
                else if (Time.realtimeSinceStartupAsDouble - _sentAt >= 5)
                { _message = "Reply pending. Refresh to resynchronize before editing again."; LocalRefresh(); }
            }
        }
        private void Send(LoadoutEditAction action, LoadoutEditRequest supplied = null)
        {
            if (_waiting && (action != LoadoutEditAction.Query || Time.realtimeSinceStartupAsDouble - _sentAt < 5)) return;
            try
            {
                _world = ConnectionManager.Instance.IsServer ? DiskFile.Store?.WorldId ?? Guid.Empty : ClientEvidenceFile.WorldId;
                if (_world == Guid.Empty) { _message = "Waiting for the host world. Refresh shortly."; LocalRefresh(); return; }
                var p = action == LoadoutEditAction.Query && Capturing ? Editing : Profile;
                var q = supplied ?? new LoadoutEditRequest { Action = action, Profile = p?.Id ?? Guid.Empty,
                    Revision = _nameDirty && action != LoadoutEditAction.Delete ? _nameRevision : p?.Revision ?? 0, Name = _name?.Text ?? "" };
                q.LineStart = _lineStart; q.StockStart = _stockStart;
                // Name is irrelevant to queries/line changes and cannot make a read fail while typing.
                if (action == LoadoutEditAction.Query || action == LoadoutEditAction.SetLine || action == LoadoutEditAction.AddItem
                    || action == LoadoutEditAction.BeginCapture || action == LoadoutEditAction.EditCaptureLine) q.Name = "";
                q = LoadoutEditRequest.Read(q.Encode());
                if (_nextId == long.MaxValue) throw new InvalidOperationException("Reconnect before further loadout edits.");
                _request = _nextId++; _sentAction = action; _waiting = true; _sentAt = Time.realtimeSinceStartupAsDouble;
                if (action != LoadoutEditAction.Query) { _nameDirty = false; _line = -1; _picked = null; _selection = ""; }
                if (ConnectionManager.Instance.IsServer)
                    Accept(_world, _epoch, _window, _request, LoadoutService.Handle(Player, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, _world, q, _capture, _window));
                else
                {
                    if (action == LoadoutEditAction.AddItem || action == LoadoutEditAction.BeginCapture) GameManager.Instance.doSendLocalPlayerData(Player);
                    ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscLoadoutEdit>()
                        .Setup(_world, _epoch, _window, _request, _pos, q));
                }
                LocalRefresh();
            }
            catch (Exception e) { _waiting = false; _message = e.Message; LocalRefresh(); }
        }
        internal static void Accept(Guid world, Guid epoch, Guid window, long id, LoadoutEditorView view)
        {
            var a = _active;
            if (a == null || !a._waiting || a._world != world || epoch != _epoch || window != a._window || id != a._request
                || (!ConnectionManager.Instance.IsServer && ClientEvidenceFile.WorldId != world)) return;
            bool changed = a._view.Selected != view.Selected || a._view.DraftId != view.DraftId;
            a._waiting = false; a._view = view;
            if (a._sentAction != LoadoutEditAction.Query || changed || string.IsNullOrEmpty(a._message)
                || (!string.IsNullOrEmpty(view.Message) && !view.Message.StartsWith("Draft only.", StringComparison.Ordinal)))
                a._message = view.Message;
            if (changed || (!a._nameDirty && !a.Capturing))
            {
                if (a._name != null) a._name.Text = a.Capturing ? "Backpack supplies" : a.Profile?.Name ?? "";
                a._nameDirty = false; a._nameRevision = a.Profile?.Revision ?? 0;
            }
            if (changed) { a._line = -1; a._picked = null; a._selection = ""; }
            a.LocalRefresh();
        }
        private void MoveProfile(int direction)
        {
            if (_waiting || Capturing || _view.Profiles.Count == 0) return;
            int i = _view.Profiles.FindIndex(p => p.Id == _view.Selected);
            i = (i + direction + _view.Profiles.Count) % _view.Profiles.Count;
            _view.Selected = _view.Profiles[i].Id; _lineStart = 0; _nameDirty = false; _line = -1; _picked = null; _selection = "";
            Send(LoadoutEditAction.Query);
        }
        private void MoveSource(int direction)
        {
            if (_backpackMode)
            {
                _bagStart = Math.Max(0, Math.Min(Math.Max(0, _bag.Count - 1), _bagStart + direction * 6)); LocalRefresh();
            }
            else
            {
                if (direction > 0 && _view.NextStock >= _view.TotalStock) return;
                _stockStart = direction > 0 ? _view.NextStock : Math.Max(0, _view.StockStart - 6); Send(LoadoutEditAction.Query);
            }
        }
        private void PickLine(int row)
        {
            if (_waiting || row >= _view.Lines.Count || Editing == null) return;
            var line = _view.Lines[row]; _line = line.Index; _picked = null;
            _editProfile = Editing.Id; _editRevision = Editing.Revision; _selection = line.Label;
            if (_target != null) _target.Text = line.Target.ToString(); RefreshBindings();
        }
        private static string Back(bool chosen) => chosen ? ChosenButtons.BackText : "0,0,0,255";
        /// <summary>Returns the item in a row of the backpack or storage list, or null if the row is empty.</summary>
        private LoadoutItem SourceItem(int row) => _backpackMode ? (_bagStart + row < _bag.Count ? _bag[_bagStart + row].Item : null)
            : row < _view.Stock.Count ? _view.Stock[row].Item : null;
        private void PickSource(int row)
        {
            if (_waiting || Capturing || Profile == null) return;
            LoadoutItem item; string label;
            if (_backpackMode)
            {
                int i = _bagStart + row; if (i >= _bag.Count) return; item = _bag[i].Item; label = ItemLabel(item);
            }
            else { if (row >= _view.Stock.Count) return; item = _view.Stock[row].Item; label = _view.Stock[row].Label; }
            _picked = item; _line = -1; _editProfile = Profile.Id; _editRevision = Profile.Revision; _selection = label;
            if (_target != null) _target.Text = "1"; RefreshBindings();
        }
        private void Apply(bool remove)
        {
            if (_waiting) return;
            if (Editing == null || _editProfile != Editing.Id || (_picked == null && _line < 0))
            { _message = "Select a profile line or a supply first."; RefreshBindings(); return; }
            int target = 0;
            if (!remove && (!int.TryParse(_target?.Text, out target) || target < 0))
            { _message = "Target must be a nonnegative whole number."; RefreshBindings(); return; }
            if (remove) target = 0;
            var action = Capturing ? LoadoutEditAction.EditCaptureLine : _picked == null ? LoadoutEditAction.SetLine : LoadoutEditAction.AddItem;
            Send(action, new LoadoutEditRequest { Action = action, Profile = _editProfile, Revision = _editRevision,
                Item = _picked, Line = _line, Target = target });
        }
        private void LocalRefresh()
        {
            _bag = LoadoutService.Backpack(Player).GroupBy(c => c.Item).Select(g => new LoadoutCount(g.Key, g.Sum(c => c.Count)))
                .OrderBy(c => c.Item.ItemName, StringComparer.Ordinal).ToList();
            _bagStart = Math.Min(_bagStart, Math.Max(0, _bag.Count - 1)); RefreshBindings();
        }
        private long Held(LoadoutItem item) => _bag.Where(c => c.Item.Equals(item)).Sum(c => c.Count);
        private static string Short(string text, int length) => text.Length <= length ? text : text.Substring(0, length - 1) + "...";
        private static string Variant(LoadoutItem item) => unchecked((uint)item.Key.GetHashCode()).ToString("X8");
        private static string ItemLabel(LoadoutItem item) => LoadoutService.Resolve(item, out var value) ? value.ItemClass.GetLocalizedItemName() : item.ItemName;
        public override bool GetBindingValueInternal(ref string value, string name)
        {
            if (name == "hostmode") { value = ConnectionManager.Instance.IsServer.ToString(); return true; }
            if (name == "hostprofilemode") { value = (ConnectionManager.Instance.IsServer && !Capturing).ToString(); return true; }
            if (name == "profilemode") { value = (!Capturing).ToString(); return true; }
            if (name == "capturemode") { value = Capturing.ToString(); return true; }
            if (name.StartsWith("hasline") && int.TryParse(name.Substring(7), out int li)) { value = (li < _view.Lines.Count).ToString(); return true; }
            if (name.StartsWith("hassource") && int.TryParse(name.Substring(9), out int si)) { value = (!Capturing && (_backpackMode ? _bagStart + si < _bag.Count : si < _view.Stock.Count)).ToString(); return true; }
            if (name.StartsWith("lineBack") && int.TryParse(name.Substring(8), out int lb))
            { value = Back(lb < _view.Lines.Count && _view.Lines[lb].Index == _line); return true; }
            if (name.StartsWith("sourceBack") && int.TryParse(name.Substring(10), out int sb))
            { value = Back(_picked != null && _picked.Equals(SourceItem(sb))); return true; }
            if (name.StartsWith("lineText") && int.TryParse(name.Substring(8), out int l))
            {
                value = "";
                if (l < _view.Lines.Count) { var r = _view.Lines[l]; long held = Held(r.Item), missing = Math.Max(0, r.Target - held);
                    value = Short(r.Label, 28) + " #" + Variant(r.Item) + "   target " + r.Target + " | held " + held + " | need " + missing
                        + (r.Resolved ? " | stock " + r.Available : " | unresolved");
                    var run = ConnectionManager.Instance.IsServer ? HostRestockService.Run : null;
                    if (!Capturing && run?.ProfileId == Profile?.Id && run.ProfileRevision == Profile?.Revision && r.Index < run.Results.Length)
                    { var result = run.Results[r.Index]; value += " | got " + result.Delivered + " " + result.State; }
                    var remote = RemoteRestockClient.View;
                    if (!ConnectionManager.Instance.IsServer && !Capturing && remote.Profile == Profile?.Id && remote.Revision == Profile?.Revision && r.Index < remote.Delivered.Length)
                        value += " | got " + remote.Delivered[r.Index] + " " + remote.Lines[r.Index];
                }
                return true;
            }
            if (name.StartsWith("sourceText") && int.TryParse(name.Substring(10), out int s))
            {
                value = "";
                if (_backpackMode && _bagStart + s < _bag.Count) { var row = _bag[_bagStart + s]; value = Short(ItemLabel(row.Item), 18) + " #" + Variant(row.Item) + " (" + row.Count + ")"; }
                else if (!_backpackMode && s < _view.Stock.Count) { var row = _view.Stock[s]; value = Short(row.Label, 18) + " #" + Variant(row.Item) + " (" + row.Available + ")"; }
                return true;
            }
            switch (name)
            {
                case "profile": value = Capturing ? "Backpack draft - " + _view.TotalLines + " supplies (not saved)" : Profile == null ? "No profiles. Enter a name and Create." : Profile.Name + "  (" + (_view.Profiles.FindIndex(p => p.Id == Profile.Id) + 1) + "/" + _view.Profiles.Count + ")"; return true;
                case "modeHint": value = Localization.Get(Capturing ? "rscLoadoutCaptureHint" : "rscLoadoutHostRestockHint"); return true;
                case "linePage": value = _view.TotalLines == 0 ? "No supplies yet" : (_view.LineStart + 1) + "-" + _view.NextLine + "/" + _view.TotalLines; return true;
                case "sourcePage": value = _backpackMode ? "Backpack " + (_bag.Count == 0 ? "0/0" : (_bagStart + 1) + "-" + Math.Min(_bag.Count, _bagStart + 6) + "/" + _bag.Count)
                    : "Stock " + (_view.TotalStock == 0 ? "0/0" : (_view.StockStart + 1) + "-" + _view.NextStock + "/" + _view.TotalStock); return true;
                case "selection": value = _selection.Length == 0 ? "Select a line to edit, or a supply to add." : "Selected: " + _selection + ". Set target; zero removes this line."; return true;
                case "status": value = (_waiting ? "Waiting for host... " : "") + _message
                    + "\n" + (ConnectionManager.Instance.IsServer ? HostRestockService.Status : RemoteRestockClient.Status); return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }
        private void Button(string id, Action action)
        {
            var child = GetChildById(id); Action run = () => { try { action(); } catch (Exception e) { _message = e.Message; RefreshBindings(); } };
            if (child is XUiC_SimpleButton button) button.OnPressed += (sender, mouse) => run();
            else if (child != null) child.OnPress += (sender, mouse) => run();
        }
    }
}
