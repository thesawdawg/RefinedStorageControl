using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Logistics;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The dock window: Send, Receive and Setup tabs made of clickable text rows. It shows what the host
    /// answers and keeps no cargo state of its own.
    /// </summary>
    [Preserve]
    public class XUiC_RscDock : XUiController
    {
        private const string GroupName = "rscDock";
        private const double RefreshSeconds = 1.5, TimeoutSeconds = 5;
        private static readonly string[] ListNames = { "stock", "bay", "buffer", "route", "source", "person", "saved" };
        private static readonly string[] Tabs = { "send", "receive", "setup" };
        private static XUiC_RscDock _active;
        private static Vector3i _pendingPos;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;
        private readonly int[] _starts = new int[DockRequest.Lists];
        private DockView _view = new DockView();
        private XUiC_TextInput _search, _amount, _name;
        private Vector3i _pos;
        private long _request;
        private bool _waiting;
        private double _sent;
        private string _tab, _message;
        private Guid _route;
        private readonly ChosenButtons _chosen = new ChosenButtons();

        protected EntityPlayerLocal Player => xui.playerUI.entityPlayer;

        protected DockView View => _view;
        protected Vector3i Pos => _pos;

        internal static void ResetSession()
        {
            _active = null;
            _epoch = Guid.NewGuid();
            _next = 1;
        }

        public static void Open(EntityPlayerLocal player, Vector3i pos) => Open(player, pos, GroupName);

        protected static void Open(EntityPlayerLocal player, Vector3i pos, string group)
        {
            _pendingPos = pos;
            var windows = LocalPlayerUI.GetUIForPlayer(player).windowManager;
            windows.Close(group); // an open window would keep showing its own dock
            windows.Open(group, true);
        }

        /// <summary>Switches the open window's tab, for screenshots from the console.</summary>
        internal static void SelectTab(string tab) => _active?.Select(tab);

        public override void Init()
        {
            base.Init();
            _search = GetChildById("dockSearch") as XUiC_TextInput;
            _amount = GetChildById("dockAmount") as XUiC_TextInput;
            _name = GetChildById("dockName") as XUiC_TextInput;
            if (_search != null)
                _search.OnChangeHandler += (s, text, fromCode) => _starts[(int)DockList.Stock] = 0;
            if (_amount != null)
                _amount.OnChangeHandler += (s, text, fromCode) => RefreshBindings();
            foreach (string tab in Tabs)
            {
                Button("tab_" + tab, () => Select(tab));
                _chosen.Add(this, "tab_" + tab, () => _tab == tab);
            }
            for (int list = 0; list < ListNames.Length; list++)
            {
                var kind = (DockList)list;
                for (int i = 0; i < _view[kind].Size; i++)
                {
                    int row = i;
                    Button(ListNames[list] + i, () => Click(kind, row));
                    if (kind == DockList.Routes)
                        _chosen.Add(this, ListNames[list] + i, () => Row(kind, row) is DockRow route && IsChosen(route));
                }
                Button(ListNames[list] + "Prev", () => Page(kind, -1));
                Button(ListNames[list] + "Next", () => Page(kind, 1));
            }
            Button("unloadAll", () => Send(new DockRequest { Action = DockAction.UnloadAll }));
            Button("launch", () => Send(new DockRequest { Action = DockAction.Send, Id = _route }));
            Button("cancelFlight", () => Send(new DockRequest { Action = DockAction.Cancel, Id = _view.Shipment }));
            Button("recallFlight", () => Send(new DockRequest { Action = DockAction.Recall, Id = _view.Shipment }));
            Button("recover", () => Send(new DockRequest { Action = DockAction.Recover }));
            Button("rename", () => Send(new DockRequest { Action = DockAction.Rename, Text = _name?.Text ?? "" }));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _active = this;
            _pos = _pendingPos;
            _view = new DockView();
            _message = "";
            _waiting = false;
            _route = Guid.Empty;
            Array.Clear(_starts, 0, _starts.Length);
            foreach (var input in new[] { _search, _amount, _name })
                if (input != null)
                    input.Text = "";
            Select(Tabs[0]);
            Send(new DockRequest());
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
            _chosen.Refresh();
            // After a lost answer only the harmless query is repeated, never the click itself.
            double age = Time.realtimeSinceStartupAsDouble - _sent;
            if (!IsOpen || age < (_waiting ? TimeoutSeconds : RefreshSeconds))
                return;
            _waiting = false;
            Send(new DockRequest());
        }

        private void Select(string tab)
        {
            _tab = tab;
            RefreshBindings();
        }

        private void Page(DockList list, int delta)
        {
            var page = _view[list];
            int start = page.Start + delta * page.Size;
            if (start < 0 || start >= page.Total)
                return;
            _starts[(int)list] = start;
            Send(new DockRequest());
        }

        private void Click(DockList list, int index)
        {
            var row = Row(list, index);
            if (row == null)
                return;
            if (list == DockList.Routes)
            {
                ClickRoute(row);
                return;
            }
            var request = ForRow(list, row);
            if (list == DockList.Stock && !string.IsNullOrWhiteSpace(_amount?.Text) && !int.TryParse(_amount.Text, out request.Count))
            {
                _message = "Enter a whole number, or leave the amount empty for one stack.";
                RefreshBindings();
                return;
            }
            Send(request);
        }

        /// <summary>Selects a destination; Launch then sends to it.</summary>
        protected virtual void ClickRoute(DockRow row)
        {
            _route = row.Marked && row.Id != _route ? row.Id : Guid.Empty;
            RefreshBindings();
        }

        /// <summary>Returns the action that clicking a row stands for. Also used by the console command.</summary>
        internal static DockRequest ForRow(DockList list, DockRow row, bool beacon = false)
        {
            var q = new DockRequest { Id = row.Id, Item = row.Item, Slot = row.Slot };
            switch (list)
            {
                case DockList.Stock: q.Action = DockAction.Load; break;
                case DockList.Bay: q.Action = DockAction.Unload; break;
                case DockList.Buffer: q.Action = DockAction.Drop; break;
                case DockList.Routes: q.Action = beacon ? DockAction.Choose : DockAction.Send; break;
                case DockList.Sources: q.Action = row.Marked ? DockAction.Revoke : DockAction.Approve; break;
                case DockList.People: q.Action = DockAction.SetOperator; q.Text = row.Text; q.Slot = row.Marked ? 0 : 1; break;
                case DockList.Saved: q.Action = DockAction.LoadList; break;
            }
            return q;
        }

        protected void Send(DockRequest request)
        {
            if (_waiting)
                return;
            try
            {
                bool host = ConnectionManager.Instance.IsServer;
                var world = host ? DiskFile.Store?.WorldId ?? Guid.Empty : ClientEvidenceFile.WorldId;
                if (world == Guid.Empty)
                    throw new InvalidOperationException("Waiting for the host's world.");
                _starts.CopyTo(request.Starts, 0);
                request.Search = _search?.Text ?? "";
                if (request.Action != DockAction.Query)
                    _message = "";
                _sent = Time.realtimeSinceStartupAsDouble;
                _waiting = true;
                _request = _next++;
                if (host)
                    Accept(_epoch, _request, DockEditorService.Handle(Player, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, world, DockRequest.Read(request.Encode())));
                else
                    ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscDockEdit>().Setup(world, _epoch, _request, _pos, request));
            }
            catch (Exception e)
            {
                _waiting = false;
                _message = e.Message;
                RefreshBindings();
            }
        }

        internal static void Accept(Guid epoch, long id, DockView view)
        {
            var window = _active;
            if (window == null || !window._waiting || epoch != _epoch || id != window._request)
                return;
            window._waiting = false;
            window._view = view;
            // The regular refresh has no message of its own and must not wipe the last one.
            if (view.Message.Length > 0)
                window._message = view.Message;
            if (view[DockList.Routes].Rows.All(r => r.Id != window._route) && view[DockList.Routes].Total <= view[DockList.Routes].Size)
                window._route = Guid.Empty;
            window.RefreshBindings();
        }

        private DockRow Row(DockList list, int index)
        {
            var rows = _view[list].Rows;
            return index < rows.Length ? rows[index] : null;
        }

        // A dock out of range cannot be chosen, so it gets no box to tick.
        protected virtual string RouteText(DockRow row) => (!row.Marked ? "" : IsChosen(row) ? "[x] " : "[ ] ") + TwoLines(row);

        /// <summary>Whether a destination is the one that the drone would fly to.</summary>
        protected virtual bool IsChosen(DockRow row) => row.Marked && row.Id == _route;

        /// <summary>Returns a destination's name with its trip below, so neither has to wrap.</summary>
        protected static string TwoLines(DockRow row) => row.Label + "\n" + row.Text;

        private string RowText(DockList list, DockRow row)
        {
            if (row == null)
                return "";
            switch (list)
            {
                case DockList.Routes: return RouteText(row);
                case DockList.Sources:
                case DockList.People: return (row.Marked ? "[x] " : "[ ] ") + row.Label;
                case DockList.Stock: return StockText(row);
                default: return row.Label;
            }
        }

        /// <summary>Returns a storage row's text. With an amount entered it says how many a click takes.</summary>
        private string StockText(DockRow row) =>
            int.TryParse(_amount?.Text, out int amount) && amount > 0 ? Math.Min(amount, row.Slot) + " of " + row.Label : row.Label;

        public override bool GetBindingValueInternal(ref string value, string name)
        {
            if (TryList(name, out var list, out string rest))
            {
                var page = _view[list];
                if (rest == "Page")
                    value = page.Total == 0 ? "" : page.Start + 1 + "-" + (page.Start + page.Rows.Length) + " of " + page.Total;
                else if (rest == "Paged")
                    value = (page.Total > page.Size).ToString();
                else if (rest.StartsWith("Text") && int.TryParse(rest.Substring(4), out int text))
                    value = RowText(list, Row(list, text));
                else if (rest.StartsWith("On") && int.TryParse(rest.Substring(2), out int on))
                    value = (Row(list, on) != null).ToString();
                else
                    return base.GetBindingValueInternal(ref value, name);
                return true;
            }
            bool open = _view.Available;
            switch (name)
            {
                case "dockTitle": value = _view.Name; return true;
                case "dockStatus": value = _view.Status; return true;
                case "dockMessage": value = _message ?? ""; return true;
                case "showTabs": value = open.ToString(); return true;
                case "showSend": value = (open && _tab == "send" && _view.CanSend && _view.OnNetwork).ToString(); return true;
                case "showNoSend": value = (open && _tab == "send" && !(_view.CanSend && _view.OnNetwork)).ToString(); return true;
                case "showReceive": value = (open && _tab == "receive").ToString(); return true;
                case "showSetup": value = (open && _tab == "setup" && _view.CanConfigure).ToString(); return true;
                case "showNoSetup": value = (open && _tab == "setup" && !_view.CanConfigure).ToString(); return true;
                case "courierText": value = _view.Courier; return true;
                case "incomingText": value = _view.Incoming; return true;
                case "historyText": value = _view.History; return true;
                case "canLaunch": value = (_route != Guid.Empty && _view.Shipment == Guid.Empty && _view[DockList.Bay].Total > 0).ToString(); return true;
                case "canCancel": value = _view.CanCancel.ToString(); return true;
                case "canRecall": value = _view.CanRecall.ToString(); return true;
                case "canRecover": value = (_view.Recoverable > 0 && _view.CanConfigure).ToString(); return true;
                case "recoverText": value = _view.Recoverable > 0 ? string.Format(Localization.Get("rscDockRecoverHint"), _view.Recoverable) : ""; return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }

        private static bool TryList(string name, out DockList list, out string rest)
        {
            for (int i = 0; i < ListNames.Length; i++)
                if (name.StartsWith(ListNames[i]))
                {
                    list = (DockList)i;
                    rest = name.Substring(ListNames[i].Length);
                    return true;
                }
            list = default;
            rest = null;
            return false;
        }

        protected void Button(string id, Action run)
        {
            var child = GetChildById(id);
            if (child is XUiC_SimpleButton button)
                button.OnPressed += (sender, mouse) => run();
            else if (child != null)
                child.OnPress += (sender, mouse) => run();
        }
    }
}
