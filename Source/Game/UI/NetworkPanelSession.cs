using System;
using System.Linq;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.UI
{
    // Owned by one terminal opening; tab switches preserve only public node history.
    internal sealed class NetworkPanelSession
    {
        private static int _sequence;
        private static NetworkPanelSession _active;
        private readonly EntityPlayerLocal _player;
        private readonly Vector3i _pos;
        private readonly Action _changed;
        private readonly NetworkHistory _history = new NetworkHistory();
        private NetworkPage _view = new NetworkPage();
        private int _request;
        private bool _waiting;
        public int Section { get; private set; } // devices, providers, disconnected history
        public int Page { get; private set; }

        public NetworkPanelSession(EntityPlayerLocal player, Vector3i pos, Action changed)
        { _player = player; _pos = pos; _changed = changed; _active = this; }

        public void Close() { if (_active == this) _active = null; }
        public void Select(int section) { Section = section; Page = 0; Refresh(); }
        public void Move(int delta)
        { Page = Math.Max(0, Math.Min(Page + delta, Math.Max(0, (Total - 1) / NetworkPage.PageSize))); Refresh(); }
        public void Refresh()
        {
            _request = ++_sequence;
            // Clear provider rows immediately, including during round trips after revocation.
            _view = new NetworkPage { Summary = "Requesting current network status..." };
            _waiting = true;
            _changed();
            var held = _player.inventory.holdingItemItemValue;
            var probe = held == null || held.IsEmpty() || held.ItemClass == null ? null : held.Clone();
            if (ConnectionManager.Instance.IsServer)
            {
                var user = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(_player.entityId)?.PrimaryId;
                Accept(_request, NetworkDiagnostics.Build(_player, user, _pos, Section == 1, Section == 2 ? 0 : Page, probe));
            }
            else ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscNetworkQuery>()
                .Setup(_pos, _request, Section == 1, Section == 2 ? 0 : Page, probe));
        }

        internal static void Accept(int request, NetworkPage view)
        {
            var session = _active;
            if (session == null || session._request != request) return;
            session._waiting = false;
            session._view = view;
            session._history.Observe(view.Devices, view.Complete);
            if (session.Section != 2) session.Page = view.Page;
            else session.Page = Math.Min(session.Page, Math.Max(0, (session.Total - 1) / NetworkPage.PageSize));
            session._changed();
        }

        public string Summary => _view.Summary + (_history.Truncated ? "\nSession history limit reached." : "");
        private int Total => Section == 2 ? _history.Missing.Count() : _view.Total;
        public string Paging => _waiting ? "Loading..." : (Page + 1) + "/" + Math.Max(1, (Total + NetworkPage.PageSize - 1) / NetworkPage.PageSize)
            + " (" + Total + (Section == 1 ? " providers)" : Section == 2 ? " disconnected devices)" : " devices)");
        public string Row(int index)
        {
            if (_waiting) return "";
            if (Section != 2) return index < _view.Rows.Count ? _view.Rows[index] : "";
            var missing = _history.Missing.Skip(Page * NetworkPage.PageSize + index).Take(1).ToArray();
            return missing.Length == 0 ? "" : missing[0].Value + " " + Topology.RscBlocks.FromNodeId(missing[0].Key)
                + "\nDisconnected since observed this session. Restore the path or check this location.";
        }
    }
}
