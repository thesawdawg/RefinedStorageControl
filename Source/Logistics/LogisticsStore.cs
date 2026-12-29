using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Access;

namespace RefinedStorageControl.Logistics
{
    /// <summary>A placed dock. Its ID belongs to this placement, never to the position.</summary>
    public sealed class Dock
    {
        public Guid Id { get; internal set; }
        public int X { get; internal set; }
        public int Y { get; internal set; }
        public int Z { get; internal set; }
        public string Name { get; internal set; } = "";
        public DigitalAcl Acl { get; internal set; }

        // False once the block is known to be destroyed or replaced; its cargo then waits for recovery.
        public bool Present { get; internal set; } = true;
        public CargoHold Staging { get; } = new CargoHold();
        public CargoHold Buffer { get; } = new CargoHold();
        public bool HasCargo => !Staging.IsEmpty || !Buffer.IsEmpty;
        public string Label => Name.Length > 0 ? Name : "Dock " + X + ", " + Y + ", " + Z;

        /// <summary>True if a player may use this dock in any way, and so may know where it is.</summary>
        public bool IsOpenTo(string player) => Acl.Has(player, DigitalPermission.Deposit) || Acl.Has(player, DigitalPermission.Withdraw)
            || Acl.Has(player, DigitalPermission.Configure);
    }

    /// <summary>
    /// A placed Beacon-Pad: a remote stop that drones are called to. Its items are in its own storage box in
    /// the world, never in this record.
    /// </summary>
    public sealed class Beacon
    {
        public Guid Id { get; internal set; }
        public int X { get; internal set; }
        public int Y { get; internal set; }
        public int Z { get; internal set; }
        public string Owner { get; internal set; }
        public bool Present { get; internal set; } = true;
    }

    /// <summary>Landed is a drone waiting on a Beacon-Pad; every other phase is shared by all flights.</summary>
    public enum ShipmentPhase : byte { Charging = 0, Outbound = 1, Unloading = 2, Returning = 3, ReturnUnloading = 4, Stranded = 5, Landed = 6 }

    /// <summary>One flight. It alone holds its cargo between leaving staging and entering a buffer.</summary>
    public sealed class Shipment
    {
        public Guid Id { get; internal set; }
        public DockRouteApproval Route { get; internal set; }
        public string Sender { get; internal set; }
        public ShipmentPhase Phase { get; internal set; }
        public double TravelSeconds { get; internal set; }
        public double Remaining { get; internal set; }
        public long Sent { get; internal set; }
        public long Delivered { get; internal set; }
        public CargoHold Cargo { get; } = new CargoHold();

        /// <summary>What was loaded at launch, for display. The items themselves are only in <see cref="Cargo"/>.</summary>
        public IReadOnlyList<CargoStack> Manifest { get; internal set; }

        // Taken at Send and spent at departure, so cancelling before that returns it.
        public CargoHold Fuel { get; } = new CargoHold();
    }

    /// <summary>A finished flight, kept for display only.</summary>
    public sealed class FlightRecord
    {
        public Guid Source { get; internal set; }
        public Guid Destination { get; internal set; }
        public string Text { get; internal set; }
        public IReadOnlyList<CargoStack> Manifest { get; internal set; }
    }

    /// <summary>
    /// All docks, Beacon-Pads, route approvals and shipments of one world. Host only, single threaded. Methods throw
    /// InvalidOperationException with a player-readable reason and change nothing when they refuse.
    /// </summary>
    public sealed class LogisticsStore
    {
        public const int MaxDocks = 1024, MaxRoutes = 8192, MaxHistory = 64, MaxNameLength = 40;
        internal readonly Dictionary<Guid, Dock> DockMap = new Dictionary<Guid, Dock>();
        internal readonly Dictionary<Guid, Beacon> BeaconMap = new Dictionary<Guid, Beacon>();
        internal readonly Dictionary<(Guid, Guid), DockRouteApproval> RouteMap = new Dictionary<(Guid, Guid), DockRouteApproval>();
        internal readonly Dictionary<Guid, Shipment> ShipmentMap = new Dictionary<Guid, Shipment>();
        internal readonly List<FlightRecord> HistoryList = new List<FlightRecord>();

