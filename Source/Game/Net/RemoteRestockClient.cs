using System;
using System.Linq;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Loadouts;
using UnityEngine;

namespace RefinedStorageControl.Game.Net
{
    internal static class RemoteRestockClient
    {
        private sealed class Flight
        {
            public Guid Run, Epoch, Window;
            public long Ticket, Id;
            public LoadoutItem Item;
            public int Target, Applied;
            public bool Done;
        }
        private static Guid _epoch = Guid.NewGuid(), _window, _world;
        private static long _next = 1, _request;
        private static double _sent, _poll;
        private static bool _open, _waiting, _cancelled;
        private static Vector3i _pos;
        private static Flight _flight;
        public static RestockReport View { get; private set; } = new RestockReport();
        private static string _notice = "";
        public static string Status => View.Run == Guid.Empty ? _notice : "Restock: " + View.State + " | delivered "
            + View.Delivered.Sum(x => (long)x) + " | " + View.Message + " " + _notice
            + (ClientSession.Pending > 0 ? "\n" + ClientSession.Status : "");
        public static void Reset()
        { _epoch = Guid.NewGuid(); _window = _world = Guid.Empty; _next = 1; _open = _waiting = false; _flight = null; View = new RestockReport(); _notice = ""; }
        public static void Open(Vector3i pos, Guid window)
        { _pos = pos; _window = window; _world = ClientEvidenceFile.WorldId; _open = true; _cancelled = true; _waiting = false; _poll = 0; }
        public static void Close() { Cancel(); _open = false; }
        public static void Cancel()
        {
            _cancelled = true;
            if (_window != Guid.Empty) Send(new RestockCommand { Action = RestockAction.Cancel });
        }
        public static void Start(Guid profile, long revision)
        {
            if (!_open || _waiting || ClientSession.Pending > 0 || _flight != null || !ClientSession.RestockReady)
            { _notice = "Wait for pending delivery/recovery readiness."; return; }
            _cancelled = false; _notice = "";
            Send(new RestockCommand { Action = RestockAction.Start, Profile = profile, Revision = revision });
        }
        private static void Send(RestockCommand q, Guid window = default(Guid))
        {
            _world = ClientEvidenceFile.WorldId;
            if (_world == Guid.Empty || _next == long.MaxValue) { _notice = "World unavailable; reconnect before restocking."; return; }
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player != null) GameManager.Instance.doSendLocalPlayerData(player);
            _request = _next++; _waiting = true; _sent = Time.realtimeSinceStartupAsDouble;
            ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscRestockCommand>()
                .Setup(_world, _epoch, window == Guid.Empty ? _window : window, _request, _pos, q));
        }
        public static void Tick()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if ((!_open && _flight?.Done != true) || now < _poll || _waiting && now - _sent < 3) return;
            _poll = now + 1;
            if (_flight?.Done == true)
                Send(new RestockCommand { Action = RestockAction.Applied, Run = _flight.Run, Ticket = _flight.Ticket,
                    TransferEpoch = _flight.Epoch, TransferId = _flight.Id, Applied = _flight.Applied }, _flight.Window);
            else
            {
                var q = new RestockCommand { Action = RestockAction.Poll };
                var player = GameManager.Instance.World?.GetPrimaryPlayer();
                if (_flight?.Item != null && player?.bag?.ItemGrid != null && LoadoutService.Resolve(_flight.Item, out var value))
                {
                    q.TransferEpoch = _flight.Epoch; q.TransferId = _flight.Id;
                    q.Room = TargetRoom(_flight.Epoch, _flight.Id, new BagEndpoint(player).RoomFor(_flight.Item.Key, value.ItemClass.MaxCount));
                }
                Send(q);
            }
        }
        public static void Accept(Guid world, Guid epoch, Guid window, long id, RestockReport view)
        {
            var expectedWindow = _flight?.Done == true ? _flight.Window : _window;
            if (!_waiting || world != _world || world != ClientEvidenceFile.WorldId || epoch != _epoch || window != expectedWindow || id != _request) return;
            _waiting = false; View = view;
            if (_flight?.Done == true && view.ConfirmedEpoch == _flight.Epoch && view.ConfirmedId == _flight.Id) _flight = null;
            if (!_open || _cancelled || view.Item == null || _flight != null || ClientSession.Pending > 0) return;
            if (!LoadoutService.Resolve(view.Item, out var value)) { Cancel(); _notice = "Unresolved supply; restock cancelled."; return; }
            // Dispatch through the normal durable client request/guard; never fabricate inventory from a proposal.
            ClientSession.TakeRestock(_pos, view, value);
        }
        public static void Bind(Guid epoch, long id, RestockReport view)
        { _flight = new Flight { Run = view.Run, Ticket = view.Ticket, Epoch = epoch, Id = id, Window = _window, Item = view.Item, Target = view.Target }; }
        public static int TargetRoom(Guid epoch, long id, int room)
        {
            if (_flight == null || _flight.Epoch != epoch || _flight.Id != id) return room;
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            long held = LoadoutService.Backpack(player).Where(c => c.Item.Equals(_flight.Item)).Sum(c => c.Count);
            return (int)Math.Min(room, Math.Max(0L, _flight.Target - held));
        }
        public static void Applied(Guid epoch, long id, int count)
        {
            if (_flight == null) _flight = new Flight { Epoch = epoch, Id = id, Window = Guid.NewGuid() };
            if (_flight.Epoch != epoch || _flight.Id != id) return;
            _flight.Applied = count; _flight.Done = true; _poll = 0;
        }
    }
}
