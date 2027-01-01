using System;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Supply;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscSupply : XUiController
    {
        private static XUiC_RscSupply _active;
        private static Vector3i _pending;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;
        private static SupplyEditorContext _host = new SupplyEditorContext();
        private Guid _world, _window, _ticket;
        private long _request;
        private Vector3i _pos;
        private bool _waiting;
        private double _sent, _refresh;
        private int _line = -1, _navigateLine = -1, _memberStart;
        private string _stockLabel = "", _status = "", _custodyStatus = "";
        private SupplyView _view = new SupplyView();
        private SupplyEditRequest _command;
        private XUiC_TextInput _title, _person, _target, _count;
        private XUiC_TextInput _stockSearch;
        private readonly ChosenButtons _chosen = new ChosenButtons();
        private Stamp _titleEdit, _personEdit, _targetEdit, _countEdit, _stockPick, _linePick;
        private EntityPlayerLocal Player => xui.playerUI.entityPlayer;
        private bool Member => _view.Available && _view.BoardExists && _view.Member;
        // Each text field keeps the revisions and selection visible when typing began.
        // Refresh must not silently rebase an edit onto newer board/project contents.
        private sealed class Stamp
        {
            internal Guid Controller, Request, Ticket;
            internal long BoardRevision, RequestRevision;
            internal int Line;
        }
        private Stamp Capture() => new Stamp { Controller = _view.Controller, BoardRevision = _view.BoardRevision,
            Request = _view.Request, RequestRevision = _view.RequestRevision, Ticket = _ticket, Line = _line };
        internal static void ResetSession() { _active = null; _epoch = Guid.NewGuid(); _next = 1; _host = new SupplyEditorContext(); }
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        { _pending = pos; var wm = LocalPlayerUI.GetUIForPlayer(player).windowManager; wm.Close("rscTerminal"); wm.Open("rscSupply", true); }
        public override void Init()
        {
            base.Init(); _title = GetChildById("supplyTitle") as XUiC_TextInput; _person = GetChildById("supplyPerson") as XUiC_TextInput;
            _target = GetChildById("supplyTarget") as XUiC_TextInput; _count = GetChildById("supplyCount") as XUiC_TextInput;
            if (_title != null) _title.OnChangeHandler += (s, t, code) => { if (!code && _titleEdit == null) _titleEdit = Capture(); };
            if (_person != null) _person.OnChangeHandler += (s, t, code) => { if (!code && _personEdit == null) _personEdit = Capture(); };
            if (_target != null) _target.OnChangeHandler += (s, t, code) => { if (!code && _targetEdit == null) _targetEdit = _stockPick ?? Capture(); };
            if (_count != null) _count.OnChangeHandler += (s, t, code) => { if (!code && _countEdit == null) _countEdit = _linePick ?? Capture(); };
            for (int i = 0; i < SupplyView.PageSize; i++)
            {
                int row = i;
                Button("project" + i, () => PickRequest(row)); Button("stock" + i, () => PickStock(row)); Button("line" + i, () => PickLine(row));
                _chosen.Add(this, "project" + i, () => Member && row < _view.Requests.Length && _view.Requests[row].Id == _view.Request);
                _chosen.Add(this, "stock" + i, () => Member && row < _view.Stock.Length && _view.Stock[row].Ticket == _ticket);
                _chosen.Add(this, "line" + i, () => Member && row < _view.Lines.Length && _view.Lines[row].Index == _line);
            }
            Button("createBoard", () => Send(SupplyAction.CreateBoard));
            Button("allow", () => Send(SupplyAction.SetMember, allow: true)); Button("revoke", () => Send(SupplyAction.SetMember));
            Button("createRequest", () => Send(SupplyAction.CreateRequest)); Button("cancelRequest", () => Send(SupplyAction.Cancel));
            Button("addLine", () => Send(SupplyAction.AddLine)); Button("contribute", () => Send(SupplyAction.Prepare));
            Button("projectPrev", () => Page(0, -1)); Button("projectNext", () => Page(0, 1));
            Button("stockPrev", () => Page(1, -1)); Button("stockNext", () => Page(1, 1));
            Button("linePrev", () => Page(2, -1)); Button("lineNext", () => Page(2, 1));
            Button("selectedPrev", () => NavigateLine(-1)); Button("selectedNext", () => NavigateLine(1));
            Button("memberPrev", () => MemberPage(-1)); Button("memberNext", () => MemberPage(1));
            Button("refresh", () => Send(SupplyAction.Query));
            _stockSearch = GetChildById("supplySearch") as XUiC_TextInput;
            Button("search", () => { _view.StockStart = 0; Send(SupplyAction.Query); });
            Button("back", () => { xui.playerUI.windowManager.Close("rscSupply"); XUiC_RscTerminal.Open(Player, _pos); });
        }
        public override void OnOpen()
        {
            base.OnOpen(); _active = this; _pos = _pending; _window = Guid.NewGuid(); _waiting = false; _command = null;
            _view = new SupplyView(); _status = ""; _memberStart = 0; ClearSelections();
            if (_title != null) _title.Text = ""; if (_person != null) _person.Text = "";
            if (_stockSearch != null) _stockSearch.Text = "";
            _titleEdit = _personEdit = null; Send(SupplyAction.Query);
        }
        public override void OnClose()
        { if (_active == this) { Send(SupplyAction.Close, closing: true); _active = null; } _window = Guid.Empty; _waiting = false; _command = null; base.OnClose(); }
        public override void Update(float dt)
        {
            base.Update(dt); _chosen.Refresh();
            if (IsOpen) { string status = CustodyStatus(); if (status != _custodyStatus) { _custodyStatus = status; RefreshBindings(); } }
            // A timed-out command is superseded by a fresh query. NEVER resend Prepare
            // or any metadata mutation, even if the original response was lost.
            double now = Time.realtimeSinceStartupAsDouble;
            if (IsOpen && (_waiting ? now - _sent >= 5 : now >= _refresh)) Send(SupplyAction.Query);
        }
        private void ClearSelections()
        {
            _ticket = Guid.Empty; _line = _navigateLine = -1; _stockLabel = ""; _stockPick = _linePick = _targetEdit = _countEdit = null;
            if (_target != null) _target.Text = "1"; if (_count != null) _count.Text = "1";
        }
        private void PickRequest(int row)
        {
            if (_waiting || !Member || row >= _view.Requests.Length) return;
            var r = _view.Requests[row]; ClearSelections();
            Send(SupplyAction.SelectRequest, selection: new Stamp { Controller = _view.Controller, BoardRevision = _view.BoardRevision, Request = r.Id, RequestRevision = r.Revision, Line = -1 });
        }
        private void PickStock(int row)
        {
            if (_waiting || !Member || row >= _view.Stock.Length) return;
            _ticket = _view.Stock[row].Ticket; _stockLabel = _view.Stock[row].Label; _stockPick = Capture(); _targetEdit = null;
            if (_target != null) _target.Text = "1"; RefreshBindings();
        }
        private void PickLine(int row)
        {
            if (_waiting || !Member || row >= _view.Lines.Length) return;
            _line = _view.Lines[row].Index; _navigateLine = -1; _linePick = Capture(); _countEdit = null;
            if (_count != null) _count.Text = "1"; RefreshBindings();
        }
        private void NavigateLine(int delta)
        {
            if (_waiting || !Member || _view.TotalLines == 0) return;
            int next = Math.Max(0, Math.Min(_view.TotalLines - 1, _line < 0 ? 0 : _line + delta));
            var row = Array.FindIndex(_view.Lines, l => l.Index == next);
            if (row >= 0) { PickLine(row); return; }
            // Navigation selects only after the next page has actually arrived.
            _navigateLine = next; _view.LineStart = next / SupplyView.PageSize * SupplyView.PageSize; Send(SupplyAction.Query);
        }
        private static int Positive(XUiC_TextInput input, string label)
        {
            string text = input?.Text;
            if (string.IsNullOrWhiteSpace(text)) return 1;
            if (!int.TryParse(text, out int n) || n < 1) throw new InvalidOperationException("Enter a positive whole " + label + ".");
            return n;
        }
        private void Send(SupplyAction action, bool allow = false, bool closing = false, Stamp selection = null)
        {
            if (_waiting && !closing && (action != SupplyAction.Query || Time.realtimeSinceStartupAsDouble - _sent < 5)) return;
            _refresh = Time.realtimeSinceStartupAsDouble + 3;
            try
            {
                _world = ConnectionManager.Instance.IsServer ? DiskFile.Store?.WorldId ?? Guid.Empty : ClientEvidenceFile.WorldId;
                if (_world == Guid.Empty) throw new InvalidOperationException("Waiting for world identity. Refresh shortly.");
                if (_next == long.MaxValue) throw new InvalidOperationException("Reconnect before further supply edits.");
                if (!closing && action != SupplyAction.Query && action != SupplyAction.CreateBoard && !Member) throw new InvalidOperationException("Access denied.");
                if (action == SupplyAction.SetMember && !_view.Owner) throw new InvalidOperationException("Access denied.");
                if (action == SupplyAction.Prepare && !ConnectionManager.Instance.IsServer && ClientSession.Pending > 0)
                    throw new InvalidOperationException("Wait for pending inventory custody before contributing again.");
                Stamp stamp = selection ?? (action == SupplyAction.SetMember ? _personEdit : action == SupplyAction.CreateRequest ? _titleEdit
                    : action == SupplyAction.AddLine ? _targetEdit ?? _stockPick : action == SupplyAction.Prepare ? _countEdit ?? _linePick : null) ?? Capture();
                var q = new SupplyEditRequest { Action = action, Controller = stamp.Controller, BoardRevision = stamp.BoardRevision,
                    Request = stamp.Request, RequestRevision = stamp.RequestRevision, RequestStart = _view.RequestStart, StockStart = _view.StockStart, LineStart = _view.LineStart,
                    Search = _stockSearch?.Text ?? "" };
                if (action == SupplyAction.SelectRequest) q.LineStart = 0;
                if (action == SupplyAction.SetMember) { q.Person = _person?.Text ?? ""; q.Allow = allow; }
                if (action == SupplyAction.CreateRequest) q.Title = _title?.Text ?? "";
                if (action == SupplyAction.AddLine) { q.Ticket = stamp.Ticket; q.Target = Positive(_target, "target"); }
                if (action == SupplyAction.Prepare) { q.Line = stamp.Line; q.Count = Positive(_count, "contribution amount"); }
                if (closing) q = new SupplyEditRequest { Action = SupplyAction.Close };
                q = SupplyEditRequest.Read(q.Encode()); _request = _next++; _waiting = true; _sent = Time.realtimeSinceStartupAsDouble; _command = q;
                if (action == SupplyAction.CreateRequest) _titleEdit = null;
                if (action == SupplyAction.SetMember) _personEdit = null;
                if (action == SupplyAction.AddLine) _targetEdit = null;
                if (action == SupplyAction.Prepare) _countEdit = null;
                if (ConnectionManager.Instance.IsServer) Accept(_world, _epoch, _window, _request,
                    SupplyEditorService.Handle(Player, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, _world, _window, q, _host));
                else ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscSupplyEdit>().Setup(_world, _epoch, _window, _request, _pos, q));
                RefreshBindings();
            }
            catch (Exception e) { _waiting = false; _command = null; _status = e.Message; RefreshBindings(); }
        }
        internal static void Accept(Guid world, Guid epoch, Guid window, long id, SupplyView view)
        {
            var a = _active;
            if (a == null || !a._waiting || a._world != world || _epoch != epoch || a._window != window || a._request != id
                || !ConnectionManager.Instance.IsServer && ClientEvidenceFile.WorldId != world) return;
            try
            {
                // Validate host-local responses exactly like received frames, before
                // any handoff into the existing inventory custody implementation.
                view = SupplyView.Read(view.Encode());
                var command = a._command; a._command = null; a._waiting = false;
                bool changed = a._view.Controller != view.Controller || a._view.Request != view.Request;
                a._view = view; a._status = view.Message;
                if (changed || !a.Member) a.ClearSelections();
                else {
                    // Idle queries keep the host selection lease alive. A clean
                    // selection may follow current revisions only while its exact
                    // host ticket/stable line index remains on the visible page.
                    if (a._targetEdit == null) {
                        if (view.Stock.Any(r => r.Ticket == a._ticket)) a._stockPick = a.Capture();
                        else { a._ticket = Guid.Empty; a._stockPick = null; a._stockLabel = ""; }
                    }
                    if (a._countEdit == null) {
                        if (view.Lines.Any(r => r.Index == a._line)) a._linePick = a.Capture();
                        else { a._line = -1; a._linePick = null; }
                    }
                    if (a._navigateLine >= 0) {
                        int row = Array.FindIndex(view.Lines, l => l.Index == a._navigateLine);
                        a._navigateLine = -1; if (row >= 0) a.PickLine(row);
                    }
                }
                if (!a.Member) { if (a._title != null) a._title.Text = ""; if (a._person != null) a._person.Text = ""; a._titleEdit = a._personEdit = null; }
                if (a._memberStart >= view.Members.Length) a._memberStart = 0;
                // Query may return an old permit. Only the still-current explicit
                // Prepare response can dispatch, once, after identity correlation.
                if (command != null && command.Action == SupplyAction.Prepare && a.Member && view.Permit != Guid.Empty
                    && view.ContributionItem != null && view.Controller == command.Controller && view.Request == command.Request
                    && view.ContributionCount > 0 && view.ContributionCount <= command.Count)
                {
                    var permit = view.Permit; var item = view.ContributionItem; int count = view.ContributionCount;
                    view.Permit = Guid.Empty; view.ContributionItem = null; view.ContributionCount = 0;
                    a._countEdit = a._linePick = null; a._line = -1;
                    if (ConnectionManager.Instance.IsServer) HostSupplyContribution.Contribute(a.Player, a._pos, permit, item, count);
                    else ClientSession.ContributeSupply(a._pos, permit, item, count);
                    a._status = ConnectionManager.Instance.IsServer ? HostSupplyContribution.Status : ClientSession.Status;
                }
                a.RefreshBindings();
            }
            catch (Exception e) { a._waiting = false; a._command = null; a._status = e.Message; a.RefreshBindings(); }
        }
        private void Page(int kind, int delta)
        {
            if (_waiting || !Member) return;
            int start = kind == 0 ? _view.RequestStart : kind == 1 ? _view.StockStart : _view.LineStart;
            int total = kind == 0 ? _view.TotalRequests : kind == 1 ? _view.TotalStock : _view.TotalLines;
            int next = Math.Max(0, start + delta * SupplyView.PageSize); if (delta > 0 && next >= total) return;
            if (kind == 0) _view.RequestStart = next; else if (kind == 1) _view.StockStart = next; else _view.LineStart = next;
            Send(SupplyAction.Query);
        }
        private void MemberPage(int delta)
        { if (!Member || !_view.Owner) return; int next = Math.Max(0, _memberStart + delta * 4); if (next >= _view.Members.Length) return; _memberStart = next; RefreshBindings(); }
        private static string PageText(int start, int total) => total == 0 ? "None" : (start + 1) + "-" + Math.Min(start + SupplyView.PageSize, total) + "/" + total;
        private string SelectedLine()
        {
            var row = _view.Lines.FirstOrDefault(l => l.Index == _line);
            return row == null ? "Select a visible line" : "Line " + (row.Index + 1) + ": " + row.Label + " | credited " + row.Credited + "/" + row.Target
                + " | outstanding " + row.Outstanding + " | held " + row.Pending;
        }
        private static string CustodyStatus() => ConnectionManager.Instance.IsServer ? HostSupplyContribution.Status
            : ClientSession.Pending > 0 ? "Pending custody (" + ClientSession.Pending + "): " + ClientSession.Status : ClientSession.SupplyStatus;
        public override bool GetBindingValueInternal(ref string value, string name)
        {
            if (name.StartsWith("projectRow") && int.TryParse(name.Substring(10), out int p)) {
                value = Member && p >= 0 && p < _view.Requests.Length ? _view.Requests[p].Title + " | " + _view.Requests[p].Requester + " | " + _view.Requests[p].State : ""; return true;
            }
            if (name.StartsWith("stockRow") && int.TryParse(name.Substring(8), out int s)) { value = Member && s >= 0 && s < _view.Stock.Length ? _view.Stock[s].Label : ""; return true; }
            if (name.StartsWith("lineRow") && int.TryParse(name.Substring(7), out int l)) {
                var r = Member && l >= 0 && l < _view.Lines.Length ? _view.Lines[l] : null;
                value = r == null ? "" : (r.Index == _line ? "> " : "") + (r.Index + 1) + ". " + r.Label + " | " + r.Credited + "/" + r.Target + " | left " + r.Outstanding + " | held " + r.Pending; return true;
            }
            switch (name)
            {
                case "member": value = Member.ToString(); return true;
                case "owner": value = (Member && _view.Owner).ToString(); return true;
                case "canCreateBoard": value = (!_waiting && _view.Available && !_view.BoardExists).ToString(); return true;
                case "canEdit": value = (!_waiting && Member).ToString(); return true;
                case "canAdd": value = (!_waiting && Member && _view.Request != Guid.Empty && _ticket != Guid.Empty && _view.TotalLines < 16).ToString(); return true;
                case "canContribute": value = (!_waiting && Member && _view.Request != Guid.Empty && _line >= 0
                    && (ConnectionManager.Instance.IsServer || ClientSession.Pending == 0)).ToString(); return true;
                case "board": value = Member ? "Owner: " + _view.OwnerName : ""; return true;
                case "members": value = Member && _view.Owner ? string.Join("\n", _view.Members.Skip(_memberStart).Take(4)) : ""; return true;
                case "memberPage": value = Member && _view.Owner ? (_view.Members.Length == 0 ? "None" : (_memberStart + 1) + "-" + Math.Min(_memberStart + 4, _view.Members.Length) + "/" + _view.Members.Length) : ""; return true;
                case "project": value = Member ? (_view.Request == Guid.Empty ? "Select a project or create one" : "Project: " + _view.ProjectTitle) : ""; return true;
                case "selectedStock": value = Member ? (_ticket == Guid.Empty ? "Select a visible stored item" : _stockLabel) : ""; return true;
                case "selectedLine": value = Member ? SelectedLine() : ""; return true;
                case "projectPage": value = Member ? PageText(_view.RequestStart, _view.TotalRequests) : ""; return true;
                case "stockPage": value = Member ? PageText(_view.StockStart, _view.TotalStock) : ""; return true;
                case "linePage": value = Member ? PageText(_view.LineStart, _view.TotalLines) : ""; return true;
                case "status": value = !Member && _view.BoardExists ? "Access denied." : (_waiting ? "Waiting for host... " : "") + _status
                    + (Member && !string.IsNullOrEmpty(CustodyStatus()) ? "\n" + CustodyStatus() : ""); return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }
        private void Button(string id, Action run)
        {
            var child = GetChildById(id);
            if (child is XUiC_SimpleButton button) button.OnPressed += (sender, mouse) => run();
            else if (child != null) child.OnPress += (sender, mouse) => run();
        }
    }
}