        public Guid World { get; }
        public bool Dirty { get; set; }
        public IEnumerable<Dock> Docks => DockMap.Values;
        public IEnumerable<Beacon> Beacons => BeaconMap.Values;
        public IEnumerable<Shipment> Shipments => ShipmentMap.Values;
        public IEnumerable<DockRouteApproval> Routes => RouteMap.Values;
        public IReadOnlyList<FlightRecord> History => HistoryList;

        public LogisticsStore(Guid world)
        {
            if (world == Guid.Empty)
                throw new ArgumentException("Logistics needs a world identity.", nameof(world));
            World = world;
        }

        /// <summary>Returns a dock, or null.</summary>
        public Dock Get(Guid id) => DockMap.TryGetValue(id, out var dock) ? dock : null;

        /// <summary>Lists the docks to mark on a player's map: every one that exists and that they may use.</summary>
        public DockMark[] MarksFor(string player) => DockMap.Values.Where(d => d.Present && d.IsOpenTo(player)).OrderBy(d => d.Id)
            .Take(DockMarks.Max).Select(d => new DockMark(d.Id, d.X, d.Y, d.Z, d.Label)).ToArray();

        /// <summary>Returns the flight a dock's own courier is on, or null.</summary>
        public Shipment CourierOf(Guid source) => ShipmentMap.Values.FirstOrDefault(s => s.Route.SourceDockId == source);

        /// <summary>Returns a Beacon-Pad, or null.</summary>
        public Beacon GetBeacon(Guid id) => BeaconMap.TryGetValue(id, out var beacon) ? beacon : null;

        /// <summary>Returns the flight that is on its way to a Beacon-Pad or waiting on it, or null.</summary>
        public Shipment VisitorOf(Guid beacon) => ShipmentMap.Values.FirstOrDefault(s => s.Route.DestinationDockId == beacon
            && (s.Phase == ShipmentPhase.Charging || s.Phase == ShipmentPhase.Outbound || s.Phase == ShipmentPhase.Landed));

        /// <summary>Records a placed Beacon-Pad.</summary>
        public Beacon AddBeacon(Guid id, int x, int y, int z, string owner)
        {
            if (id == Guid.Empty || BeaconMap.ContainsKey(id) || DockMap.ContainsKey(id))
                throw new InvalidOperationException("This Beacon-Pad already exists.");
            if (BeaconMap.Count >= MaxDocks)
                throw new InvalidOperationException("This world has too many Beacon-Pads.");
            var beacon = new Beacon { Id = id, X = x, Y = y, Z = z, Owner = owner };
            BeaconMap.Add(id, beacon);
            Dirty = true;
            return beacon;
        }

        /// <summary>
        /// Records whether a Beacon-Pad's block still exists. A drone on its way to a lost pad turns back, and
        /// one that has not left yet puts its cargo and fuel into its dock's incoming cargo.
        /// </summary>
        public void SetBeaconPresent(Guid id, bool present)
        {
            var beacon = GetBeacon(id);
            if (beacon == null || beacon.Present == present)
                return;
            beacon.Present = present;
            Dirty = true;
            var visitor = present ? null : VisitorOf(id);
            if (visitor?.Phase == ShipmentPhase.Charging && Get(visitor.Route.SourceDockId)?.Present == true)
                Unpack(visitor, "Cancelled: the Beacon-Pad is gone");
            else if (visitor?.Phase == ShipmentPhase.Outbound || visitor?.Phase == ShipmentPhase.Landed)
                TurnBack(visitor);
            Prune();
        }

