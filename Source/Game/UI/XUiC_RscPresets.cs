using System;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Routing;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscPresets : XUiController
    {
        private static XUiC_RscPresets _active;
        private static Vector3i _pending;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;
        private static PresetEditorContext _host = new PresetEditorContext();
        private Guid _world, _window;
        private long _request, _nameRevision;
        private Vector3i _pos;
        private bool _waiting, _nameDirty;
        private double _sent, _refresh;
        private XUiC_TextInput _name;
        private PresetView _view = new PresetView();
        private string _status = "";
        private EntityPlayerLocal Player => xui.playerUI.entityPlayer;
        private PresetSummary CurrentPreset => _view.Presets.FirstOrDefault(p => p.Id == _view.Selected);
        internal static void ResetSession() { _active = null; _epoch = Guid.NewGuid(); _next = 1; _host = new PresetEditorContext(); }
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pending = pos; var wm = LocalPlayerUI.GetUIForPlayer(player).windowManager;
            wm.Close("rscInterface"); wm.Close("rscCabinet"); wm.Open("rscPresets", true);
        }
        public override void Init()
        {
            base.Init(); _name = GetChildById("presetName") as XUiC_TextInput;
            if (_name != null) _name.OnChangeHandler += (sender, text, fromCode) => {
                if (!fromCode && !_nameDirty) { _nameDirty = true; _nameRevision = CurrentPreset?.Revision ?? 0; }
            };
            Button("save", () => Send(PresetAction.Save)); Button("replace", () => Send(PresetAction.Replace));
            Button("rename", () => Send(PresetAction.Rename)); Button("delete", () => Send(PresetAction.Delete));
            Button("copy", () => Send(PresetAction.Copy)); Button("paste", () => Send(PresetAction.PastePreview));
            Button("use", () => Send(PresetAction.PresetPreview)); Button("overflow", () => Send(PresetAction.OverflowPreview));
            Button("apply", () => { if (_view.CanApply) Send(PresetAction.Apply); }); Button("discard", () => Send(PresetAction.Discard));
            Button("previous", () => Select(-1)); Button("next", () => Select(1));
            Button("pagePrev", () => Page(-1)); Button("pageNext", () => Page(1)); Button("refresh", () => Send(PresetAction.Query));
            Button("back", () => { xui.playerUI.windowManager.Close("rscPresets"); XUiC_RscInterface.Open(Player, _pos); });
        }
        public override void OnOpen()
        {
            base.OnOpen(); _active = this; _pos = _pending; _window = Guid.NewGuid(); _waiting = _nameDirty = false;
            _view = new PresetView(); _status = ""; if (_name != null) _name.Text = "";
            Send(PresetAction.Query);
        }
        public override void OnClose()
        {
            if (_active == this) { Send(PresetAction.Discard, true); _active = null; }
            _window = Guid.Empty; base.OnClose();
        }
        public override void Update(float dt)
        {
            base.Update(dt); if (!IsOpen || Time.realtimeSinceStartupAsDouble < _refresh) return;
            _refresh = Time.realtimeSinceStartupAsDouble + 2;
            if (!_waiting || Time.realtimeSinceStartupAsDouble - _sent >= 5) Send(PresetAction.Query);
        }
        private void Send(PresetAction action, bool closing = false)
        {
            if (_waiting && !closing && (action != PresetAction.Query || Time.realtimeSinceStartupAsDouble - _sent < 5)) return;
            try
            {
                _world = ConnectionManager.Instance.IsServer ? DiskFile.Store?.WorldId ?? Guid.Empty : ClientEvidenceFile.WorldId;
                if (_world == Guid.Empty) throw new InvalidOperationException("Waiting for world identity; refresh shortly.");
                if (_next == long.MaxValue) throw new InvalidOperationException("Reconnect before further preset edits.");
                var q = new PresetRequest { Action = action, Preset = _view.Selected,
                    Revision = _nameDirty && (action == PresetAction.Rename || action == PresetAction.Replace) ? _nameRevision : CurrentPreset?.Revision ?? 0,
                    Preview = _view.Preview, Page = _view.Page,
                    Name = action == PresetAction.Save || action == PresetAction.Replace || action == PresetAction.Rename ? _name?.Text ?? "" : "" };
                q = PresetRequest.Read(q.Encode());
                _request = _next++; _waiting = true; _sent = Time.realtimeSinceStartupAsDouble;
                if (action != PresetAction.Query) _nameDirty = false;
                if (ConnectionManager.Instance.IsServer)
                    Accept(_world, _epoch, _window, _request, PresetEditorService.Handle(Player, Platform.PlatformManager.InternalLocalUserIdentifier,
                        _pos, _world, _window, q, _host));
                else ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscPresetEdit>().Setup(_world, _epoch, _window, _request, _pos, q));
                RefreshBindings();
            }
            catch (Exception e) { _waiting = false; _status = e.Message; RefreshBindings(); }
        }
        internal static void Accept(Guid world, Guid epoch, Guid window, long id, PresetView view)
        {
            var a = _active;
            if (a == null || !a._waiting || a._world != world || epoch != _epoch || a._window != window || id != a._request
                || !ConnectionManager.Instance.IsServer && ClientEvidenceFile.WorldId != world) return;
            bool changed = a._view.Selected != view.Selected;
            a._waiting = false; a._view = view; a._status = view.Message;
            if (changed || !a._nameDirty) { if (a._name != null) a._name.Text = a.CurrentPreset?.Name ?? ""; a._nameDirty = false; }
            a.RefreshBindings();
        }
        private void Select(int delta)
        {
            if (_waiting || _view.Presets.Length == 0) return;
            int i = Array.FindIndex(_view.Presets, p => p.Id == _view.Selected);
            _view.Selected = _view.Presets[(i + delta + _view.Presets.Length) % _view.Presets.Length].Id;
            _view.Page = 0; _nameDirty = false; Send(PresetAction.Query);
        }
        private void Page(int delta)
        {
            if (_waiting) return;
            int page = Math.Max(0, _view.Page + delta * PresetView.PageSize);
            if (delta > 0 && page >= Math.Max(_view.Before.Total, _view.After.Total)) return;
            _view.Page = page; Send(PresetAction.Query);
        }
        private static string Summary(PresetPage p) => "Priority " + p.Priority + " | " + p.Mode + " | " + p.Total + " explicit names";
        public override bool GetBindingValueInternal(ref string value, string name)
        {
            if (name.StartsWith("beforeName") && int.TryParse(name.Substring(10), out int b)) { value = b < _view.Before.Names.Length ? _view.Before.Names[b] : ""; return true; }
            if (name.StartsWith("afterName") && int.TryParse(name.Substring(9), out int a)) { value = a < _view.After.Names.Length ? _view.After.Names[a] : ""; return true; }
            switch (name)
            {
                case "selection": value = !_view.Available ? "Settings unavailable. Refresh when the target is ready." : CurrentPreset == null ? "No saved presets. Name this target's settings and Save current." : CurrentPreset.Name + " | priority " + CurrentPreset.Priority + " | " + CurrentPreset.Mode + " | " + CurrentPreset.Names + " names"; return true;
                case "beforeInfo": value = _view.Available ? Summary(_view.Before) : "Unavailable"; return true;
                case "afterInfo": value = _view.Available ? Summary(_view.After) : "Unavailable"; return true;
                case "afterTitle": value = _view.Preview != Guid.Empty ? "After - staged snapshot" : "Saved/clipboard snapshot - not staged"; return true;
                case "beforeTitle": value = _view.Preview != Guid.Empty ? "Before - reviewed snapshot" : "Current target routing"; return true;
                case "page": int total = Math.Max(_view.Before.Total, _view.After.Total); value = total == 0 ? "No explicit names" : (_view.Page + 1) + "-" + Math.Min(total, _view.Page + PresetView.PageSize) + "/" + total; return true;
                case "canApply": value = _view.CanApply.ToString(); return true;
                case "status": value = (_waiting ? "Waiting for host... " : "") + _status
                    + (_view.Consumed ? " Confirmation consumed; review again for another Apply." : "")
                    + "\nClipboard: " + (_view.Clipboard ? "copied privately" : "empty") + (_view.Stale ? " | target changed" : ""); return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }
        private void Button(string id, Action action)
        {
            var child = GetChildById(id); Action run = () => { try { action(); } catch (Exception e) { _status = e.Message; RefreshBindings(); } };
            if (child is XUiC_SimpleButton button) button.OnPressed += (sender, mouse) => run();
            else if (child != null) child.OnPress += (sender, mouse) => run();
        }
    }
}
