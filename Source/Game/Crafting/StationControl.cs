using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Crafting
{
    /// <summary>
    /// Runs the Stations tab of the terminals on the host. A terminal reaches every station with a fire beside the interfaces of its
    /// network, as far as their area is loaded.
    /// </summary>
    internal static class StationControl
    {
        private const float SecondsBetween = 1;
        private static readonly Vector3 Middle = Vector3.one * 0.5f;
        private static float _next;
        private static string _lastFault;

        /// <summary>Every terminal that is known, loaded or not.</summary>
        public static IEnumerable<Vector3i> Terminals => NetworkReach.Placed(NodeKind.Terminal);

        /// <summary>Runs one click of the tab and returns its new content.</summary>
        /// <param name="player">Who asks; must stand near the terminal.</param>
        /// <param name="user">The same player's account.</param>
        /// <param name="terminal">The terminal.</param>
        /// <param name="request">What to do.</param>
        public static StationView Handle(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i terminal, StationRequest request)
        {
            var world = GameManager.Instance.World;
            if (player == null || user == null || Vector3.Distance(player.position, terminal.ToVector3() + Middle) > DockEditorService.Reach
                || !NetworkReach.IsThere(terminal, NodeKind.Terminal))
                return new StationView { Message = "Stand closer to the terminal." };
            var profile = GameManager.Instance.GetPersistentPlayerList()?.GetPlayerData(user);
            return Run(terminal, request, station => profile != null && world.CanPlaceBlockAt(station, profile));
        }

        /// <summary>Runs a request that was already allowed.</summary>
        /// <param name="terminal">The terminal.</param>
        /// <param name="request">What to do.</param>
        /// <param name="mayUse">Whether the player may build where a station stands.</param>
        public static StationView Run(Vector3i terminal, StationRequest request, Func<Vector3i, bool> mayUse)
        {
            if (!NetworkReach.TryMembers(terminal, out var members, out string message))
                return new StationView { Message = message };
            var stations = Reached(members);
            try
            {
                message = Change(NetworkReach.Key(terminal), stations, request, mayUse);
            }
            catch (InvalidOperationException e)
            {
                message = e.Message;
            }
            var rows = stations.Select(Describe).ToArray();
            MachineReading.Sort(rows.Select(r => r.Reading).ToArray()); // only for the numbers: a list that moves is hard to click
            return new StationView { Ready = true, Message = message, Left = Math.Max(0, rows.Length - StationView.MaxStations),
                Stations = rows.OrderBy(r => r.Reading.Block, StringComparer.Ordinal).ThenBy(r => r.Reading.Number).Take(StationView.MaxStations).ToArray() };
        }

        private static string Change(long terminal, Station[] stations, StationRequest request, Func<Vector3i, bool> mayUse)
        {
            switch (request.Action)
            {
                case StationAction.Fire:
                    Find(stations, request.Station, mayUse).Set(request.On, terminal);
                    return "";
                case StationAction.Smelting:
                    Find(stations, request.Station, mayUse).SetSmelting(request.On, terminal);
                    return "";
                case StationAction.AutoOff:
                    Find(stations, request.Station, mayUse).SetAutoOff(request.On, terminal);
                    return "";
                case StationAction.AllFires:
                    return SetAll(stations, request.On, terminal, mayUse);
                default:
                    return "";
            }
        }

        private static StationFire Find(Station[] stations, long id, Func<Vector3i, bool> mayUse)
        {
            var station = stations.FirstOrDefault(s => s.SortKey == id)
                ?? throw new InvalidOperationException("This terminal no longer reaches that station.");
            return Allowed(station, mayUse);
        }

        private static StationFire Allowed(Station station, Func<Vector3i, bool> mayUse) =>
            mayUse(station.Position) ? new StationFire(station) : throw new InvalidOperationException("You may not change what stands there.");

        // One that cannot be lit does not keep the others cold.
        private static string SetAll(Station[] stations, bool on, long terminal, Func<Vector3i, bool> mayUse)
        {
            var problems = new HashSet<string>();
            foreach (var station in stations.Where(s => s.Te.IsBurning != on))
                try { Allowed(station, mayUse).Set(on, terminal); }
                catch (InvalidOperationException e) { problems.Add(e.Message); }
            return string.Join(" ", problems);
        }

        /// <summary>Does what has to happen by itself: fires that go out, and stations or terminals that are gone. Host only.</summary>
        public static void Tick()
        {
            if (Time.time < _next || !ConnectionMode.Ready)
                return;
            _next = Time.time + SecondsBetween;
            try
            {
                Watch(StationFile.Marks);
            }
            catch (Exception e)
            {
                // It must not stop the host's other work, nor fill the log every second.
                if (_lastFault != e.Message)
                    RscLog.Error("stations failed: " + e);
                _lastFault = e.Message;
            }
        }

        private static void Watch(StationMarks marks)
        {
            foreach (long forge in marks.Tidy(id => At(id)?.BlockName, id => !NetworkReach.IsLoaded(NetworkReach.Place(id)), Lost, Heir))
                new StationFire(At(forge)).SetSmelting(true, 0);
            foreach (long id in marks.AutoOff.Devices.Union(marks.PutOut.Devices))
                if (At(id) is Station station)
                    new StationFire(station).Tick();
        }

        private static Station At(long id)
        {
            var pos = NetworkReach.Place(id);
            return Station.TryResolve(GameManager.Instance.World, pos, out var station, anyKind: true) && station.UsesFuel && station.Position == pos
                ? station : null;
        }

        // A station whose interface was taken away could never be changed again, as its own window has no button for smelting.
        private static bool Lost(long terminal, long station)
        {
            var pos = NetworkReach.Place(terminal);
            return NetworkReach.IsGone(pos, NodeKind.Terminal)
                || NetworkReach.TryMembers(pos, out var members, out _) && members.All(NetworkReach.IsLoaded) && !Reaches(members, station);
        }

        private static long? Heir(long station) =>
            Terminals.Where(t => NetworkReach.TryMembers(t, out var members, out _) && Reaches(members, station))
                .Select(t => (long?)NetworkReach.Key(t)).FirstOrDefault();

        private static bool Reaches(Vector3i[] members, long station) => Reached(members).Any(s => s.SortKey == station);

        private static Station[] Reached(Vector3i[] members)
        {
            var parts = ServerTopology.Parts;
            var interfaces = members.Where(m => parts.TryGetValue(RscBlocks.ToNodeId(m), out var part) && part.Kind == NodeKind.Interface);
            return Station.Around(GameManager.Instance.World, interfaces, anyKind: true).Select(s => s.station).Where(s => s.UsesFuel).ToArray();
        }

        private static StationRow Describe(Station station)
        {
            var fire = new StationFire(station);
            var reading = MachineBoard.Read(station);
            reading.Fuel = (int)Math.Min(MachineBoard.FuelLeft(station), int.MaxValue / 2);
            reading.Ends = 0;
            return new StationRow { Id = station.SortKey, Reading = reading, Burns = fire.Burns, CanSmelt = fire.CanSmelt, Smelts = fire.DoesSmelt,
                AutoOff = fire.AutoOff };
        }
    }
}