        /// <summary>Records a placed dock.</summary>
        public Dock AddDock(Guid id, int x, int y, int z, string owner)
        {
            if (id == Guid.Empty || DockMap.ContainsKey(id))
                throw new InvalidOperationException("This dock already exists.");
            if (DockMap.Count >= MaxDocks)
                throw new InvalidOperationException("This world has too many docks.");
            var dock = new Dock { Id = id, X = x, Y = y, Z = z, Acl = new DigitalAcl(owner) };
            DockMap.Add(id, dock);
            Dirty = true;
            return dock;
        }

        /// <summary>Renames a dock.</summary>
        public void Rename(Guid id, string actor, string name)
        {
            var dock = Require(id, actor, DigitalPermission.Configure);
            name = (name ?? "").Trim();
            if (name.Length > MaxNameLength || name.Any(char.IsControl) || name.IndexOfAny("<>[]{}".ToCharArray()) >= 0)
                throw new InvalidOperationException("Use up to 40 characters without < > [ ] { }.");
            dock.Name = name;
            Dirty = true;
        }

        /// <summary>Gives or removes another player's access to a dock.</summary>
        public void SetOperator(Guid id, string actor, string player, DigitalPermission permissions)
        {
            Require(id, actor, DigitalPermission.Configure).Acl.Set(actor, player, permissions);
            Dirty = true;
        }

        /// <summary>
        /// Allows deliveries from one dock into another's buffer. The caller has checked that the actor is
        /// standing at the destination. A repeated approval replaces the old one and its ID.
        /// </summary>
        public DockRouteApproval Approve(Guid source, Guid destination, string actor)
        {
            Require(destination, actor, DigitalPermission.Configure);
            if (Get(source)?.Present != true)
                throw new InvalidOperationException("That dock is gone.");
            if (source == destination)
                throw new InvalidOperationException("A dock cannot send to itself.");
            if (RouteMap.Count >= MaxRoutes && !RouteMap.ContainsKey((source, destination)))
                throw new InvalidOperationException("This world has too many routes.");
            var route = new DockRouteApproval(World, Guid.NewGuid(), source, destination);
            RouteMap[(source, destination)] = route;
            Dirty = true;
            return route;
        }

        /// <summary>Withdraws an approval. A flight already under way waits and can be recalled.</summary>
        public void Revoke(Guid source, Guid destination, string actor)
        {
            Require(destination, actor, DigitalPermission.Configure);
            if (!RouteMap.Remove((source, destination)))
                throw new InvalidOperationException("That route is not approved.");
            Dirty = true;
        }

        /// <summary>Puts cargo into a dock's courier bay.</summary>
        /// <returns>How many units fit.</returns>
        public int Stage(Guid id, CargoStack cargo, int slots)
        {
            int added = RequireOpenBay(id).Staging.Add(cargo, slots);
            Dirty |= added > 0;
            return added;
        }

        /// <summary>Checks that the courier bay can be changed; it is closed once the cargo is being sent.</summary>
        public Dock RequireOpenBay(Guid id)
        {
            var dock = Get(id);
            if (dock?.Present != true)
                throw new InvalidOperationException("This dock is gone.");
            if (CourierOf(id)?.Phase == ShipmentPhase.Charging)
                throw new InvalidOperationException("The courier is about to leave. Cancel the shipment first.");
            return dock;
        }

        /// <summary>Sends everything in the courier bay.</summary>
        public Shipment Launch(Guid source, Guid destination, string actor, FlightPlan plan, CargoStack fuel)
        {
            Require(source, actor, DigitalPermission.Deposit);
            CheckLaunch(source, destination, plan);
            return Start(RouteMap[(source, destination)], actor, plan, fuel);
        }

        /// <summary>
        /// Sends a dock's courier to a Beacon-Pad with what is in its bay, which may be nothing. No approval is
        /// needed: whoever calls stands at the pad, and the caller has checked that they may open it.
        /// </summary>
        public Shipment LaunchToBeacon(Guid source, Guid beacon, string actor, FlightPlan plan, CargoStack fuel)
        {
            CheckCall(source, beacon, actor, plan);
            return Start(new DockRouteApproval(World, Guid.NewGuid(), source, beacon), actor, plan, fuel);
        }

