using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Logistics;
using RefinedStorageControl.Storage;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Runs all docks once per second on the host: flights, unloading, loading jobs and what clients see.
    /// Works from the save file, so docks in unloaded chunks keep sending and receiving (DRONE-D2).
    /// </summary>
    internal static class DockService
    {
        /// <summary>State other players' games need, kept in the block's meta2 bits.</summary>
        [Flags]
        public enum Look { None = 0, CourierAway = 1, Visitor = 2, Busy = 4 }

        /// <summary>Items a player asked to load. Loading takes several seconds, because the network limits transfers.</summary>
        private sealed class LoadJob
        {
            public PlatformUserIdentifierAbs User;
            public readonly List<(ItemKey Key, int Count)> Lines = new List<(ItemKey, int)>();
        }

        private const double StepSeconds = 1, SettleSeconds = 3;
        public const double LandingSeconds = 5;
        private const int MissesBeforeGone = 3, StacksPerStep = 2, MaxQueuedLines = 256;
        private static readonly Dictionary<Guid, double> LoadedFor = new Dictionary<Guid, double>();
        private static readonly Dictionary<Guid, int> Misses = new Dictionary<Guid, int>();
        private static readonly Dictionary<Guid, LoadJob> Loads = new Dictionary<Guid, LoadJob>();
        private static readonly Dictionary<Guid, string> LoadNotes = new Dictionary<Guid, string>(), StoreNotes = new Dictionary<Guid, string>();
        private static readonly Dictionary<Vector3i, string> Placed = new Dictionary<Vector3i, string>();
        private static double _elapsed;

        /// <summary>When the flights last moved on. Their remaining time counts from here.</summary>
        public static float SteppedAt { get; private set; }
        private static string _lastFault;

        public static FreightRules Rules
        {
            get
            {
                var s = Config.RscSettings.Current;
                return new FreightRules { CourierSlots = s.DockCourierSlots, BufferSlots = s.DockBufferSlots, MaxRange = s.DockMaxRange,
                    BlocksPerSecond = s.DockBlocksPerSecond, ChargeSecondsPer100 = s.DockChargeSecondsPer100, FuelPer100 = s.DockFuelPer100 };
            }
        }

        public static void Reset()
        {
            LoadedFor.Clear(); Misses.Clear(); Loads.Clear(); LoadNotes.Clear(); StoreNotes.Clear(); Placed.Clear();
            RemoteArea.Reset();
            BeaconService.Reset();
            DockMarkService.Reset();
            _elapsed = 0;
            _lastFault = null;
        }

        /// <summary>Remembers who placed a dock; it is registered on the next step, once its ID exists.</summary>
        public static void OnPlaced(Vector3i pos, PlatformUserIdentifierAbs by)
        {
            if (ConnectionManager.Instance.IsServer && by != null)
                Placed[pos] = by.CombinedString;
        }

        public static Vector3i Position(Dock dock) => new Vector3i(dock.X, dock.Y, dock.Z);

        /// <summary>What the last loading job could not get, or an empty text.</summary>
        public static string LoadNote(Guid id) => LoadNotes.TryGetValue(id, out var note) ? note : "";

        /// <summary>Why incoming cargo is not being stored, or an empty text.</summary>
        public static string StoreNote(Guid id) => StoreNotes.TryGetValue(id, out var note) ? note : "";

        public static bool IsLoading(Guid id) => Loads.ContainsKey(id);

        public static void Tick()
        {
            RemoteArea.Tick();
            _elapsed += Time.deltaTime; // stands still while the game is paused
            var store = LogisticsFile.Store;
            if (store == null || _elapsed < StepSeconds)
                return;
            double seconds = _elapsed;
            _elapsed = 0;
            SteppedAt = Time.time;
            Guard(() => Step(store, seconds));
        }

        // One bad dock must not stop the other docks or the rest of the host's work, nor fill the log every second.
        private static void Guard(Action run)
        {
            try
            {
                run();
            }
            catch (Exception e)
            {
                if (_lastFault != e.Message)
                    RscLog.Error("dock step failed: " + e);
                _lastFault = e.Message;
            }
        }

        private static void Step(LogisticsStore store, double seconds)
        {
            foreach (var pair in Placed.ToList())
            {
                Placed.Remove(pair.Key);
                if (BlockIdentity.Docks.TryResolve(pair.Key, out var id, out string reason))
                    Register(store, id, pair.Key, pair.Value);
                else
                    RscLog.Warning("dock at " + pair.Key + " not registered: " + reason);
            }
            var ready = new List<Dock>();
            foreach (var dock in store.Docks.ToList())
                if (Verify(BlockIdentity.Docks, dock.Id, Position(dock), dock.Present, present => store.SetPresent(dock.Id, present), seconds))
                    ready.Add(dock);
            foreach (var beacon in store.Beacons.ToList())
                Verify(BlockIdentity.Beacons, beacon.Id, BeaconService.Position(beacon), beacon.Present, present => store.SetBeaconPresent(beacon.Id, present), seconds);
            foreach (var shipment in store.Advance(seconds, id => Powered(store.Get(id)), Rules.BufferSlots, Config.RscSettings.Current.BeaconWaitMinutes * 60))
                RscLog.Event("dock", "shipment " + shipment.Id + " " + shipment.Phase + ": delivered " + shipment.Delivered + " of "
                    + shipment.Sent + ", on board " + shipment.Cargo.Units);
            foreach (var dock in ready)
                Guard(() =>
                {
                    RunLoad(store, dock);
                    Drain(store, dock);
                    Show(store, dock);
                });
            Guard(() => BeaconService.Step(store));
            Guard(() => DockMarkService.Step(store));
        }

        public static Dock Register(LogisticsStore store, Guid id, Vector3i pos, string owner)
        {
            var dock = store.Get(id);
            if (dock != null)
                return dock;
            RscLog.Event("dock", "dock " + id + " registered at " + pos);
            return store.AddDock(id, pos.x, pos.y, pos.z, owner);
        }

        /// <summary>
        /// Checks that a loaded dock or pad is still the same placement. This notices ones lost without a
        /// removal event, such as a chunk that was reset or restored from an older save.
        /// </summary>
        /// <returns>True if it is there and its surroundings have had time to load.</returns>
        private static bool Verify(BlockIdentity kind, Guid id, Vector3i pos, bool present, Action<bool> setPresent, double seconds)
        {
            if (GameManager.Instance.World?.GetChunkFromWorldPos(pos) == null)
            {
                LoadedFor.Remove(id);
                Misses.Remove(id);
                return false;
            }
            LoadedFor.TryGetValue(id, out double loaded);
            LoadedFor[id] = loaded += seconds;
            if (kind.Peek(pos) == id)
            {
                Misses.Remove(id);
                setPresent(true);
                return loaded >= SettleSeconds;
            }
            Misses.TryGetValue(id, out int misses);
            Misses[id] = ++misses;
            if (misses == MissesBeforeGone && present)
            {
                RscLog.Event("dock", "the block of " + id + " at " + pos + " is gone; cargo in the flight records is kept");
                setPresent(false);
            }
            return false;
        }

        /// <summary>True once a dock is loaded and its surroundings have had time to load too.</summary>
        public static bool Settled(Guid id) => LoadedFor.TryGetValue(id, out double loaded) && loaded >= SettleSeconds;

        /// <summary>A dock runs on its own wire or on a powered advanced network.</summary>
        public static bool Powered(Dock dock)
        {
            if (dock == null || !dock.Present)
                return false;
            var pos = Position(dock);
            var item = ServerTopology.PowerItemAt(pos);
            // On a storage network the item's flag only says that the network works, and a dock needs an advanced one.
            return item != null && item.IsPowered && item.Parent != null && !WireTopology.IsStorage(item.Parent)
                || GameManager.Instance.World?.GetChunkFromWorldPos(pos) != null
                    && TransferService.TryResolveNetwork(pos, out var net, out _) && net.Tier == ControllerTier.Advanced;
        }

        /// <summary>Resolves the network a dock sends from; sending needs an advanced one (DRONE-D5).</summary>
        public static TransferService.Network RequireSendingNetwork(Vector3i pos)
        {
            if (!TransferService.TryResolveNetwork(pos, out var net, out string reason))
                throw new InvalidOperationException("Sending needs a storage network: " + reason + ".");
            if (net.Tier != ControllerTier.Advanced)
                throw new InvalidOperationException("Sending needs an advanced storage controller.");
            return net;
        }

        /// <summary>Queues items to be moved from the network into the courier bay.</summary>
        public static void QueueLoad(Dock dock, PlatformUserIdentifierAbs user, IEnumerable<(ItemKey, int)> lines)
        {
            LogisticsFile.Require().RequireOpenBay(dock.Id);
            RequireSendingNetwork(Position(dock));
            if (!Loads.TryGetValue(dock.Id, out var job) || !Equals(job.User, user))
                Loads[dock.Id] = job = new LoadJob { User = user };
            if (job.Lines.Count >= MaxQueuedLines)
                throw new InvalidOperationException("Still loading. Wait a moment.");
            job.Lines.AddRange(lines);
            LoadNotes.Remove(dock.Id);
            RunLoad(LogisticsFile.Require(), dock);
        }

        public static void StopLoad(Guid id) => Loads.Remove(id);

        private static void RunLoad(LogisticsStore store, Dock dock)
        {
            if (!Loads.TryGetValue(dock.Id, out var job))
                return;
            int slots = Rules.CourierSlots;
            try
            {
                store.RequireOpenBay(dock.Id);
                RequireSendingNetwork(Position(dock));
                while (job.Lines.Count > 0)
                {
                    var (key, wanted) = job.Lines[0];
                    var known = ItemKeys.ToItemValue(key);
                    if (!DockCargo.Allows(known)) // a saved list can name an item this game no longer has
                    {
                        LoadNotes[dock.Id] = "An item on the list cannot be sent.";
                        job.Lines.RemoveAt(0);
                        continue;
                    }
                    var sample = DockCargo.Create(known, wanted);
                    int count = Math.Min(wanted, dock.Staging.RoomFor(sample, slots));
                    if (count <= 0)
                        throw new InvalidOperationException("The courier bay is full.");
                    var result = TransferService.TakeItem(job.User, Position(dock), key, count, out var item);
                    if (result.BudgetLimited)
                        return; // continue next second
                    if (!result.Ok)
                    {
                        LoadNotes[dock.Id] = "Short by " + DockCargo.Label(sample) + ": " + result.Reason + ".";
                        job.Lines.RemoveAt(0);
                        continue;
                    }
                    int staged = store.Stage(dock.Id, DockCargo.Create(item, result.Moved), slots);
                    if (staged < result.Moved) // cannot happen after the room check, but never lose an item over it
                        Drops.Drop(item, result.Moved - staged, Position(dock).ToVector3() + Vector3.one * 0.5f);
                    RscLog.Event("dock", "dock " + dock.Id + " loaded " + result.Moved + "x '" + TransferService.Name(item) + "'");
                    if (result.Moved < wanted)
                        job.Lines[0] = (key, wanted - result.Moved);
                    else
                        job.Lines.RemoveAt(0);
                }
            }
            catch (InvalidOperationException e)
            {
                LoadNotes[dock.Id] = e.Message;
            }
            Loads.Remove(dock.Id);
        }

        /// <summary>
        /// Moves incoming cargo into local storage as the dock's owner, under the rules that owner has right
        /// now (DRONE-D7). Refused cargo stays in the buffer and the reason is shown.
        /// </summary>
        private static void Drain(LogisticsStore store, Dock dock)
        {
            if (dock.Buffer.IsEmpty)
            {
                StoreNotes.Remove(dock.Id);
                return;
            }
            if (!Powered(dock))
            {
                StoreNotes[dock.Id] = "No power: incoming cargo is not being stored.";
                return;
            }
            var pos = Position(dock);
            var owner = PlatformUserIdentifierAbs.FromCombinedString(dock.Acl.OwnerId, false);
            bool networked = TransferService.TryResolveNetwork(pos, out var net, out _);
            var boxes = networked ? null : TransferService.ContainersAround(GameManager.Instance.World, pos);
            string note = "";
            int moves = 0;
            for (int i = 0; i < dock.Buffer.Stacks.Count && moves < StacksPerStep;)
            {
                var cargo = dock.Buffer.Stacks[i];
                int moved = 0;
                if (!DockCargo.TryItem(cargo, out var item))
                    note = "This game does not know '" + cargo.ItemName + "'. It is kept here.";
                else if (networked)
                {
                    var result = TransferService.DepositCore(net, owner, null, item, cargo.Count, "dock " + pos);
                    if (result.BudgetLimited)
                        break;
                    moved = result.Moved;
                    if (moved < cargo.Count)
                        note = "Not stored: " + result.Reason + ".";
                }
                else
                    moved = Insert(boxes, owner, item, cargo.Count, ref note);
                if (moved == 0)
                {
                    i++;
                    continue;
                }
                dock.Buffer.Take(i, moved);
                store.Dirty = true;
                moves++;
                RscLog.Event("dock", "dock " + dock.Id + " stored " + moved + "x '" + cargo.ItemName + "'");
            }
            StoreNotes[dock.Id] = note;
        }

        private static int Insert(List<ContainerProvider> boxes, PlatformUserIdentifierAbs owner, ItemValue item, int count, ref string note)
        {
            int left = count;
            note = boxes.Count == 0 ? "Not stored: place a storage box beside the dock, or connect it to a network."
                : "Not stored: the boxes beside the dock are full.";
            foreach (var box in boxes)
            {
                if (left == 0)
                    break;
                if (!box.CanAccess(owner))
                    note = "Not stored: the dock's owner cannot open the box beside it.";
                else if (box.InUse)
                    note = "Not stored: a box beside the dock is open.";
                else
                    left = box.Insert(item, left);
            }
            if (left == 0)
                note = "";
            return count - left;
        }

        /// <summary>Takes a flight's fuel from the network in one step, or nothing at all.</summary>
        public static CargoStack TakeFuel(TransferService.Network net, PlatformUserIdentifierAbs user, ItemValue fuel, int count)
        {
            if (count <= 0)
                return null;
            var key = ItemKeys.FromItemValue(fuel);
            var sources = new List<(StorageProvider Provider, int Handle, int Take)>();
            int left = count;
            foreach (var provider in TransferService.Eligible(net, null, p => p.CanWithdraw(user), key, false, out _))
                foreach (var (handle, available) in provider.Sources(key))
                {
                    int take = Math.Min(left, available);
                    if (take > 0)
                        sources.Add((provider, handle, take));
                    left -= take;
                }
            if (left > 0)
                throw new InvalidOperationException("This flight needs " + count + " " + fuel.ItemClass.GetLocalizedItemName()
                    + "; your storage has " + (count - left) + ".");
            foreach (var source in sources)
                source.Provider.Take(source.Handle, key, source.Take);
            foreach (var provider in sources.Select(s => s.Provider).Distinct())
                provider.MarkModified();
            TransferService.Charge(net, sources.Count);
            return DockCargo.Create(fuel, count);
        }

        // Synced through the block itself, so clients need no extra package and late joiners see it too.
        private static void Show(LogisticsStore store, Dock dock)
        {
            var look = store.IsIdle(dock.Id) ? Look.None : Look.Busy;
            var courier = store.CourierOf(dock.Id);
            if (courier != null && (courier.Phase == ShipmentPhase.Unloading || courier.Phase == ShipmentPhase.Outbound || courier.Phase == ShipmentPhase.Landed
                || courier.Phase == ShipmentPhase.Returning && courier.Remaining > LandingSeconds))
                look |= Look.CourierAway;
            if (store.Shipments.Any(s => s.Route.DestinationDockId == dock.Id && (s.Phase == ShipmentPhase.Unloading
                || s.Phase == ShipmentPhase.Outbound && s.Remaining <= LandingSeconds)))
                look |= Look.Visitor;
            Publish(Position(dock), look);
        }

        /// <summary>Stores what clients should see in a loaded block.</summary>
        public static void Publish(Vector3i pos, Look look)
        {
            var block = GameManager.Instance.World.GetBlock(pos);
            if (block.meta2 == (byte)look)
                return;
            block.meta2 = (byte)look;
            GameManager.Instance.World.SetBlockRPC(pos, block);
        }
    }
}
