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
    /// Answers the dock window on the host. The player and dock come from the live world and the network
    /// sender, never from the request, and every click is checked again when it arrives.
    /// </summary>
    internal static class DockEditorService
    {
        private const int HistoryRows = 3;
        public const float Reach = 8f;

        /// <summary>One request's checked context.</summary>
        private sealed class Visit
        {
            public LogisticsStore Store;
            public Dock Dock;
            public PlatformUserIdentifierAbs User;
            public EntityPlayer Player;
            public Vector3i Pos;
            public string Actor => User.CombinedString;
            public bool Can(DigitalPermission permission) => Dock.Acl.Has(Actor, permission);
        }

        /// <summary>Runs one click and returns the window's new content.</summary>
        public static DockView Handle(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, Guid world, DockRequest request)
        {
            if (RscBlocks.TryGetRole(GameManager.Instance?.World?.GetBlock(pos).Block, out var role, out _) && role == NodeKind.Beacon)
                return BeaconService.Handle(player, user, pos, world, request);
            Visit visit;
            try { visit = Enter(player, user, pos, world); }
            catch (InvalidOperationException e) { return new DockView { Message = e.Message }; }
            string message;
            try { message = Run(visit, request); }
            catch (InvalidOperationException e) { message = e.Message; }
            return Build(visit, request, message);
        }

        private static Visit Enter(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, Guid world)
        {
            RequireReach(player, user, pos, world, "dock");
            var store = LogisticsFile.Require();
            if (!BlockIdentity.Docks.TryResolve(pos, out var id, out string reason))
                throw new InvalidOperationException(reason);
            if (store.Get(id) == null)
            {
                // Placed without a known player, or the logistics file is older than the world.
                if (!DeviceInspection.MayConfigure(user, pos, NodeKind.Dock, out reason))
                    throw new InvalidOperationException("This dock has no owner yet. " + reason);
                DockService.Register(store, id, pos, user.CombinedString);
            }
            return new Visit { Store = store, Dock = store.Get(id), User = user, Player = player, Pos = pos };
        }

        /// <summary>Checks that a request comes from a live player standing at the block it is about.</summary>
        public static void RequireReach(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, Guid world, string what)
        {
            var native = GameManager.Instance?.World;
            if (!ConnectionManager.Instance.IsServer || native == null || user == null || player == null || native.GetEntity(player.entityId) != player
                || DiskFile.Store?.WorldId != world || !(Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * .5f) <= Reach))
                throw new InvalidOperationException("Stand next to the " + what + " to use it.");
        }

        private static string Run(Visit v, DockRequest q)
        {
            var store = v.Store;
            var dock = v.Dock;
            switch (q.Action)
            {
                case DockAction.Query:
                    return "";
                case DockAction.Load:
                    Require(v, DigitalPermission.Deposit);
                    var entry = Stock(v).FirstOrDefault(e => CargoStack.FingerprintOf(e.Key) == q.Item)
                        ?? throw new InvalidOperationException("That item is no longer in storage.");
                    DockService.QueueLoad(dock, v.User, new[] { (entry.Key, Math.Min(q.Count > 0 ? q.Count : entry.Sample.ItemClass.MaxCount, entry.Count)) });
                    return "";
                case DockAction.LoadList:
                    Require(v, DigitalPermission.Deposit);
                    var saved = LoadoutFile.Store?.Get(v.Actor, q.Id) ?? throw new InvalidOperationException("That loadout is gone.");
                    DockService.QueueLoad(dock, v.User, saved.Lines.Select(l => (l.Item.Key, l.Target)));
                    return "Loading the saved list.";
                case DockAction.Unload:
                    Require(v, DigitalPermission.Deposit);
                    store.RequireOpenBay(dock.Id);
                    DockService.StopLoad(dock.Id);
                    return Unload(store, dock, v.User, Slot(dock.Staging, q)) ?? "Back in storage.";
                case DockAction.UnloadAll:
                    Require(v, DigitalPermission.Deposit);
                    store.RequireOpenBay(dock.Id);
                    DockService.StopLoad(dock.Id);
                    for (int i = dock.Staging.Stacks.Count - 1; i >= 0; i--)
                        if (Unload(store, dock, v.User, i) is string problem)
                            return problem;
                    return "Everything is back in storage.";
                case DockAction.Send:
                    return Send(v, q.Id);
                case DockAction.Cancel:
                    store.Cancel(q.Id, v.Actor);
                    RscLog.Event("dock", "shipment " + q.Id + " cancelled before departure");
                    return "Cancelled. The cargo and fuel are back in the courier bay.";
                case DockAction.Recall:
                    if (store.Shipments.FirstOrDefault(s => s.Id == q.Id)?.Phase == ShipmentPhase.Landed)
                    {
                        store.SendHome(q.Id, v.Actor);
                        return "The drone leaves the Beacon-Pad with the cargo in it.";
                    }
                    store.Recall(q.Id, v.Actor);
                    RscLog.Event("dock", "shipment " + q.Id + " recalled");
                    return "The courier is coming back with what it still carries. Its fuel is spent.";
                case DockAction.Approve:
                    if (!Sources(v).Any(d => d.Id == q.Id))
                        throw new InvalidOperationException("You can only accept docks you or your allies own.");
                    var route = store.Approve(q.Id, dock.Id, v.Actor);
                    RscLog.Event("dock", "route " + route.ApprovalId + " approved from dock " + q.Id + " to " + dock.Id);
                    return "Deliveries from that dock are accepted here.";
                case DockAction.Revoke:
                    store.Revoke(q.Id, dock.Id, v.Actor);
                    RscLog.Event("dock", "route from dock " + q.Id + " to " + dock.Id + " withdrawn");
                    return "Deliveries from that dock are no longer accepted here.";
                case DockAction.Rename:
                    store.Rename(dock.Id, v.Actor, q.Text);
                    return "Name saved.";
                case DockAction.SetOperator:
                    if (!People(v).Any(p => p.Text == q.Text))
                        throw new InvalidOperationException("That player is no longer listed.");
                    store.SetOperator(dock.Id, v.Actor, q.Text, q.Slot == 1 ? DigitalAcl.DefaultGrant : DigitalPermission.None);
                    return q.Slot == 1 ? "This player can now send from this dock and take its cargo." : "Access removed.";
                case DockAction.Drop:
                    Require(v, DigitalPermission.Withdraw);
                    return Drop(v, q);
                case DockAction.Recover:
                    long moved = store.Recover(dock.Id, v.Actor, IsAdmin(v.User), DockService.Rules.BufferSlots);
                    RscLog.Event("dock", "dock " + dock.Id + " recovered " + moved + " items");
                    return moved > 0 ? "Recovered " + moved + " items into incoming cargo." : "Nothing recovered. Make room in incoming cargo first.";
                default:
                    throw new InvalidOperationException("Unknown dock action.");
            }
        }

        private static void Require(Visit v, DigitalPermission permission) => v.Store.Require(v.Dock.Id, v.Actor, permission);

        public static int Slot(CargoHold hold, DockRequest q)
        {
            if (q.Slot >= hold.Stacks.Count || hold.Stacks[q.Slot].Fingerprint != q.Item)
                throw new InvalidOperationException("That cargo has changed. Try again.");
            return q.Slot;
        }

        /// <summary>Moves one slot of the courier bay back into storage.</summary>
        /// <returns>Null on success, otherwise what is still in the bay and why.</returns>
        public static string Unload(LogisticsStore store, Dock dock, PlatformUserIdentifierAbs user, int slot)
        {
            var cargo = dock.Staging.Stacks[slot];
            var pos = DockService.Position(dock);
            if (!TransferService.TryResolveNetwork(pos, out var net, out string reason))
                return "Still in the courier bay: " + reason + ".";
            if (!DockCargo.TryItem(cargo, out var item))
                return "This game does not know '" + cargo.ItemName + "'. It is kept here.";
            var result = TransferService.DepositCore(net, user, null, item, cargo.Count, "dock " + pos);
            if (result.Moved > 0)
            {
                dock.Staging.Take(slot, result.Moved);
                store.Dirty = true;
            }
            return result.Moved == cargo.Count ? null : "Still in the courier bay: " + result.Reason + ".";
        }

        private static string Send(Visit v, Guid destination)
        {
            Require(v, DigitalPermission.Deposit);
            if (DockService.IsLoading(v.Dock.Id))
                throw new InvalidOperationException("Still loading. Wait a moment.");
            var target = v.Store.Get(destination) ?? throw new InvalidOperationException("That dock is gone.");
            var plan = DockService.Rules.Plan(v.Dock, target);
            v.Store.CheckLaunch(v.Dock.Id, destination, plan);
            var net = DockService.RequireSendingNetwork(v.Pos);
            var fuel = DockService.TakeFuel(net, v.User, Fuel(v.Pos), plan.Fuel);
            var shipment = v.Store.Launch(v.Dock.Id, destination, v.Actor, plan, fuel);
            RscLog.Event("dock", "shipment " + shipment.Id + " started from dock " + v.Dock.Id + " to " + destination + ": " + shipment.Sent
                + " items, fuel " + plan.Fuel);
            return "The courier is charging and leaves in about " + Time(plan.ChargeSeconds) + ".";
        }

        // The fuel item is a block property, so it can be changed without code.
        public static ItemValue Fuel(Vector3i pos)
        {
            string name = GameManager.Instance.World.GetBlock(pos).Block.Properties.GetString("RscFuelItem");
            var item = ItemClass.GetItem(name);
            if (item?.ItemClass == null || item.IsEmpty())
                throw new InvalidOperationException("The fuel item '" + name + "' in blocks.xml does not exist.");
            return item;
        }

        private static string Drop(Visit v, DockRequest q)
        {
            int slot = Slot(v.Dock.Buffer, q);
            if (!DockCargo.TryItem(v.Dock.Buffer.Stacks[slot], out var item))
                throw new InvalidOperationException("This game does not know that item. It is kept here.");
            var cargo = v.Dock.Buffer.Take(slot, v.Dock.Buffer.Stacks[slot].Count);
            v.Store.Dirty = true;
            Drops.Drop(item, cargo.Count, v.Player.position + Vector3.up * 0.5f);
            RscLog.Event("dock", "dock " + v.Dock.Id + " dropped " + cargo.Count + "x '" + cargo.ItemName + "' for a player");
            return "Dropped at your feet: " + DockCargo.Label(cargo) + ".";
        }

        private static bool IsAdmin(PlatformUserIdentifierAbs user) =>
            GameManager.Instance.adminTools?.Users.GetUserPermissionLevel(user) == 0;

        private static List<TransferService.Entry> Stock(Visit v) =>
            TransferService.TryList(v.User, v.Pos, out var entries, out _)
                ? entries.Where(e => DockCargo.Allows(e.Sample)).ToList() : new List<TransferService.Entry>();

        // Docks this player may accept deliveries from: ones they can send from, ones an ally owns, and accepted ones.
        private static List<Dock> Sources(Visit v)
        {
            var me = GameManager.Instance.persistentPlayers?.GetPlayerData(v.User);
            bool Ally(Dock d) => me != null && PlatformUserIdentifierAbs.FromCombinedString(d.Acl.OwnerId, false) is PlatformUserIdentifierAbs owner && me.IsAlly(owner);
            return v.Store.Docks.Where(d => d.Present && d.Id != v.Dock.Id
                && (d.Acl.Has(v.Actor, DigitalPermission.Deposit) || Accepted(v, d.Id) || Ally(d))).OrderBy(d => d.Label, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static bool Accepted(Visit v, Guid source) =>
            v.Store.Routes.Any(r => r.SourceDockId == source && r.DestinationDockId == v.Dock.Id);

        private static List<DockRow> People(Visit v)
        {
            var online = GameManager.Instance.World.Players.list
                .Select(p => GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(p.entityId)?.PrimaryId?.CombinedString);
            return v.Dock.Acl.Entries.Keys.Concat(online).Where(id => id != null && id != v.Dock.Acl.OwnerId).Distinct()
                .Select(id => new DockRow { Text = id, Label = CabinetService.NameOf(id), Marked = v.Dock.Acl.Has(id, DigitalPermission.Deposit) }).ToList();
        }

        private static DockView Build(Visit v, DockRequest q, string message)
        {
            var dock = v.Dock;
            var rules = DockService.Rules;
            bool send = v.Can(DigitalPermission.Deposit), take = v.Can(DigitalPermission.Withdraw), configure = v.Can(DigitalPermission.Configure);
            var view = new DockView { Name = dock.Label, Message = message };
            string owner = CabinetService.NameOf(dock.Acl.OwnerId);
            if (!send && !take && !configure)
            {
                view.Message = message.Length > 0 ? message : "This dock belongs to " + owner + ". Ask them for access.";
                return view;
            }
            bool networked = TransferService.TryResolveNetwork(v.Pos, out var net, out string reason);
            view.Available = true;
            view.CanSend = send;
            view.CanConfigure = configure;
            view.OnNetwork = networked && net.Tier == ControllerTier.Advanced;
            view.Status = "Owner: " + owner + "  |  " + (DockService.Powered(dock) ? "Powered" : "No power") + "  |  "
                + (view.OnNetwork ? "Sends and receives" : networked ? "Receives only: sending needs an advanced controller" : "Receives only: " + reason);
            view.Recoverable = v.Store.Recoverable(v.Actor, IsAdmin(v.User)).Sum(h => h.Units);

            var courier = v.Store.CourierOf(dock.Id);
            if (courier == null)
                view.Courier = DockService.IsLoading(dock.Id) ? "Loading..." : "Courier ready. " + DockService.LoadNote(dock.Id);
            else
            {
                view.Shipment = courier.Id;
                view.CanCancel = courier.Phase == ShipmentPhase.Charging;
                view.CanRecall = courier.Phase == ShipmentPhase.Outbound || courier.Phase == ShipmentPhase.Unloading || courier.Phase == ShipmentPhase.Landed;
                view.Courier = Describe(v.Store, courier, DockService.Powered(dock));
            }
            var incoming = v.Store.Shipments.Where(s => s.Route.DestinationDockId == dock.Id && s.Phase == ShipmentPhase.Outbound).ToList();
            view.Incoming = (incoming.Count == 0 ? "" : incoming.Count + " on the way, next in " + Time(incoming.Min(s => s.Remaining)) + ". ")
                + DockService.StoreNote(dock.Id);
            view.History = string.Join("\n", v.Store.History.Where(h => h.Source == dock.Id || h.Destination == dock.Id).Reverse().Take(HistoryRows).Select(Describe));

            if (send)
            {
                FillStock(view, q, Stock(v));
                Fill(view[DockList.Routes], q.Starts[(int)DockList.Routes],
                    v.Store.Routes.Where(r => r.SourceDockId == dock.Id).Select(r => v.Store.Get(r.DestinationDockId)).Where(d => d?.Present == true),
                    d => { var plan = rules.Plan(dock, d); return new DockRow { Id = d.Id, Marked = plan.InRange, Label = d.Label,
                        Text = plan.InRange ? Math.Round(plan.Distance) + " m, " + Time(plan.TravelSeconds) + ", fuel " + plan.Fuel : "out of range" }; });
                Fill(view[DockList.Saved], q.Starts[(int)DockList.Saved], LoadoutFile.Store?.List(v.Actor) ?? new Loadouts.LoadoutProfile[0],
                    p => new DockRow { Id = p.Id, Label = p.Name + " (" + p.Lines.Count + ")" });
            }
            Fill(view[DockList.Bay], q.Starts[(int)DockList.Bay], dock.Staging.Stacks.Select(CargoRow), r => r);
            Fill(view[DockList.Buffer], q.Starts[(int)DockList.Buffer], dock.Buffer.Stacks.Select(CargoRow), r => r);
            if (configure)
            {
                Fill(view[DockList.Sources], q.Starts[(int)DockList.Sources], Sources(v), d => new DockRow { Id = d.Id, Marked = Accepted(v, d.Id),
                    Label = d.Label + " (" + CabinetService.NameOf(d.Acl.OwnerId) + ")" });
                Fill(view[DockList.People], q.Starts[(int)DockList.People], People(v), r => r);
            }
            return view;
        }

        // Equal items are shown as one entry, however many slots they took.
        private static string Describe(FlightRecord flight) => flight.Text + ":\n    " + string.Join(", ", flight.Manifest
            .GroupBy(c => c.Fingerprint).Select(g => DockCargo.Label(g.First(), g.Sum(c => c.Count))));

        public static DockRow CargoRow(CargoStack cargo, int slot) =>
            new DockRow { Slot = slot, Item = cargo.Fingerprint, Label = DockCargo.Label(cargo) };

        /// <summary>Fills the list of items in storage, for the dock and the Beacon-Pad.</summary>
        /// <param name="view">View to fill.</param>
        /// <param name="q">Request with the search text and the page.</param>
        /// <param name="stock">Items in storage.</param>
        public static void FillStock(DockView view, DockRequest q, IEnumerable<TransferService.Entry> stock) =>
            Fill(view[DockList.Stock], q.Starts[(int)DockList.Stock], stock.Where(e => q.Search.Length == 0
                    || e.Sample.ItemClass.GetLocalizedItemName().IndexOf(q.Search, StringComparison.OrdinalIgnoreCase) >= 0),
                e => new DockRow { Item = CargoStack.FingerprintOf(e.Key), Slot = e.Count, Label = DockCargo.Label(DockCargo.Create(e.Sample, e.Count)) });

        public static void Fill<T>(DockPage page, int start, IEnumerable<T> items, Func<T, DockRow> row)
        {
            var all = items.ToList();
            page.Total = all.Count;
            page.Start = Math.Min(start / page.Size, Math.Max(0, (all.Count - 1) / page.Size)) * page.Size;
            page.Rows = all.Skip(page.Start).Take(page.Size).Select(row).ToArray();
        }

        public static string Describe(LogisticsStore store, Shipment s, bool powered)
        {
            string target = store.Get(s.Route.DestinationDockId)?.Label
                ?? (store.GetBeacon(s.Route.DestinationDockId) != null ? "a Beacon-Pad" : "a lost dock");
            string cargo = s.Cargo.Units + " of " + s.Sent + " items on board. ";
            switch (s.Phase)
            {
                case ShipmentPhase.Charging: return powered ? "Charging for " + target + ": leaves in " + Time(s.Remaining) + "." : "Charging is paused: no power.";
                case ShipmentPhase.Outbound: return "Flying to " + target + ": arrives in " + Time(s.Remaining) + ". " + cargo;
                case ShipmentPhase.Landed: return s.Remaining > 0 ? "On the Beacon-Pad: leaves in " + Time(s.Remaining) + ". " + (s.Cargo.IsEmpty ? "" : cargo)
                    : "About to leave the Beacon-Pad.";
                case ShipmentPhase.Returning: return "Coming back: arrives in " + Time(s.Remaining) + ". " + cargo;
                default: return "Waiting at " + (s.Phase == ShipmentPhase.Unloading ? target : "home") + ". " + cargo + store.Waiting(s);
            }
        }

        public static string Time(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Ceiling(seconds));
            return t.TotalMinutes >= 1 ? (int)t.TotalMinutes + " min " + t.Seconds + " s" : t.Seconds + " s";
        }
    }
}