        /// <summary>Checks everything about a call except cargo and fuel.</summary>
        public void CheckCall(Guid source, Guid beacon, string actor, FlightPlan plan)
        {
            Require(source, actor, DigitalPermission.Deposit);
            if (GetBeacon(beacon)?.Present != true)
                throw new InvalidOperationException("This Beacon-Pad is gone.");
            if (VisitorOf(beacon) != null)
                throw new InvalidOperationException("A drone is already using this Beacon-Pad.");
            if (CourierOf(source) != null)
                throw new InvalidOperationException("That dock's courier is already on a flight.");
            if (!plan.InRange)
                throw new InvalidOperationException("That dock is out of range.");
        }

        private Shipment Start(DockRouteApproval route, string actor, FlightPlan plan, CargoStack fuel)
        {
            var dock = Get(route.SourceDockId);
            var shipment = new Shipment { Id = Guid.NewGuid(), Route = route, Sender = actor,
                Phase = ShipmentPhase.Charging, TravelSeconds = plan.TravelSeconds, Remaining = plan.ChargeSeconds, Sent = dock.Staging.Units,
                Manifest = dock.Staging.Stacks.ToList() };
            dock.Staging.MoveTo(shipment.Cargo, CargoHold.MaxSlots);
            if (fuel != null)
                shipment.Fuel.Add(fuel, CargoHold.MaxSlots);
            ShipmentMap.Add(shipment.Id, shipment);
            Dirty = true;
            return shipment;
        }

        /// <summary>Checks everything about a launch except the fuel, which the caller takes only if this passes.</summary>
        public void CheckLaunch(Guid source, Guid destination, FlightPlan plan)
        {
            if (CourierOf(source) != null)
                throw new InvalidOperationException("The courier is already on a flight.");
            if (Get(destination)?.Present != true || !RouteMap.ContainsKey((source, destination)))
                throw new InvalidOperationException("That route is not approved at the destination.");
            if (!plan.InRange)
                throw new InvalidOperationException("The destination is out of range.");
            if (RequireOpenBay(source).Staging.IsEmpty)
                throw new InvalidOperationException("Load cargo first.");
        }

        /// <summary>Stops a shipment that has not left yet. Cargo and fuel go back to the courier bay.</summary>
        public void Cancel(Guid id, string actor)
        {
            var shipment = RequireFlight(id, actor);
            var source = Get(shipment.Route.SourceDockId);
            if (shipment.Phase != ShipmentPhase.Charging || source?.Present != true)
                throw new InvalidOperationException("The courier has already left. Recall it instead.");
            // Nobody is at the dock when a call is cancelled, so its cargo goes where it is stored by itself.
            if (BeaconMap.ContainsKey(shipment.Route.DestinationDockId))
            {
                Unpack(shipment, "Cancelled before departure");
                return;
            }
            shipment.Cargo.MoveTo(source.Staging, CargoHold.MaxSlots);
            shipment.Fuel.MoveTo(source.Staging, CargoHold.MaxSlots);
            Close(shipment, "Cancelled before departure");
        }

        private void Unpack(Shipment shipment, string text)
        {
            var buffer = Get(shipment.Route.SourceDockId).Buffer;
            shipment.Cargo.MoveTo(buffer, CargoHold.MaxSlots);
            shipment.Fuel.MoveTo(buffer, CargoHold.MaxSlots);
            // A buffer this full is not reachable with the allowed settings, but never drop cargo over it.
            if (shipment.Cargo.IsEmpty && shipment.Fuel.IsEmpty)
                Close(shipment, text);
        }

        /// <summary>Turns a courier around with whatever it still carries.</summary>
        public void Recall(Guid id, string actor)
        {
            var shipment = RequireFlight(id, actor);
            if (shipment.Phase != ShipmentPhase.Outbound && shipment.Phase != ShipmentPhase.Unloading)
                throw new InvalidOperationException("This shipment cannot be recalled now.");
            TurnBack(shipment);
        }

