using System;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// Talks to the host for the Stations tab of one opened terminal. It keeps what the host answers and never assumes that a click worked.
    /// </summary>
    internal sealed class StationPanelSession
    {
        private const double RefreshSeconds = 1, TimeoutSeconds = 5;
        private static StationPanelSession _active;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;

        private readonly EntityPlayerLocal _player;
        private readonly Vector3i _pos;
        private readonly Action _changed;
        private StationRequest _click;
        private long _request;
        private bool _waiting;
        private double _sent;

        /// <summary>The newest answer. Before the first one it is empty.</summary>
        public StationView View { get; private set; } = new StationView();
        public bool Answered { get; private set; }
        /// <summary>What the last click did, or why it did not work.</summary>
        public string Message { get; set; } = "";
        /// <summary>The machine whose content the host should send, or 0.</summary>
        public long Shown { get; set; }

        /// <summary>Creates the tab. It asks for nothing until it is shown.</summary>
        /// <param name="player">The player at the terminal.</param>
        /// <param name="pos">The terminal.</param>
        /// <param name="changed">Called when there is something new to show.</param>
        public StationPanelSession(EntityPlayerLocal player, Vector3i pos, Action changed)
        {
            _player = player;
            _pos = pos;
            _changed = changed;
            _active = this;
        }

        internal static void ResetSession()
        {
            _active = null;
            _epoch = Guid.NewGuid();
            _next = 1;
        }

        public void Close()
        {
            if (_active == this)
                _active = null;
        }

        /// <summary>Asks the host for the current state.</summary>
        public void Refresh() => Send(new StationRequest());

        /// <summary>Asks again about once a second while the tab is shown.</summary>
        public void Tick()
        {
            // After a lost answer only the harmless query is repeated, never the click itself.
            if (Time.realtimeSinceStartupAsDouble - _sent < (_waiting && _click.Action != StationAction.Query ? TimeoutSeconds : RefreshSeconds))
                return;
            _waiting = false;
            Refresh();
        }

        /// <summary>Sends a click. It is dropped while another one waits for its answer.</summary>
        public void Send(StationRequest request)
        {
            // A click, also on another machine, may overtake the regular refresh, but not another click.
            if (_waiting && (_click.Action != StationAction.Query || request.Action == StationAction.Query && _click.Shown == Shown))
                return;
            if (request.Action != StationAction.Query)
                Message = "";
            request.Shown = Shown;
            _click = request;
            _sent = Time.realtimeSinceStartupAsDouble;
            _waiting = true;
            _request = _next++;
            if (ConnectionManager.Instance.IsServer)
                Accept(_epoch, _request, StationControl.Handle(_player, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, request));
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscStationEdit>().Setup(_epoch, _request, _pos, request));
        }

        internal static void Accept(Guid epoch, long id, StationView view)
        {
            var tab = _active;
            if (tab == null || !tab._waiting || epoch != _epoch || id != tab._request)
                return;
            tab._waiting = false;
            tab.Answered = true;
            // The regular refresh has no message of its own and must not wipe the last one. A network that works again must.
            if (view.Message.Length > 0 || !tab.View.Ready)
                tab.Message = view.Message;
            tab.View = view;
            tab._changed();
        }
    }
}
