using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Works out on the host what the loaded monitors show. Every player gets a report of their own, which only counts
    /// the boxes and disks that this player may open, so a monitor never tells what is behind somebody else's lock.
    /// </summary>
    internal static class MonitorService
    {
        private const float SecondsBetween = 2;
        /// <summary>How far away a monitor can be read, in blocks.</summary>
        public const float Reach = 32;

        /// <summary>One player and one network, or one monitor that is on no network.</summary>
        private sealed class Job
        {
            public PlatformUserIdentifierAbs User;
            public ClientInfo Client; // null for the host's own player
            public Vector3i[] Monitors;
        }

        private static readonly HashSet<Vector3i> Loaded = new HashSet<Vector3i>();
        private static readonly Dictionary<string, long> Nothing = new Dictionary<string, long>();
        private static readonly Queue<Job> Jobs = new Queue<Job>();
        private static readonly Dictionary<(string User, NodeId Controller), MonitorHistory> Histories =
            new Dictionary<(string, NodeId), MonitorHistory>();
        // Per connection, so a player who rejoins gets everything again.
        private static ConditionalWeakTable<ClientInfo, Dictionary<Vector3i, byte[]>> _sent =
            new ConditionalWeakTable<ClientInfo, Dictionary<Vector3i, byte[]>>();
        private static float _next;
        private static string _lastFault;

        /// <summary>Positions of all monitors in loaded areas.</summary>
        public static IEnumerable<Vector3i> Monitors => Loaded;

        /// <summary>Forgets the current world.</summary>
        public static void Reset()
        {
            Loaded.Clear();
            Jobs.Clear();
            Histories.Clear();
            _sent = new ConditionalWeakTable<ClientInfo, Dictionary<Vector3i, byte[]>>();
            _next = 0;
            _lastFault = null;
        }

        /// <summary>Starts to serve a monitor.</summary>
        /// <param name="pos">Its position.</param>
        public static void Track(Vector3i pos) => Loaded.Add(pos);

        /// <summary>Pins an item to a monitor, or takes one away, for all players. Host only.</summary>
        /// <param name="player">Who asks; must stand near it.</param>
        /// <param name="pos">The monitor. If it is part of a large screen, all of that changes.</param>
        /// <param name="name">Internal name of the item.</param>
        /// <param name="pinned">Whether it should be shown.</param>
        public static void Pin(EntityPlayer player, Vector3i pos, string name, bool pinned)
        {
            if (!pinned || ItemClass.GetItemClass(name) != null)
                Change(player, pos, setup => setup.WithPin(name, pinned));
        }

        /// <summary>Chooses the camera that a monitor shows, for all players. Host only.</summary>
        /// <param name="player">Who asks; must stand near it.</param>
        /// <param name="pos">The monitor. If it is part of a large screen, all of that changes.</param>
        /// <param name="camera">Position of the camera, or 0 for the first one.</param>
        /// <param name="cycles">Whether to show all cameras in turn.</param>
        public static void ChooseCamera(EntityPlayer player, Vector3i pos, long camera, bool cycles) =>
            Change(player, pos, setup => setup.WithCamera(camera, cycles));

        private static void Change(EntityPlayer player, Vector3i pos, Func<MonitorSetup, MonitorSetup> change)
        {
            var world = GameManager.Instance.World;
            if (player == null || Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * 0.5f) > DockEditorService.Reach + ScreenWall.MaxSide
                || !(world.GetBlock(pos).Block is Blocks.BlockRscMonitor))
                return;
            var changed = change(SetupOf(pos));
            foreach (var panel in Blocks.MonitorWall.GroupOf(pos).Panels)
                MonitorFile.Set(panel, changed);
            Jobs.Clear();
            _next = 0; // show it at once
        }

        // A large screen follows its first monitor for which something was chosen.
        private static MonitorSetup SetupOf(Vector3i pos) =>
            Blocks.MonitorWall.GroupOf(pos).Panels.Select(MonitorFile.Get).FirstOrDefault(s => !s.Equals(MonitorSetup.Default)) ?? MonitorSetup.Default;

        // Something can be chosen for one monitor before it joins a large screen. The others that have no choice of their own
        // take it over, so that it is not lost with that one.
        private static MonitorSetup Settle(Vector3i pos)
        {
            var setup = SetupOf(pos);
            if (!setup.Equals(MonitorSetup.Default) && MonitorFile.Get(pos).Equals(MonitorSetup.Default))
                MonitorFile.Set(pos, setup);
            return setup;
        }

        /// <summary>Stops serving a monitor that was removed or unloaded.</summary>
        /// <param name="pos">Its position.</param>
        public static void Forget(Vector3i pos)
        {
            Loaded.Remove(pos);
            UI.MonitorFeed.Forget(pos);
            // The other games drop their report too. Without this, a monitor in the same place could stay empty there.
            foreach (var client in ConnectionManager.Instance.Clients.List)
                if (_sent.TryGetValue(client, out var sent))
                    sent.Remove(pos);
        }

        /// <summary>Does one player's report per frame, which spreads the work of a large storage. Host only.</summary>
        public static void Tick()
        {
            if (Jobs.Count == 0)
            {
                if (Loaded.Count == 0 || Time.time < _next || !ConnectionMode.Ready)
                    return;
                _next = Time.time + SecondsBetween;
                Plan();
                return;
            }
            try
            {
                Run(Jobs.Dequeue());
            }
            catch (Exception e)
            {
                // A display must not stop the host's other work, nor fill the log every second.
                if (_lastFault != e.Message)
                    RscLog.Error("monitor failed: " + e);
                _lastFault = e.Message;
            }
        }

        private static void Plan()
        {
            var graph = ServerTopology.Snapshot();
            var networks = Loaded.GroupBy(pos => ControllerOf(graph, pos) ?? RscBlocks.ToNodeId(pos)).Select(g => g.ToArray()).ToList();
            var local = GameManager.IsDedicatedServer ? null : Platform.PlatformManager.InternalLocalUserIdentifier;
            if (local != null)
                foreach (var monitors in networks)
                    Jobs.Enqueue(new Job { User = local, Monitors = monitors });
            foreach (var client in ConnectionManager.Instance.Clients.List)
                if (client.InternalId != null && !client.disconnecting)
                    foreach (var monitors in networks)
                        Jobs.Enqueue(new Job { User = client.InternalId, Client = client, Monitors = monitors });
        }

        private static NodeId? ControllerOf(NetworkRegistry graph, Vector3i pos)
        {
            var id = RscBlocks.ToNodeId(pos);
            return graph.Contains(id) ? graph.GetStatus(id).Controller : null;
        }

        // Also for a player who is far away, so that the graph has no gap when they come back.
        private static void Run(Job job)
        {
            var report = Build(job.User, job.Monitors[0], out var counts);
            if (job.Client == null)
            {
                foreach (var pos in job.Monitors)
                    UI.MonitorFeed.Accept(pos, report.WithSetup(Settle(pos), counts), Time.time);
                return;
            }
            if (job.Client.disconnecting || !(GameManager.Instance.World.GetEntity(job.Client.entityId) is EntityPlayer player))
                return;
            byte[] plain = report.Encode();
            var sent = _sent.GetOrCreateValue(job.Client);
            foreach (var pos in job.Monitors)
            {
                // A little further than the screen is drawn, so that it is never empty when the player gets there.
                if (Vector3.Distance(player.position, pos.ToVector3()) > Reach + 16)
                {
                    sent.Remove(pos); // that player's game drops the report when it unloads the area
                    continue;
                }
                var setup = Settle(pos);
                byte[] body = setup.Equals(MonitorSetup.Default) ? plain : report.WithSetup(setup, counts).Encode();
                if (sent.TryGetValue(pos, out var last) && last.SequenceEqual(body))
                    continue;
                sent[pos] = body;
                job.Client.SendPackage(NetPackageManager.GetPackage<NetPackageRscMonitor>().Setup(pos, body));
            }
        }

        private static MonitorReport Build(PlatformUserIdentifierAbs user, Vector3i pos, out IReadOnlyDictionary<string, long> stored)
        {
            stored = Nothing;
            var graph = ServerTopology.Snapshot();
            var id = RscBlocks.ToNodeId(pos);
            var report = new MonitorReport { State = MonitorState.Disconnected };
            if (!graph.Contains(id))
                return report;
            var status = graph.GetStatus(id);
            if (status.State == NodeState.Conflict)
                report.State = MonitorState.Conflict;
            if (status.State != NodeState.Connected || !status.Controller.HasValue)
                return report;
            var controller = status.Controller.Value;
            // Also for a network without power: the screen then tells which source ran out.
            report.SetPower(PowerWatch.ForNetwork(graph.Members(controller)));
            report.SetTraps(TrapWatch.Of(graph.Members(controller).Select(RscBlocks.FromNodeId)));
            if (!TransferService.TryResolveNetwork(pos, out var net, out _))
            {
                report.State = graph.TierOf(controller) == ControllerTier.Advanced && !NetworkPower.Powered(controller)
                    ? MonitorState.NoPower : MonitorState.Partial;
                return report;
            }
            var world = GameManager.Instance.World;
            var members = graph.Members(controller).ToList();
            bool complete = members.All(m => LoadedAround(world, RscBlocks.FromNodeId(m)));
            report.State = complete ? MonitorState.Ready : MonitorState.Partial;
            report.Devices = members.Count;
            report.Cameras = members.Where(m => graph.KindOf(m) == NodeKind.Camera).OrderBy(m => m).Take(MonitorReport.MaxCameras)
                .Select(m => new MonitorCamera(m.Value, NodeConfigFile.Store.Get(m.Value).Label)).ToArray();
            report.Watts = net.Tier == ControllerTier.Advanced ? ConduitGraph.Demand(graph, controller, ServerTopology.Parts) : 0;

            var counts = new Dictionary<string, long>();
            stored = counts;
            // A controller from before Keep stock has no identity, and therefore no targets, until that window is first used.
            var identity = BlockIdentity.Controllers.Peek(RscBlocks.FromNodeId(controller));
            var targets = identity == Guid.Empty ? null : StockTargetFile.Store?.Get(user.CombinedString, identity);
            var stock = new TargetCounter(targets);
            foreach (var provider in net.Providers)
                if (!provider.CanView(user))
                    report.Locked++;
                else if (provider is DiskStorage disk)
                    Count(disk, report, counts, stock);
                else if (provider is ContainerStorage box)
                    Count(box, report, counts, stock);
            var key = (user.CombinedString, controller);
            if (!Histories.TryGetValue(key, out var history))
                Histories[key] = history = new MonitorHistory();
            // Storage that is not loaded would look like a loss, so it leaves no trace in the history.
            if (complete)
                history.Add(Time.time, counts);
            report.SetItems(counts, history, Time.time);
            if (targets != null)
                report.SetTargets(StockPreview.Build(targets, stock.Counts, null, item => LoadoutService.Resolve(item, out _)));
            if (LogisticsFile.Store != null)
                report.SetFlights(MonitorFlight.For(LogisticsFile.Store, user.CombinedString, DockService.SteppedAt, DockService.Powered));
            var jobs = Crafting.StationBoard.Read(net, out int stations);
            report.SetJobs(stations, jobs);
            report.SetMachines(Crafting.MachineBoard.Read(net));
            return report;
        }

        // The blocks beside a device count too: an interface's box can be in the next area, which loads on its own.
        private static bool LoadedAround(World world, Vector3i pos) =>
            new[] { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) }
                .All(side => world.GetChunkFromWorldPos(pos + side) != null);

        private static void Count(DiskStorage disk, MonitorReport report, Dictionary<string, long> counts, TargetCounter stock)
        {
            report.Disks++;
            report.DiskUsed += disk.Record.Used;
            report.DiskCapacity += disk.Record.Capacity;
            foreach (var pair in disk.Record.Items)
                Add(counts, stock, ItemKeys.ToItemValue(pair.Key), pair.Value);
        }

        // Counts what the terminal lists: a slot that its owner locked is not part of the network.
        private static void Count(ContainerStorage box, MonitorReport report, Dictionary<string, long> counts, TargetCounter stock)
        {
            report.Boxes++;
            var container = box.Container;
            for (int i = 0; i < container.Grid.Length; i++)
            {
                if (container.SlotLocked(i))
                    continue;
                report.Slots++;
                var stack = container.Grid[i];
                if (GridEndpoint.IsEmpty(stack))
                    continue;
                report.SlotsUsed++;
                Add(counts, stock, stack.itemValue, stack.count);
            }
        }

        private static void Add(Dictionary<string, long> counts, TargetCounter stock, ItemValue item, long count)
        {
            string name = item.ItemClass?.GetItemName();
            if (name == null)
                return; // its mod was removed
            counts.TryGetValue(name, out long sum);
            counts[name] = sum + count;
            stock.Add(name, item, count);
        }

        /// <summary>
        /// Counts the items that have a Keep stock target. Like the Keep stock window it tells variants of an item
        /// apart, which takes too long to do for everything that is stored.
        /// </summary>
        private sealed class TargetCounter
        {
            private readonly HashSet<string> _names;

            public List<LoadoutCount> Counts { get; } = new List<LoadoutCount>();

            public TargetCounter(StockTargetSet targets)
            {
                _names = new HashSet<string>(targets?.Lines.Select(l => l.Item.ItemName) ?? Enumerable.Empty<string>());
            }

            public void Add(string name, ItemValue item, long count)
            {
                if (_names.Contains(name) && LoadoutService.TryItem(item, out var kind))
                    Counts.Add(new LoadoutCount(kind, count));
            }
        }
    }
}
