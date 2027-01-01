using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Crafting
{
    /// <summary>
    /// Runs the Stations tab of the terminals on the host. A terminal reaches every workstation and collector beside the interfaces of
    /// its network, as far as their area is loaded.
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
            return Run(terminal, request, station => profile != null && world.CanPlaceBlockAt(station, profile), user);
        }

        /// <summary>Runs a request that was already allowed.</summary>
        /// <param name="terminal">The terminal.</param>
        /// <param name="request">What to do.</param>
        /// <param name="mayUse">Whether the player may build where a station stands.</param>
        /// <param name="user">The player whose storage rights count, or null to move and show no items.</param>
        public static StationView Run(Vector3i terminal, StationRequest request, Func<Vector3i, bool> mayUse, PlatformUserIdentifierAbs user = null)
        {
            if (!NetworkReach.TryMembers(terminal, out var members, out string message))
                return new StationView { Message = message };
            var machines = Reached(members);
            try
            {
                message = Change(terminal, machines, request, mayUse, user);
            }
            catch (InvalidOperationException e)
            {
                message = e.Message;
            }
            var rows = machines.Select(m => m.Row()).ToArray();
            var shown = user == null ? null : machines.FirstOrDefault(m => m.Id == request.Shown);
            MachineReading.Sort(rows.Select(r => r.Reading).ToArray()); // only for the numbers: a list that moves is hard to click
            return new StationView { Ready = true, Message = message, Left = Math.Max(0, rows.Length - StationView.MaxStations),
                Stations = rows.OrderBy(r => r.Reading.Block, StringComparer.Ordinal).ThenBy(r => r.Reading.Number).Take(StationView.MaxStations).ToArray(),
                Inside = shown?.Inside(TransferService.TryList(user, terminal, out var stored, out _) ? stored : new List<TransferService.Entry>()) };
        }

        private static string Change(Vector3i terminal, Machine[] machines, StationRequest request, Func<Vector3i, bool> mayUse, PlatformUserIdentifierAbs user)
        {
            long key = NetworkReach.Key(terminal);
            switch (request.Action)
            {
                case StationAction.Fire:
                    FireOf(Find(machines, request.Station, mayUse)).Set(request.On, key);
                    return "";
                case StationAction.Smelting:
                    FireOf(Find(machines, request.Station, mayUse)).SetSmelting(request.On, key);
                    return "";
                case StationAction.AutoOff:
                    FireOf(Find(machines, request.Station, mayUse)).SetAutoOff(request.On, key);
                    return "";
                case StationAction.AllFires:
                    return SetAll(machines, request.On, key, mayUse);
                case StationAction.Load:
                    return Load(Closed(Find(machines, request.Station, mayUse)), terminal, request, user);
                case StationAction.Collect:
                    return Collect(Closed(Find(machines, request.Station, mayUse)), terminal, request.Part, request.Slot, request.Count, user);
                case StationAction.CollectAll:
                    return CollectAll(Closed(Find(machines, request.Station, mayUse)), terminal, user);
                default:
                    return "";
            }
        }

        private static Machine Find(Machine[] machines, long id, Func<Vector3i, bool> mayUse) =>
            Allowed(machines.FirstOrDefault(m => m.Id == id) ?? throw new InvalidOperationException("This terminal no longer reaches that machine."), mayUse);

        private static Machine Allowed(Machine machine, Func<Vector3i, bool> mayUse) =>
            mayUse(machine.Position) ? machine : throw new InvalidOperationException("You may not change what stands there.");

        private static StationFire FireOf(Machine machine) =>
            machine.Fire ?? throw new InvalidOperationException(machine.Label + " has no fire.");

        private static Machine Closed(Machine machine) =>
            !machine.InUse ? machine : throw new InvalidOperationException(machine.Label + " is open. Try again when it is closed.");

        // The transfer service checks the player's rights to the storage and moves everything or nothing of a stack.
        private static string Load(Machine machine, Vector3i terminal, StationRequest request, PlatformUserIdentifierAbs user)
        {
            var slots = machine.Slots(request.Part);
            if (slots == null || request.Item.Length == 0)
                throw new InvalidOperationException(machine.Label + " does not take that.");
            var key = new ItemKey(request.Item);
            // The bytes come from a player's game: only what really is in the storage is looked at any closer.
            var entry = TransferService.TryList(user, terminal, out var stored, out string reason) ? stored.Find(e => e.Key.Equals(key)) : null;
            if (entry == null)
                throw new InvalidOperationException(reason ?? "That is no longer in the storage.");
            if (!machine.Takes(request.Part, entry.Sample))
                throw new InvalidOperationException(machine.Label + " does not take that.");
            if (slots.RoomFor(key, entry.Sample.ItemClass.MaxCount) == 0)
                throw new InvalidOperationException(machine.Label + " has no room for more.");
            var result = TransferService.Withdraw(user, terminal, key, request.Count, slots);
            return result.Ok ? "Loaded " + result.Moved + " " + entry.Sample.ItemClass.GetLocalizedItemName() + "." : Sentence(result.Reason);
        }

        private static string Collect(Machine machine, Vector3i terminal, StationPart part, int slot, int count, PlatformUserIdentifierAbs user)
        {
            var slots = machine.Slots(part);
            if (slots == null || slot >= slots.Grid.Length || !slots.KeyAt(slot).HasValue || count == 0)
                return "";
            string name = slots.Grid[slot].itemValue.ItemClass.GetLocalizedItemName();
            var result = TransferService.Deposit(user, terminal, slots, slot, count);
            return result.Ok ? "Stored " + result.Moved + " " + name + "." + (result.Reason == null ? "" : " " + Sentence(result.Reason)) : Sentence(result.Reason);
        }

        private static string CollectAll(Machine machine, Vector3i terminal, PlatformUserIdentifierAbs user)
        {
            int moved = 0;
            var problems = new HashSet<string>();
            var slots = machine.Slots(StationPart.Output);
            for (int i = 0; i < slots.Grid.Length; i++)
            {
                if (!slots.KeyAt(i).HasValue)
                    continue;
                var result = TransferService.Deposit(user, terminal, slots, i);
                moved += result.Moved;
                if (result.Reason != null)
                    problems.Add(Sentence(result.Reason));
                if (result.BudgetLimited)
                    break;
            }
            return moved == 0 && problems.Count == 0 ? "Nothing is finished." : "Stored " + moved + (moved == 1 ? " item. " : " items. ") + string.Join(" ", problems);
        }

        private static string Sentence(string reason) => char.ToUpperInvariant(reason[0]) + reason.Substring(1) + ".";

        // One that cannot be lit does not keep the others cold.
        private static string SetAll(Machine[] machines, bool on, long terminal, Func<Vector3i, bool> mayUse)
        {
            var problems = new HashSet<string>();
            foreach (var machine in machines.Where(m => m.Fire != null && m.Fire.Burns != on))
                try { Allowed(machine, mayUse).Fire.Set(on, terminal); }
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

        private static bool Reaches(Vector3i[] members, long station) => Reached(members).Any(m => m.Id == station);

        private static Machine[] Reached(Vector3i[] members)
        {
            var parts = ServerTopology.Parts;
            return Machine.Around(GameManager.Instance.World,
                members.Where(m => parts.TryGetValue(RscBlocks.ToNodeId(m), out var part) && part.Kind == NodeKind.Interface).ToArray());
        }
    }
}
