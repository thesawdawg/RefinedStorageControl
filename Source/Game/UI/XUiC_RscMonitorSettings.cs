using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The settings of one monitor: its page, whether it is part of a large screen, which camera it shows, and what its
    /// page of pinned items shows. The upper icons are pinned, the lower ones can be. Finding items needs no host: every game knows all kinds
    /// of items, and a pinned kind tells nothing about stock.
    /// </summary>
    [Preserve]
    public class XUiC_RscMonitorSettings : XUiController
    {
        private const string GroupName = "rscMonitorSettings";
        /// <summary>How long the window trusts its own click before it believes the host's list again.</summary>
        private const float SecondsToTrust = 4;
        private static Vector3i _pendingPos;
        private XUiC_RscCell[] _pinCells = new XUiC_RscCell[0], _findCells = new XUiC_RscCell[0];
        private readonly Dictionary<MonitorPage, XUiC_SimpleButton> _pages = new Dictionary<MonitorPage, XUiC_SimpleButton>();
        private XUiC_SimpleButton _join, _split, _cameraPrev, _cameraNext, _cameraCycle;
        private XUiC_TextInput _search;
        private Vector3i _pos;
        private MonitorSetup _setup = MonitorSetup.Default;
        private MonitorCamera[] _cameras = new MonitorCamera[0];
        private List<ItemClass> _found = new List<ItemClass>();
        private int _start;
        private float _trustUntil, _next;
        private string _screen = "", _camera = "";

        /// <summary>Opens the window for one monitor.</summary>
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pendingPos = pos;
            LocalPlayerUI.GetUIForPlayer(player).windowManager.Open(GroupName, true);
        }

        public override void Init()
        {
            base.Init();
            _pinCells = Cells("pinGrid", index => Change(index < _setup.Pins.Count ? _setup.Pins[index] : null, false));
            _findCells = Cells("findGrid", index => Change(_start + index < _found.Count ? _found[_start + index].GetItemName() : null, true));
            _search = GetChildById("pinSearch") as XUiC_TextInput;
            if (_search != null)
                _search.OnChangeHandler += (sender, text, fromCode) => Find();
            Button("findPrev", () => Page(-1));
            Button("findNext", () => Page(1));
            foreach (MonitorPage page in Enum.GetValues(typeof(MonitorPage)))
                if (Button("page" + page, () => Blocks.MonitorWall.Show(_pos, page)) is XUiC_SimpleButton button)
                    _pages[page] = button;
            _join = Button("btnJoin", () => Blocks.MonitorWall.Join(_pos));
            _split = Button("btnSplit", () => Blocks.MonitorWall.Split(_pos));
            _cameraPrev = Button("cameraPrev", () => StepCamera(-1));
            _cameraNext = Button("cameraNext", () => StepCamera(1));
            _cameraCycle = Button("cameraCycle", () => Choose(_setup.Camera, !_setup.Cycles));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _pos = _pendingPos;
            _trustUntil = 0;
            _setup = SetupAtHost();
            if (_search != null)
                _search.Text = "";
            Find();
            ShowScreen();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (!IsOpen || Time.realtimeSinceStartup < _next)
                return;
            _next = Time.realtimeSinceStartup + 0.5f;
            if (!(GameManager.Instance.World.GetBlock(_pos).Block is Blocks.BlockRscMonitor))
            {
                xui.playerUI.windowManager.Close(GroupName);
                return;
            }
            ShowScreen();
            var setup = SetupAtHost();
            if (Time.realtimeSinceStartup < _trustUntil || setup.Equals(_setup))
                return;
            _setup = setup; // another player changed it
            Show();
        }

        private MonitorSetup SetupAtHost() => MonitorFeed.Get(_pos) is MonitorReport report
            ? new MonitorSetup(report.Pinned.Select(p => p.Name).ToArray(), report.Camera, report.CameraCycles) : MonitorSetup.Default;

        private void Change(string name, bool pinned)
        {
            if (name == null)
                return;
            _setup = _setup.WithPin(name, pinned);
            _trustUntil = Time.realtimeSinceStartup + SecondsToTrust;
            if (ConnectionManager.Instance.IsServer)
                MonitorService.Pin(xui.playerUI.entityPlayer, _pos, name, pinned);
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscMonitorPin>().Setup(_pos, name, pinned));
            Show();
        }

        private void StepCamera(int step)
        {
            if (_cameras.Length == 0)
                return;
            int shown = Math.Max(0, Array.FindIndex(_cameras, c => c.Position == _setup.Camera));
            Choose(_cameras[(shown + step + _cameras.Length) % _cameras.Length].Position, false);
        }

        private void Choose(long camera, bool cycles)
        {
            _setup = _setup.WithCamera(camera, cycles);
            _trustUntil = Time.realtimeSinceStartup + SecondsToTrust;
            if (ConnectionManager.Instance.IsServer)
                MonitorService.ChooseCamera(xui.playerUI.entityPlayer, _pos, camera, cycles);
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscMonitorCamera>().Setup(_pos, camera, cycles));
            Blocks.MonitorWall.Show(_pos, MonitorPage.Camera); // whoever picks a camera wants to see it
        }

        // Without a search it offers what the monitor knows of, because that is what players mostly want to see.
        private void Find()
        {
            string text = _search?.Text?.Trim() ?? "";
            _start = 0;
            _found = new List<ItemClass>();
            if (text.Length > 0)
                ItemClass.GetItemsAndBlocks(_found, _nameFilter: text, _sortBySortOrder: true);
            else if (MonitorFeed.Get(_pos) is MonitorReport report)
                _found = report.Top.Concat(report.Changes).Select(l => l.Name).Concat(report.Low.Select(l => l.Name)).Distinct()
                    .Select(n => ItemClass.GetItemClass(n)).Where(i => i != null).ToList();
            Show();
        }

        private void Page(int step)
        {
            int start = _start + step * _findCells.Length;
            if (start < 0 || start >= _found.Count)
                return;
            _start = start;
            Show();
        }

        // The page and the joined monitors are part of the blocks, which other players can change too.
        private void ShowScreen()
        {
            var shown = Blocks.MonitorWall.PageOf(_pos);
            foreach (var page in _pages)
                page.Value.Button.Selected = page.Key == shown;
            var group = Blocks.MonitorWall.GroupOf(_pos);
            bool canJoin = Blocks.MonitorWall.CanJoin(_pos);
            if (_join != null)
                _join.Enabled = canJoin;
            if (_split != null)
                _split.Enabled = group.Joined;
            _screen = group.Joined ? string.Format(Localization.Get("rscMonitorJoined"), group.Width, group.Height)
                : Localization.Get(canJoin ? "rscMonitorCanJoin" : "rscMonitorAlone");
            _cameras = MonitorFeed.Get(group)?.Cameras ?? new MonitorCamera[0];
            foreach (var button in new[] { _cameraPrev, _cameraNext, _cameraCycle })
                if (button != null)
                    button.Enabled = _cameras.Length > 1;
            if (_cameraCycle != null)
                _cameraCycle.Button.Selected = _setup.Cycles;
            _camera = CameraText();
            RefreshBindings();
        }

        private string CameraText()
        {
            if (_cameras.Length == 0)
                return Localization.Get("rscMonitorCameraNone");
            if (_setup.Cycles)
                return string.Format(Localization.Get("rscMonitorCameraAll"), _cameras.Length, MonitorReport.SecondsPerCamera);
            int index = Math.Max(0, Array.FindIndex(_cameras, c => c.Position == _setup.Camera));
            string name = _cameras[index].Name;
            return name.Length > 0 ? name : string.Format(Localization.Get("rscMonitorCameraNumber"), index + 1);
        }

        private void Show()
        {
            for (int i = 0; i < _pinCells.Length; i++)
                Fill(_pinCells[i], i < _setup.Pins.Count ? ItemClass.GetItemClass(_setup.Pins[i]) : null, false);
            for (int i = 0; i < _findCells.Length; i++)
            {
                var item = _start + i < _found.Count ? _found[_start + i] : null;
                Fill(_findCells[i], item, item != null && _setup.Pins.Contains(item.GetItemName()));
            }
            RefreshBindings();
        }

        private static void Fill(XUiC_RscCell cell, ItemClass item, bool marked) =>
            cell.Set(item == null ? null : new ItemValue(item.Id), 0, false, selected: marked);

        private XUiC_RscCell[] Cells(string grid, Action<int> click)
        {
            var cells = GetChildById(grid)?.GetChildrenByType<XUiC_RscCell>() ?? new XUiC_RscCell[0];
            for (int i = 0; i < cells.Length; i++)
            {
                int index = i;
                cells[i].KindOnly = true;
                cells[i].Clicked += (cell, button) => click(index);
            }
            return cells;
        }

        public override bool GetBindingValueInternal(ref string value, string name)
        {
            switch (name)
            {
                case "screen": value = _screen; return true;
                case "camera": value = _camera; return true;
                case "pinCount": value = string.Format(Localization.Get("rscPinsCount"), _setup.Pins.Count, MonitorSetup.MaxPins); return true;
                case "findTitle": value = Localization.Get(string.IsNullOrWhiteSpace(_search?.Text) ? "rscPinsKnown" : "rscPinsFound"); return true;
                case "findPage": value = _found.Count == 0 ? Localization.Get("rscPinsNone")
                    : _start + 1 + "-" + Math.Min(_start + _findCells.Length, _found.Count) + " / " + _found.Count; return true;
                case "findPaged": value = (_found.Count > _findCells.Length).ToString(); return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }

        private XUiC_SimpleButton Button(string id, Action run)
        {
            var button = GetChildById(id) as XUiC_SimpleButton;
            if (button != null)
                button.OnPressed += (sender, mouse) =>
                {
                    run();
                    ShowScreen();
                };
            return button;
        }
    }
}