        private void TurnBack(Shipment shipment)
        {
            shipment.Remaining = shipment.Phase == ShipmentPhase.Outbound ? shipment.TravelSeconds - shipment.Remaining : shipment.TravelSeconds;
            shipment.Phase = ShipmentPhase.Returning;
            Dirty = true;
        }

        /// <summary>Ends a drone's wait at a Beacon-Pad. It leaves once it has taken the pad's cargo.</summary>
        public void SendHome(Guid id, string actor)
        {
            var shipment = RequireFlight(id, actor);
            if (shipment.Phase != ShipmentPhase.Landed)
                throw new InvalidOperationException("The drone is not on the Beacon-Pad.");
            shipment.Remaining = 0;
            Dirty = true;
        }

        /// <summary>Moves cargo between a landed drone and its pad's box, through the two given actions.</summary>
        /// <param name="shipment">A drone on a Beacon-Pad.</param>
        /// <param name="unload">Puts one stack into the box and returns how many units fit.</param>
        public void UnloadAtBeacon(Shipment shipment, Func<CargoStack, int> unload)
        {
            if (shipment.Phase != ShipmentPhase.Landed)
                throw new InvalidOperationException("The drone is not on the Beacon-Pad.");
            for (int i = 0; i < shipment.Cargo.Stacks.Count;)
            {
                var stack = shipment.Cargo.Stacks[i];
                int moved = unload(stack);
                if (moved > 0)
                {
                    shipment.Cargo.Take(i, moved);
                    shipment.Delivered += moved;
                    Dirty = true;
                }
                if (moved < stack.Count)
                    i++;
            }
        }

        /// <summary>
        /// Starts the way home. What the drone still carries and what it has just taken from the pad are now one
        /// load; the way to the pad is recorded as finished.
        /// </summary>
        /// <param name="shipment">A drone on a Beacon-Pad.</param>
        /// <param name="load">Takes cargo out of the pad's box and adds it to the given hold.</param>
        public void DepartBeacon(Shipment shipment, Action<CargoHold> load)
        {
            if (shipment.Phase != ShipmentPhase.Landed)
                throw new InvalidOperationException("The drone is not on the Beacon-Pad.");
            if (shipment.Sent > 0)
                Record(shipment, "Brought " + shipment.Delivered + " items to a Beacon-Pad");
            load(shipment.Cargo);
            shipment.Manifest = shipment.Cargo.Stacks.ToList();
            shipment.Sent = shipment.Cargo.Units;
            shipment.Delivered = 0;
            TurnBack(shipment);
        }

        /// <summary>Records whether a dock's block still exists. Cargo of a missing dock is kept for recovery.</summary>
        public void SetPresent(Guid id, bool present)
        {
            var dock = Get(id);
            if (dock == null || dock.Present == present)
                return;
            dock.Present = present;
            if (!present)
                foreach (var key in RouteMap.Keys.Where(k => k.Item1 == id || k.Item2 == id).ToList())
                    RouteMap.Remove(key);
            Dirty = true;
            Prune();
        }

        /// <summary>True if a dock can be picked up without leaving cargo or a flight behind.</summary>
        public bool IsIdle(Guid id)
        {
            var dock = Get(id);
            return dock == null || !dock.HasCargo
                && !ShipmentMap.Values.Any(s => s.Route.SourceDockId == id || s.Route.DestinationDockId == id);
        }

