using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Access;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Logistics;
using RefinedStorageControl.Storage;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Beacon-Pads on the host: the window's clicks, loading a called drone at its far-away dock, and moving
    /// cargo between a landed drone and the pad's box. The box is an ordinary storage box of the game, so the
    /// game itself handles players' backpacks. Flights and saving are shared with docks.
    /// </summary>
    internal static class BeaconService
    {
        private const float LoadingTimeout = 60;
        private const string Locked = "This Beacon-Pad is locked. Ask its owner for the code.";

        /// <summary>What a player has picked at one pad. Kept in memory only: nothing is reserved until the call.</summary>
        private sealed class Order
        {
            public PlatformUserIdentifierAbs User;
            public Guid Dock;
            public readonly CargoHold Lines = new CargoHold();
            public bool Calling, Started;
            public float Deadline;
            public string Note = "";
        }

        private sealed class Visit
        {
            public LogisticsStore Store;
            public Beacon Beacon;
            public PlatformUserIdentifierAbs User;
            public Order Order;
            public string Actor => User.CombinedString;
        }

        private static readonly Dictionary<Guid, Order> Orders = new Dictionary<Guid, Order>();

        private static int AreaLimit => Config.RscSettings.Current.BeaconLoadedAreas;

        public static void Reset() => Orders.Clear();

        public static Vector3i Position(Beacon beacon) => new Vector3i(beacon.X, beacon.Y, beacon.Z);

        /// <summary>Runs one click in a pad's window and returns the window's new content.</summary>
        public static DockView Handle(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, Guid world, DockRequest request)
        {
            Visit visit;
            try { visit = Enter(player, user, pos, world); }
            catch (InvalidOperationException e) { return new DockView { Name = "Beacon-Pad", Message = e.Message }; }
            string message;
            try { message = Run(visit, request); }
            catch (InvalidOperationException e) { message = e.Message; }
            return Build(visit, request, message);
        }

        private static Visit Enter(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, Guid world)
        {
            DockEditorService.RequireReach(player, user, pos, world, "Beacon-Pad");
            var store = LogisticsFile.Require();
            var te = GameManager.Instance.World.GetTileEntity(pos) as TileEntityComposite;
            if (te?.Owner == null)
                throw new InvalidOperationException("This Beacon-Pad has no owner. Pick it up and place it again.");
            if (!NativeAccess.CanAccessStorage(te, user))
                throw new InvalidOperationException(Locked);
            if (!BlockIdentity.Beacons.TryResolve(pos, out var id, out string reason))
                throw new InvalidOperationException(reason);
            var beacon = store.GetBeacon(id) ?? store.AddBeacon(id, pos.x, pos.y, pos.z, te.Owner.CombinedString);
            if (!Orders.TryGetValue(id, out var order) || !order.Calling && !Equals(order.User, user))
                Orders[id] = order = new Order { User = user };
            return new Visit { Store = store, Beacon = beacon, User = user, Order = order };
        }

        private static string Run(Visit v, DockRequest q)
        {
            var order = v.Order;
            switch (q.Action)
            {
                case DockAction.Query:
                    return "";
                case DockAction.Cancel when order.Calling:
                    Stop(v.Store, order, "Cancelled.");
                    return order.Note;
                case DockAction.Cancel:
                    v.Store.Cancel(q.Id, v.Actor);
                    RscLog.Event("beacon", "call " + q.Id + " cancelled before departure");
                    return "Cancelled. The cargo and fuel stay at the base.";
                case DockAction.Recall:
                    v.Store.Recall(q.Id, v.Actor);
                    RscLog.Event("beacon", "call " + q.Id + " recalled");
                    return "The drone is turning back.";
                case DockAction.SendHome:
                    v.Store.SendHome(q.Id, v.Actor);
                    return "The drone leaves with everything in the pad's box.";
            }
            if (order.Calling || v.Store.VisitorOf(v.Beacon.Id) != null)
                throw new InvalidOperationException("A drone is already on this job.");
            switch (q.Action)
            {
                case DockAction.Choose:
                    v.Store.Require(q.Id, v.Actor, DigitalPermission.Deposit);
                    if (order.Dock != q.Id)
                        Empty(order.Lines);
                    order.Dock = q.Id;
                    order.Note = "";
                    return "";
                case DockAction.Load:
                    var entry = Stock(v, out _).FirstOrDefault(e => CargoStack.FingerprintOf(e.Key) == q.Item)
                        ?? throw new InvalidOperationException("That item is no longer in storage.");
                    return Add(order, entry, q.Count > 0 ? q.Count : entry.Sample.ItemClass.MaxCount) > 0 ? "" : "The drone cannot carry more of that.";
                case DockAction.LoadList:
                    return AddList(v, q.Id);
                case DockAction.Unload:
                    int slot = DockEditorService.Slot(order.Lines, q);
                    order.Lines.Take(slot, order.Lines.Stacks[slot].Count);
                    return "";
                case DockAction.UnloadAll:
                    Empty(order.Lines);
                    return "";
                case DockAction.Call:
                    var dock = v.Store.Require(order.Dock, v.Actor, DigitalPermission.Deposit);
                    CheckReady(v.Store, dock, v.Beacon, v.Actor);
                    order.Calling = true;
                    order.Started = false;
                    order.Deadline = Time.realtimeSinceStartup + LoadingTimeout;
                    order.Note = "Loading the drone at " + dock.Label + ".";
                    return "";
                default:
                    throw new InvalidOperationException("A Beacon-Pad cannot do that.");
            }
        }

        private static void Empty(CargoHold hold)
        {
            while (!hold.IsEmpty)
                hold.Take(0, hold.Stacks[0].Count);
        }

        // Picks up to `wanted`, but never more than storage has beyond what is already picked.
        private static int Add(Order order, TransferService.Entry entry, int wanted)
        {
            long picked = order.Lines.Stacks.Where(s => s.Key == entry.Key).Sum(s => (long)s.Count);
            int count = (int)Math.Min(wanted, entry.Count - picked);
            return count <= 0 ? 0 : order.Lines.Add(DockCargo.Create(entry.Sample, count), DockService.Rules.CourierSlots);
        }

        private static string AddList(Visit v, Guid id)
        {
            var saved = LoadoutFile.Store?.Get(v.Actor, id) ?? throw new InvalidOperationException("That loadout is gone.");
            var stock = Stock(v, out string reason);
            if (reason.Length > 0)
                throw new InvalidOperationException(reason);
            var missing = new List<string>();
            foreach (var line in saved.Lines)
            {
                var entry = stock.FirstOrDefault(e => e.Key == line.Item.Key);
                int added = entry == null ? 0 : Add(v.Order, entry, line.Target);
                if (added < line.Target)
                    missing.Add(line.Target - added + " x " + (ItemKeys.ToItemValue(line.Item.Key)?.ItemClass?.GetLocalizedItemName() ?? "unknown item"));
            }
            return missing.Count == 0 ? "The whole list is on the order." : "Not on the order: " + string.Join(", ", missing) + ".";
        }

        private static void CheckReady(LogisticsStore store, Dock dock, Beacon beacon, string actor)
        {
            if (AreaLimit == 0)
                throw new InvalidOperationException("The host has turned off Beacon-Pad calls.");
            store.CheckCall(dock.Id, beacon.Id, actor, DockService.Rules.Plan(dock, beacon));
            if (!dock.Staging.IsEmpty || DockService.IsLoading(dock.Id) || Orders.Values.Any(o => o.Calling && o.Started && o.Dock == dock.Id))
                throw new InvalidOperationException("That dock's courier bay is not empty. Its cargo is meant for another flight.");
        }

        /// <summary>
        /// Lists what the chosen dock's network holds for this player. Asking keeps the base loaded on the host.
        /// </summary>
        /// <param name="v">The player's visit.</param>
        /// <param name="reason">Why there is nothing to show yet, or an empty text.</param>
        private static List<TransferService.Entry> Stock(Visit v, out string reason)
        {
            var none = new List<TransferService.Entry>();
            reason = "";
            var dock = v.Store.Get(v.Order.Dock);
            if (dock?.Present != true || !dock.Acl.Has(v.Actor, DigitalPermission.Deposit))
            {
                reason = "Choose a dock.";
                return none;
            }
            if (!Reach(dock, out _, out reason))
                return none;
            if (TransferService.TryList(v.User, DockService.Position(dock), out var entries, out reason))
            {
                reason = "";
                return entries.Where(e => DockCargo.Allows(e.Sample)).ToList();
            }
            return none;
        }

        // Loads a far-away dock's area and resolves its network. The reason says what is still missing.
        private static bool Reach(Dock dock, out TransferService.Network net, out string reason)
        {
            net = null;
            reason = "";
            var pos = DockService.Position(dock);
            if (AreaLimit == 0)
                reason = "The host has turned off Beacon-Pad calls.";
            else if (!RemoteArea.Hold(pos, AreaLimit))
                reason = "The host is busy with other calls. This one waits its turn.";
            else if (!DockService.Settled(dock.Id))
                reason = "Contacting " + dock.Label + "...";
            else
                try
                {
                    net = DockService.RequireSendingNetwork(pos);
                }
                catch (InvalidOperationException e)
                {
                    reason = e.Message;
                }
            return net != null;
        }

        /// <summary>Moves calls and landed drones along. Runs once per second, after the flights.</summary>
        public static void Step(LogisticsStore store)
        {
            foreach (var pair in Orders.Where(o => o.Value.Calling).ToList())
                Prepare(store, store.GetBeacon(pair.Key), pair.Value);
            foreach (var flight in store.Shipments.Where(s => store.GetBeacon(s.Route.DestinationDockId) != null).ToList())
            {
                // A dock that is powered through its network can only charge its courier while it is loaded.
                if (flight.Phase == ShipmentPhase.Charging && store.Get(flight.Route.SourceDockId) is Dock dock)
                    RemoteArea.Hold(DockService.Position(dock), AreaLimit);
                else if (flight.Phase == ShipmentPhase.Landed)
                    Serve(store, flight, store.GetBeacon(flight.Route.DestinationDockId));
            }
            foreach (var beacon in store.Beacons.Where(b => b.Present && BlockIdentity.Beacons.Peek(Position(b)) == b.Id))
            {
                var visitor = store.VisitorOf(beacon.Id);
                var look = visitor == null ? DockService.Look.None : DockService.Look.Busy;
                if (visitor?.Phase == ShipmentPhase.Landed || visitor?.Phase == ShipmentPhase.Outbound && visitor.Remaining <= DockService.LandingSeconds)
                    look |= DockService.Look.Visitor;
                DockService.Publish(Position(beacon), look);
            }
        }

        // Loads the ordered items into the dock's courier bay like a player at the dock would, then launches.
        private static void Prepare(LogisticsStore store, Beacon beacon, Order order)
        {
            var dock = store.Get(order.Dock);
            string actor = order.User.CombinedString;
            try
            {
                if (beacon?.Present != true || dock?.Present != true)
                    throw new InvalidOperationException("The call ended: the dock or the Beacon-Pad is gone.");
                if (!Reach(dock, out var net, out string reason))
                {
                    if (Time.realtimeSinceStartup > order.Deadline)
                        throw new InvalidOperationException("The call ended. " + reason);
                    order.Note = reason;
                    return;
                }
                if (!order.Started)
                {
                    CheckReady(store, dock, beacon, actor);
                    order.Started = true;
                    order.Note = "Loading the drone at " + dock.Label + ".";
                    if (!order.Lines.IsEmpty)
                        DockService.QueueLoad(dock, order.User, order.Lines.Stacks.Select(s => (s.Key, s.Count)).ToList());
                }
                if (DockService.IsLoading(dock.Id))
                    return;
                string shortage = order.Lines.IsEmpty ? "" : DockService.LoadNote(dock.Id);
                if (!order.Lines.IsEmpty && dock.Staging.IsEmpty)
                    throw new InvalidOperationException("Nothing could be loaded. " + shortage);
                var plan = DockService.Rules.Plan(dock, beacon);
                store.CheckCall(dock.Id, beacon.Id, actor, plan);
                var fuel = DockService.TakeFuel(net, order.User, DockEditorService.Fuel(DockService.Position(dock)), plan.Fuel);
                var flight = store.LaunchToBeacon(dock.Id, beacon.Id, actor, plan, fuel);
                RscLog.Event("beacon", "call " + flight.Id + " from dock " + dock.Id + " to pad " + beacon.Id + ": " + flight.Sent
                    + " items, fuel " + plan.Fuel);
                Empty(order.Lines);
                order.Calling = false;
                order.Note = shortage;
            }
            catch (InvalidOperationException e)
            {
                Stop(store, order, e.Message);
            }
        }

        // Ends a call that has not launched. Loaded items go back to storage; any that cannot stay in the
        // dock's courier bay, where they are saved and can be put back by hand.
        private static void Stop(LogisticsStore store, Order order, string note)
        {
            var dock = store.Get(order.Dock);
            if (order.Started && dock?.Present == true)
            {
                DockService.StopLoad(dock.Id);
                for (int i = dock.Staging.Stacks.Count - 1; i >= 0; i--)
                    if (DockEditorService.Unload(store, dock, order.User, i) != null)
                    {
                        note += " Some cargo is still in the courier bay of " + dock.Label + ".";
                        break;
                    }
            }
            order.Calling = order.Started = false;
            order.Note = note;
        }

        /// <summary>Unloads a landed drone into the pad's box, and loads the box when its wait is over.</summary>
        private static void Serve(LogisticsStore store, Shipment flight, Beacon beacon)
        {
            var pos = Position(beacon);
            bool leaving = flight.Remaining <= 0;
            var world = GameManager.Instance.World;
            if (world.GetChunkFromWorldPos(pos) == null)
            {
                if (leaving) // nobody is there, so its box has to be loaded first
                    RemoteArea.Hold(pos, Math.Max(1, AreaLimit));
                return;
            }
            // While a player has the box open, their game would overwrite what the host changes.
            if (BlockIdentity.Beacons.Peek(pos) != beacon.Id || !ContainerProvider.TryResolve(world, pos, out var box, out _) || box.InUse)
                return;
            if (!leaving)
            {
                store.UnloadAtBeacon(flight, cargo => DockCargo.TryItem(cargo, out var item) ? cargo.Count - box.Insert(item, cargo.Count) : 0);
                return;
            }
            bool home = store.Get(flight.Route.SourceDockId)?.Present == true;
            store.DepartBeacon(flight, hold =>
            {
                if (home) // without a home the drone brings nothing more into trouble
                    Collect(box, hold);
            });
            RscLog.Event("beacon", "call " + flight.Id + " leaves the pad with " + flight.Sent + " items");
        }

        // Slots the player has locked in the box stay, and so does anything that may not fly.
        private static void Collect(ContainerProvider box, CargoHold hold)
        {
            int slots = DockService.Rules.CourierSlots;
            bool changed = false;
            for (int i = 0; i < box.Grid.Length; i++)
            {
                var stack = box.Grid[i];
                if (GridEndpoint.IsEmpty(stack) || box.SlotLocked(i) || !DockCargo.Allows(stack.itemValue))
                    continue;
                int added = hold.Add(DockCargo.Create(stack.itemValue, stack.count), slots);
                if (added == 0)
                    continue;
                box.Take(i, added);
                changed = true;
            }
            if (changed)
                box.MarkModified();
        }

        private static DockView Build(Visit v, DockRequest q, string message)
        {
            var order = v.Order;
            var rules = DockService.Rules;
            var view = new DockView { Name = "Beacon-Pad", Available = true, Message = message };
            var flight = v.Store.VisitorOf(v.Beacon.Id);
            var homebound = v.Store.Shipments.FirstOrDefault(s => s.Route.DestinationDockId == v.Beacon.Id && s != flight);
            var dock = v.Store.Get(order.Dock);
            bool idle = flight == null && !order.Calling;
            view.CanSend = idle;
            if (flight != null)
            {
                view.Shipment = flight.Id;
                view.CanCancel = flight.Phase == ShipmentPhase.Charging;
                view.CanRecall = flight.Phase == ShipmentPhase.Outbound;
                view.CanSendHome = flight.Phase == ShipmentPhase.Landed && flight.Remaining > 0;
                view.Courier = DockEditorService.Describe(v.Store, flight, DockService.Powered(v.Store.Get(flight.Route.SourceDockId)));
                if (flight.Phase == ShipmentPhase.Landed && !flight.Cargo.IsEmpty)
                    view.Courier += "Make room in the pad's box to unload the rest.";
            }
            else if (order.Calling)
                view.CanCancel = true;
            view.Status = homebound == null ? "" : "Last drone: " + DockEditorService.Describe(v.Store, homebound, true);

            DockEditorService.Fill(view[DockList.Routes], q.Starts[(int)DockList.Routes],
                v.Store.Docks.Where(d => d.Present && d.Acl.Has(v.Actor, DigitalPermission.Deposit)).OrderBy(d => rules.Plan(d, v.Beacon).Distance),
                d => new DockRow { Id = d.Id, Marked = d.Id == order.Dock, Label = d.Label + "  |  " + Trip(v.Store, d, rules.Plan(d, v.Beacon)) });
            if (view[DockList.Routes].Total == 0)
                view.Courier = "You have no dock to call. Build a Drone Dock, or ask a dock's owner for access.";
            DockEditorService.Fill(view[DockList.Bay], q.Starts[(int)DockList.Bay], order.Lines.Stacks.Select(DockEditorService.CargoRow), r => r);
            if (!idle)
            {
                if (order.Calling)
                    view.Courier = order.Note;
                return view;
            }
            var stock = Stock(v, out string reason);
            view.OnNetwork = reason.Length == 0;
            view.Courier = view.Courier.Length > 0 ? view.Courier : reason.Length > 0 ? reason
                : order.Note.Length > 0 ? order.Note : "Click items to order them, then call the drone. It can also come empty.";
            DockEditorService.Fill(view[DockList.Stock], q.Starts[(int)DockList.Stock], stock.Where(e => q.Search.Length == 0
                    || e.Sample.ItemClass.GetLocalizedItemName().IndexOf(q.Search, StringComparison.OrdinalIgnoreCase) >= 0),
                e => new DockRow { Item = CargoStack.FingerprintOf(e.Key), Label = DockCargo.Label(DockCargo.Create(e.Sample, e.Count)) });
            DockEditorService.Fill(view[DockList.Saved], q.Starts[(int)DockList.Saved], LoadoutFile.Store?.List(v.Actor) ?? new Loadouts.LoadoutProfile[0],
                p => new DockRow { Id = p.Id, Label = p.Name + " (" + p.Lines.Count + ")" });
            view.CanCall = dock != null && view.OnNetwork && v.Store.CourierOf(dock.Id) == null && rules.Plan(dock, v.Beacon).InRange;
            return view;
        }

        private static string Trip(LogisticsStore store, Dock dock, FlightPlan plan) =>
            !plan.InRange ? "out of range" : store.CourierOf(dock.Id) != null ? "drone is out"
            : Math.Round(plan.Distance) + " m, " + DockEditorService.Time(plan.ChargeSeconds + plan.TravelSeconds) + ", fuel " + plan.Fuel + " both ways";
    }
}
