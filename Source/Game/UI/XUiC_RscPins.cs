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
    /// Chooses what a monitor's page of pinned items shows. The upper icons are pinned, the lower ones can be. Finding
    /// items needs no host: every game knows all kinds of items, and a pinned kind tells nothing about stock.
    /// </summary>
    [Preserve]
    public class XUiC_RscPins : XUiController
    {
        private const string GroupName = "rscPins";
        /// <summary>How long the window trusts its own click before it believes the host's list again.</summary>
        private const float SecondsToTrust = 4;
        private static Vector3i _pendingPos;
        private XUiC_RscCell[] _pinCells = new XUiC_RscCell[0], _findCells = new XUiC_RscCell[0];
        private XUiC_TextInput _search;
        private Vector3i _pos;
        private string[] _pins = new string[0];
        private List<ItemClass> _found = new List<ItemClass>();
        private int _start;
        private float _trustUntil, _next;

        /// <summary>Opens the window for one monitor.</summary>
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pendingPos = pos;
            LocalPlayerUI.GetUIForPlayer(player).windowManager.Open(GroupName, true);
        }

        public override void Init()
        {
            base.Init();
            _pinCells = Cells("pinGrid", index => Change(index < _pins.Length ? _pins[index] : null, false));
            _findCells = Cells("findGrid", index => Change(_start + index < _found.Count ? _found[_start + index].GetItemName() : null, true));
            _search = GetChildById("pinSearch") as XUiC_TextInput;
            if (_search != null)
                _search.OnChangeHandler += (sender, text, fromCode) => Find();
            Button("findPrev", () => Page(-1));
            Button("findNext", () => Page(1));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _pos = _pendingPos;
            _trustUntil = 0;
            _pins = PinsAtHost();
            if (_search != null)
                _search.Text = "";
            Find();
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
            var pins = PinsAtHost();
            if (Time.realtimeSinceStartup < _trustUntil || pins.SequenceEqual(_pins))
                return;
            _pins = pins; // another player changed it
            Show();
        }

        private string[] PinsAtHost() => MonitorFeed.Get(_pos)?.Pinned.Select(p => p.Name).ToArray() ?? new string[0];

        private void Change(string name, bool pinned)
        {
            if (name == null)
                return;
            _pins = MonitorPins.Change(_pins, name, pinned);
            _trustUntil = Time.realtimeSinceStartup + SecondsToTrust;
            if (ConnectionManager.Instance.IsServer)
                MonitorService.Pin(xui.playerUI.entityPlayer, _pos, name, pinned);
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscMonitorPin>().Setup(_pos, name, pinned));
            Show();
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

        private void Show()
        {
            for (int i = 0; i < _pinCells.Length; i++)
                Fill(_pinCells[i], i < _pins.Length ? ItemClass.GetItemClass(_pins[i]) : null, false);
            for (int i = 0; i < _findCells.Length; i++)
            {
                var item = _start + i < _found.Count ? _found[_start + i] : null;
                Fill(_findCells[i], item, item != null && _pins.Contains(item.GetItemName()));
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
                case "pinCount": value = string.Format(Localization.Get("rscPinsCount"), _pins.Length, MonitorPins.Max); return true;
                case "findTitle": value = Localization.Get(string.IsNullOrWhiteSpace(_search?.Text) ? "rscPinsKnown" : "rscPinsFound"); return true;
                case "findPage": value = _found.Count == 0 ? Localization.Get("rscPinsNone")
                    : _start + 1 + "-" + Math.Min(_start + _findCells.Length, _found.Count) + " / " + _found.Count; return true;
                case "findPaged": value = (_found.Count > _findCells.Length).ToString(); return true;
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