        /// <summary>Advances all flights. Time only passes while the host runs.</summary>
        /// <param name="seconds">Elapsed time.</param>
        /// <param name="powered">Whether a source dock can charge its courier.</param>
        /// <param name="bufferSlots">Current buffer size.</param>
        /// <param name="waitSeconds">How long a drone stays on a Beacon-Pad.</param>
        /// <returns>Shipments whose phase or delivered count changed.</returns>
        public List<Shipment> Advance(double seconds, Func<Guid, bool> powered, int bufferSlots, double waitSeconds = 600)
        {
            var changed = new List<Shipment>();
            foreach (var shipment in ShipmentMap.Values.ToList())
            {
                var phase = shipment.Phase;
                long units = shipment.Cargo.Units;
                Step(shipment, seconds, powered, bufferSlots, waitSeconds);
                if (shipment.Phase != phase || shipment.Cargo.Units != units)
                    changed.Add(shipment);
            }
            // Travel time is worth saving too, but alone it is no reason to write the file early.
            Dirty |= ShipmentMap.Count > 0 || changed.Count > 0;
            return changed;
        }

        /// <summary>Explains what a shipment is waiting for, or returns an empty text.</summary>
        public string Waiting(Shipment shipment)
        {
            switch (shipment.Phase)
            {
                case ShipmentPhase.Unloading:
                    if (Get(shipment.Route.DestinationDockId)?.Present != true)
                        return "The destination dock is gone. Recall the courier.";
                    return Approved(shipment) ? "The destination buffer is full." : "The route was withdrawn. Recall the courier.";
                case ShipmentPhase.ReturnUnloading: return "The incoming buffer at home is full.";
                case ShipmentPhase.Stranded: return "The home dock is gone. Recover the cargo at another dock.";
                default: return "";
            }
        }

        /// <summary>Lists cargo without a dock that a player may recover.</summary>
        public List<CargoHold> Recoverable(string actor, bool admin)
        {
            var holds = new List<CargoHold>();
            foreach (var dock in DockMap.Values.Where(d => !d.Present && (admin || d.Acl.OwnerId == actor)))
                holds.AddRange(new[] { dock.Staging, dock.Buffer });
            foreach (var shipment in ShipmentMap.Values.Where(s => s.Phase == ShipmentPhase.Stranded))
                if (admin || shipment.Sender == actor || Get(shipment.Route.SourceDockId)?.Acl.OwnerId == actor)
                    holds.AddRange(new[] { shipment.Cargo, shipment.Fuel });
            return holds.Where(h => !h.IsEmpty).ToList();
        }

        /// <summary>Moves recoverable cargo into a dock's buffer. What does not fit stays recoverable.</summary>
        /// <returns>How many units were recovered.</returns>
        public long Recover(Guid target, string actor, bool admin, int bufferSlots)
        {
            var dock = Require(target, actor, DigitalPermission.Configure);
            long moved = Recoverable(actor, admin).Sum(hold => hold.MoveTo(dock.Buffer, bufferSlots));
            foreach (var shipment in ShipmentMap.Values.Where(s => s.Phase == ShipmentPhase.Stranded && s.Cargo.IsEmpty && s.Fuel.IsEmpty).ToList())
                Close(shipment, "Recovered at " + dock.Label);
            Prune();
            Dirty |= moved > 0;
            return moved;
        }

        /// <summary>Returns a present dock if the actor holds a permission on it.</summary>
        public Dock Require(Guid id, string actor, DigitalPermission permission)
        {
            var dock = Get(id);
            if (dock?.Present != true)
                throw new InvalidOperationException("This dock is gone.");
            if (!dock.Acl.Has(actor, permission))
                throw new InvalidOperationException("You do not have access to this dock. Ask its owner.");
            return dock;
        }

        private Shipment RequireFlight(Guid id, string actor)
        {
            if (!ShipmentMap.TryGetValue(id, out var shipment))
                throw new InvalidOperationException("That shipment has already finished.");
            if (shipment.Sender != actor && Get(shipment.Route.SourceDockId)?.Acl.Has(actor, DigitalPermission.Deposit) != true)
                throw new InvalidOperationException("Only the sender or an operator of the home dock can do that.");
            return shipment;
        }

        private bool Approved(Shipment shipment) =>
            RouteMap.TryGetValue((shipment.Route.SourceDockId, shipment.Route.DestinationDockId), out var route)
            && shipment.Route.Matches(World, route.ApprovalId, route.SourceDockId, route.DestinationDockId);

