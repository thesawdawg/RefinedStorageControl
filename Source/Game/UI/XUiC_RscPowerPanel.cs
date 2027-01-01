using System;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The Power Panel's window: groups on the left, devices on the right. It shows what the host answers and never assumes
    /// that a click worked.
    /// </summary>
    [Preserve]
    public class XUiC_RscPowerPanel : XUiController
    {
        private const string GroupName = "rscPowerPanel";
        private const int GroupRows = 8, DeviceRows = 9;
        private const double RefreshSeconds = 1, TimeoutSeconds = 5, SureSeconds = 4;
        private static XUiC_RscPowerPanel _active;
        private static Vector3i _pendingPos;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;

        private PanelView _view = new PanelView();
        private XUiC_TextInput _name;
        private Vector3i _pos;
        private long _request;
        private bool _waiting, _editing;
        private double _sent, _sureUntil;
        private object _sure; // the device or group whose button was pressed once and has to be pressed again
        private string _message = "";
        private int _selected, _groupPage, _devicePage;
        private PanelKind? _kind;
        private PanelRequest _click;
        private PanelDevice[] _rows = new PanelDevice[0];

        internal static void ResetSession()
        {
            _active = null;
            _epoch = Guid.NewGuid();
            _next = 1;
        }

        /// <summary>Opens the window for one panel.</summary>
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pendingPos = pos;
            var windows = LocalPlayerUI.GetUIForPlayer(player).windowManager;
            windows.Close(GroupName); // an open window would keep showing its own panel
            windows.Open(GroupName, true);
        }

        private PanelGroup Chosen => _view.Groups.FirstOrDefault(g => g.Id == _selected);

        private bool IsSure(object what) => what.Equals(_sure) && Time.realtimeSinceStartupAsDouble < _sureUntil;

        public override void Init()
        {
            base.Init();
            _name = GetChildById("groupName") as XUiC_TextInput;
            Button("groupAll", () => Select(0));
            for (int i = 0; i < GroupRows; i++)
            {
                int row = i;
                Button("group" + i, () => Select(GroupAt(row)?.Id ?? 0));
            }
            for (int i = 0; i < DeviceRows; i++)
            {
                int row = i;
                Button("device" + i, () => Click(DeviceAt(row)));
                Button("smelt" + i, () => Option(DeviceAt(row), PanelAction.SwitchSmelting, fire => fire.Smelts));
                Button("auto" + i, () => Option(DeviceAt(row), PanelAction.SwitchAutoOff, fire => fire.AutoOff));
            }
            Button("groupPrev", () => { _groupPage--; Show(); });
            Button("groupNext", () => { _groupPage++; Show(); });
            Button("devicePrev", () => { _devicePage--; Show(); });
            Button("deviceNext", () => { _devicePage++; Show(); });
            Button("kind", NextKind);
            Button("groupOn", () => Send(new PanelRequest { Action = PanelAction.SwitchGroup, Group = _selected, On = true }));
            Button("groupOff", () => Send(new PanelRequest { Action = PanelAction.SwitchGroup, Group = _selected }));
            Button("groupMode", () => Send(new PanelRequest { Action = PanelAction.SetMode, Group = _selected,
                Mode = (GroupMode)(((int)(Chosen?.Mode ?? GroupMode.Hand) + 1) % Enum.GetValues(typeof(GroupMode)).Length) }));
            Button("groupEdit", () => { _editing = !_editing; _devicePage = 0; Show(); });
            Button("groupDelete", () =>
            {
                if (Confirmed("group" + _selected))
                    Send(new PanelRequest { Action = PanelAction.Delete, Group = _selected });
            });
            Button("groupCreate", () => Send(new PanelRequest { Action = PanelAction.Create, Text = _name?.Text ?? "" }));
            Button("groupRename", () => Send(new PanelRequest { Action = PanelAction.Rename, Group = _selected, Text = _name?.Text ?? "" }));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _active = this;
            _pos = _pendingPos;
            _view = new PanelView();
            _message = "";
            _waiting = false;
            _kind = null;
            _sure = null;
            if (_name != null)
                _name.Text = "";
            Select(0);
            Send(new PanelRequest());
        }

        public override void OnClose()
        {
            if (_active == this)
                _active = null;
            base.OnClose();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (!IsOpen)
                return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (_sure != null && now >= _sureUntil)
            {
                _sure = null;
                if (_message == Say("FeedsUs"))
                    _message = "";
                Show();
            }
            // After a lost answer only the harmless query is repeated, never the click itself.
            if (now - _sent < (_waiting && _click.Action != PanelAction.Query ? TimeoutSeconds : RefreshSeconds))
                return;
            _waiting = false;
            Send(new PanelRequest());
        }

        private void Select(int group)
        {
            _selected = group;
            _editing = false;
            _devicePage = 0;
            _sure = null;
            Show();
        }

        private void NextKind()
        {
            var kinds = _view.Devices.Select(d => d.Kind).Distinct().OrderBy(k => k).Select(k => (PanelKind?)k).ToList();
            _kind = _kind == null ? kinds.FirstOrDefault() : kinds.FirstOrDefault(k => k > _kind);
            _devicePage = 0;
            Show();
        }

        // Asks for a second press within a few seconds.
        private bool Confirmed(object what)
        {
            bool sure = IsSure(what);
            _sure = sure ? null : what;
            _sureUntil = Time.realtimeSinceStartupAsDouble + SureSeconds;
            Show();
            return sure;
        }

        private void Click(PanelDevice device)
        {
            if (device == null)
                return;
            if (_editing)
                Send(new PanelRequest { Action = PanelAction.Put, Device = device.Id, Group = device.Group == _selected ? 0 : _selected });
            else if (!device.On || !device.FeedsUs || Confirmed(device.Id))
                Send(new PanelRequest { Action = PanelAction.Switch, Device = device.Id, On = !device.On, Sure = device.FeedsUs });
            else
            {
                _message = Say("FeedsUs");
                RefreshBindings();
            }
        }

        private void Option(PanelDevice device, PanelAction action, Func<PanelFire, bool> isOn)
        {
            if (device?.Fire != null)
                Send(new PanelRequest { Action = action, Device = device.Id, On = !isOn(device.Fire) });
        }

        private void Send(PanelRequest request)
        {
            // A click may overtake the regular refresh, but not another click.
            if (_waiting && (_click.Action != PanelAction.Query || request.Action == PanelAction.Query))
                return;
            if (request.Action != PanelAction.Query)
                _message = "";
            _click = request;
            _sent = Time.realtimeSinceStartupAsDouble;
            _waiting = true;
            _request = _next++;
            if (ConnectionManager.Instance.IsServer)
                Accept(_epoch, _request, PowerSwitchboard.Handle(xui.playerUI.entityPlayer, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, request));
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscPanelEdit>().Setup(_epoch, _request, _pos, request));
        }

        internal static void Accept(Guid epoch, long id, PanelView view)
        {
            var window = _active;
            if (window == null || !window._waiting || epoch != _epoch || id != window._request)
                return;
            window._waiting = false;
            var before = window._view;
            window._view = view;
            // The regular refresh has no message of its own and must not wipe the last one.
            if (view.Message.Length > 0)
                window._message = view.Message;
            if (window._click.Action == PanelAction.Create)
            {
                var made = view.Groups.FirstOrDefault(g => before.Groups.All(b => b.Id != g.Id));
                if (made != null)
                {
                    if (window._name != null)
                        window._name.Text = "";
                    window._selected = made.Id;
                    window._editing = true;
                    window._devicePage = 0;
                }
            }
            if (window.Chosen == null)
            {
                window._selected = 0;
                window._editing = false;
            }
            window.Show();
        }

        private void Show()
        {
            _rows = _view.Devices.Where(d => (_kind == null || d.Kind == _kind) && (_selected == 0 || _editing || d.Group == _selected)).ToArray();
            _groupPage = Mathf.Clamp(_groupPage, 0, LastPage(_view.Groups.Length, GroupRows));
            _devicePage = Mathf.Clamp(_devicePage, 0, LastPage(_rows.Length, DeviceRows));
            RefreshBindings();
        }

        private static int LastPage(int count, int size) => Math.Max(0, (count - 1) / size);

        private PanelGroup GroupAt(int row) => _view.Groups.ElementAtOrDefault(_groupPage * GroupRows + row);

        private PanelDevice DeviceAt(int row) => _rows.ElementAtOrDefault(_devicePage * DeviceRows + row);

        private static string PageText(int page, int count, int size) => count <= size ? "" : page + 1 + " / " + (LastPage(count, size) + 1);

        private static string Say(string key) => Localization.Get("rscPanel" + key);

        private string OnCount(int group)
        {
            var parts = _view.Devices.Where(d => d.Group == group).ToArray();
            return string.Format(Say("Count"), parts.Count(d => d.On), parts.Length);
        }

        private string StateText(PanelDevice device)
        {
            bool door = device.Kind == PanelKind.Door;
            string text = device.Fire != null ? FireText(device.Fire) : !device.On ? Say(door ? "Closed" : "Off")
                : device.State == TrapState.Working ? Say(door ? "Open" : "On")
                : device.State == TrapState.Off ? Say("OffBefore") : Localization.Get("rscTrap" + device.State);
            if (device.FeedsUs)
                text += "  -  " + Say("Feeds");
            var group = _selected != 0 && !_editing ? null : _view.Groups.FirstOrDefault(g => g.Id == device.Group);
            return group == null ? text : text + "  -  " + string.Format(Say("InGroup"), group.Name);
        }

        private static string FireText(PanelFire fire)
        {
            string text = Localization.Get("rscMachine" + fire.State);
            if (fire.Item.Length > 0)
                text += "  -  " + fire.Count + " " + Localization.Get(fire.Item);
            return fire.State == MachineState.NoFuel ? text : text + "  -  " + string.Format(Localization.Get("rscMonitorFuel"), MonitorReport.Clock(fire.Fuel));
        }

        private string ButtonText(PanelDevice device) =>
            _editing ? Say(device.Group == _selected ? "Remove" : "Add") : IsSure(device.Id) ? Say("Sure")
            : device.Fire != null ? Say(device.On ? "PutOut" : "Light") : Say(device.On ? "TurnOff" : "TurnOn");

        private static string FireColor(MachineState state) =>
            state == MachineState.Off ? "160,170,180,255" : state == MachineState.Working || state == MachineState.Burning ? "88,224,104,255"
            : state == MachineState.InUse ? "255,200,64,255" : "255,90,72,255";

        private static string StateColor(PanelDevice device) =>
            device.Fire != null ? FireColor(device.Fire.State) : !device.On || device.State == TrapState.Off ? "160,170,180,255" : device.State == TrapState.Working ? "88,224,104,255"
            : device.State == TrapState.Armed ? "255,200,64,255" : "255,90,72,255";

        private string Hint() =>
            !_view.Ready ? "" : _view.Devices.Length == 0 ? Say(_view.Alerters == 0 ? "NoAlerter" : "NoDevices")
            : _selected != 0 && _rows.Length == 0 && _kind == null ? Say("EmptyGroup") : "";

        public override bool GetBindingValueInternal(ref string value, string name)
        {
            var group = Chosen;
            switch (name)
            {
                case "ready": value = _view.Ready.ToString(); return true;
                case "message": value = _message.Length > 0 ? _message : _view.Left > 0 ? string.Format(Say("Left"), _view.Left) : ""; return true;
                case "hint": value = Hint(); return true;
                case "title": value = group == null ? Say("All") : _editing ? string.Format(Say("Editing"), group.Name) : group.Name; return true;
                case "count": value = group == null ? string.Format(Say("Count"), _view.Devices.Count(d => d.On), _view.Devices.Length) : OnCount(group.Id); return true;
                case "time": value = !_view.Ready ? "" : Say(_view.Night ? "Night" : "Day"); return true;
                case "grouped": value = (group != null).ToString(); return true;
                case "listing": value = (_selected == 0 && _view.Devices.Length > 0).ToString(); return true;
                case "notall": value = (_selected != 0).ToString(); return true;
                case "kindText": value = Say(_kind == null ? "KindAll" : "Kind" + _kind); return true;
                case "modeText": value = Say("Mode" + (group?.Mode ?? GroupMode.Hand)); return true;
                case "editText": value = Say(_editing ? "Done" : "Edit"); return true;
                case "deleteText": value = Say(IsSure("group" + _selected) ? "Sure" : "Delete"); return true;
                case "groupPaged": value = (_view.Groups.Length > GroupRows).ToString(); return true;
                case "groupPage": value = PageText(_groupPage, _view.Groups.Length, GroupRows); return true;
                case "devicePaged": value = (_rows.Length > DeviceRows).ToString(); return true;
                case "devicePage": value = PageText(_devicePage, _rows.Length, DeviceRows); return true;
            }
            // groupText0 to groupText7, deviceName0 to deviceName8, and so on
            if (name.Length > 1 && char.IsDigit(name[name.Length - 1]))
            {
                int row = name[name.Length - 1] - '0';
                string part = name.Substring(0, name.Length - 1);
                if (part.StartsWith("group"))
                {
                    var shown = GroupAt(row);
                    switch (part)
                    {
                        case "groupText": value = shown == null ? "" : shown.Name + "   " + OnCount(shown.Id); return true;
                        case "groupShown": value = (shown != null).ToString(); return true;
                        // The current one's button is greyed out.
                        case "groupOther": value = (shown != null && shown.Id != _selected).ToString(); return true;
                    }
                }
                var device = DeviceAt(row);
                var block = device == null ? null : Block.GetBlockByName(device.Block);
                switch (part)
                {
                    case "deviceShown": value = (device != null).ToString(); return true;
                    case "deviceName": value = device == null ? "" : Localization.Get(device.Block) + "   " + TrapText.Way(device.X, device.Z, _pos); return true;
                    case "devicePlain": value = (device?.Fire == null || _editing).ToString(); return true;
                    case "deviceFire": value = (device?.Fire != null && !_editing).ToString(); return true;
                    case "deviceMelts": value = (device?.Fire?.CanSmelt == true && !_editing).ToString(); return true;
                    case "deviceSmelt": value = Say(device?.Fire?.Smelts == true ? "SmeltingOn" : "SmeltingOff"); return true;
                    case "deviceAuto": value = Say(device?.Fire?.AutoOff == true ? "AutoOffOn" : "AutoOffOff"); return true;
                    case "deviceState": value = device == null ? "" : StateText(device); return true;
                    case "deviceColor": value = device == null ? "255,255,255,255" : StateColor(device); return true;
                    case "deviceButton": value = device == null ? "" : ButtonText(device); return true;
                    case "deviceIcon": value = block?.GetIconName() ?? ""; return true;
                    case "deviceTint":
                        Color32 tint = block == null ? Color.white : block.CustomIconTint;
                        value = tint.r + "," + tint.g + "," + tint.b + "," + tint.a;
                        return true;
                }
            }
            return base.GetBindingValueInternal(ref value, name);
        }

        private void Button(string id, Action run)
        {
            if (GetChildById(id) is XUiC_SimpleButton button)
                button.OnPressed += (sender, mouse) => run();
        }
    }
}