        private void Step(Shipment shipment, double seconds, Func<Guid, bool> powered, int bufferSlots, double waitSeconds)
        {
            var source = Get(shipment.Route.SourceDockId);
            var destination = Get(shipment.Route.DestinationDockId);
            bool home = source?.Present == true, toBeacon = BeaconMap.ContainsKey(shipment.Route.DestinationDockId);
            if (!home && (shipment.Phase == ShipmentPhase.Charging || shipment.Phase == ShipmentPhase.ReturnUnloading
                || shipment.Phase == ShipmentPhase.Unloading && destination?.Present != true))
            {
                if (shipment.Cargo.IsEmpty && shipment.Fuel.IsEmpty)
                {
                    Close(shipment, "Lost: the home dock is gone"); // an empty drone leaves nothing to recover
                    return;
                }
                shipment.Phase = ShipmentPhase.Stranded;
                return;
            }
            if (shipment.Phase == ShipmentPhase.Stranded || shipment.Phase == ShipmentPhase.Charging && !powered(source.Id))
                return;
            shipment.Remaining = Math.Max(0, shipment.Remaining - seconds);
            if (shipment.Remaining > 0)
                return;
            switch (shipment.Phase)
            {
                case ShipmentPhase.Charging:
                    while (!shipment.Fuel.IsEmpty)
                        shipment.Fuel.Take(0, shipment.Fuel.Stacks[0].Count);
                    shipment.Phase = ShipmentPhase.Outbound;
                    shipment.Remaining = shipment.TravelSeconds;
                    break;
                case ShipmentPhase.Outbound when toBeacon:
                    shipment.Phase = ShipmentPhase.Landed; // the pad's box is in the world, so the game side moves its cargo
                    shipment.Remaining = waitSeconds;
                    break;
                case ShipmentPhase.Outbound:
                    shipment.Phase = ShipmentPhase.Unloading;
                    goto case ShipmentPhase.Unloading;
                case ShipmentPhase.Unloading:
                    if (destination?.Present == true && Approved(shipment))
                        shipment.Delivered += shipment.Cargo.MoveTo(destination.Buffer, bufferSlots);
                    if (shipment.Cargo.IsEmpty)
                        Close(shipment, "Delivered " + shipment.Delivered + " items to " + destination.Label);
                    break;
                case ShipmentPhase.Returning:
                    shipment.Phase = ShipmentPhase.ReturnUnloading;
                    if (home)
                        goto case ShipmentPhase.ReturnUnloading;
                    break;
                case ShipmentPhase.ReturnUnloading:
                    shipment.Cargo.MoveTo(source.Buffer, bufferSlots);
                    if (shipment.Cargo.IsEmpty)
                        Close(shipment, toBeacon ? "Back from a Beacon-Pad with " + shipment.Sent + " items" : "Returned; " + shipment.Delivered + " of " + shipment.Sent + " items were delivered");
                    break;
            }
        }

        private void Close(Shipment shipment, string text)
        {
            ShipmentMap.Remove(shipment.Id);
            Record(shipment, text);
            Prune();
        }

        private void Record(Shipment shipment, string text)
        {
            HistoryList.Add(new FlightRecord { Source = shipment.Route.SourceDockId, Destination = shipment.Route.DestinationDockId, Text = text,
                Manifest = shipment.Manifest });
            if (HistoryList.Count > MaxHistory)
                HistoryList.RemoveAt(0);
            Dirty = true;
        }

        // A missing dock is only remembered while something of it is left to recover or finish.
        private void Prune()
        {
            foreach (var dock in DockMap.Values.Where(d => !d.Present && IsIdle(d.Id)).ToList())
                DockMap.Remove(dock.Id);
            foreach (var beacon in BeaconMap.Values.Where(b => !b.Present && !ShipmentMap.Values.Any(s => s.Route.DestinationDockId == b.Id)).ToList())
                BeaconMap.Remove(beacon.Id);
        }
    }
}
