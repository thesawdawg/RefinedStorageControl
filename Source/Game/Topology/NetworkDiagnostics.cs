using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Topology
{
    internal sealed class NetworkPage
    {
        public const int PageSize = 6;
        public string Summary = "";
        public int Page, Total;
        public bool Complete;
        public List<string> Rows = new List<string>();
        public List<KeyValuePair<NodeId, NodeKind>> Devices = new List<KeyValuePair<NodeId, NodeKind>>();
        public void Write(BinaryWriter w)
        {
            w.Write(Summary); w.Write(Page); w.Write(Total); w.Write(Complete);
            w.Write(Rows.Count); foreach (var row in Rows) w.Write(row);
            w.Write(Devices.Count);
            foreach (var device in Devices) { w.Write(device.Key.Value); w.Write((int)device.Value); }
        }
        public static NetworkPage Read(BinaryReader r)
        {
            var page = new NetworkPage { Summary = r.ReadString(), Page = r.ReadInt32(), Total = r.ReadInt32(), Complete = r.ReadBoolean() };
            int count = r.ReadInt32();
            if (count < 0 || count > PageSize) throw new InvalidDataException("Invalid diagnostic page size.");
            for (int i = 0; i < count; i++) page.Rows.Add(r.ReadString());
            count = r.ReadInt32();
            if (count < 0 || count > NetworkHistory.Limit) throw new InvalidDataException("Invalid diagnostic device count.");
            for (int i = 0; i < count; i++)
            {
                var id = new NodeId(r.ReadInt64());
                var kind = (NodeKind)r.ReadInt32();
                if (!Enum.IsDefined(typeof(NodeKind), kind)) throw new InvalidDataException("Invalid device kind.");
                page.Devices.Add(new KeyValuePair<NodeId, NodeKind>(id, kind));
            }
            return page;
        }
    }

    // Read-only projection over the same provider enumeration used for transfers.
    // Only the requested six provider rows inspect contents, after live access checks.
    internal static class NetworkDiagnostics
    {
        public static NetworkPage Build(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i terminal,
            bool providers, int requestedPage, ItemValue probe)
        {
            var result = new NetworkPage();
            var world = GameManager.Instance.World;
            if (!ConnectionManager.Instance.IsServer || user == null || player == null || world == null
                || Vector3.Distance(player.position, terminal.ToVector3() + Vector3.one * .5f) > 8
                || world.GetChunkFromWorldPos(terminal) == null
                || !RscBlocks.TryGetRole(world.GetBlock(terminal).Block, out var role, out _) || role != NodeKind.Terminal)
            { result.Summary = "Terminal unavailable or out of reach. Move closer and refresh."; return result; }
            if (!ConnectionMode.Ready) { result.Summary = "World connections are not ready."; return result; }
            var graph = ServerTopology.Snapshot();
            var id = RscBlocks.ToNodeId(terminal);
            var nodes = graph.Contains(id) ? graph.ComponentMembers(id) : new[] { id };
            result.Complete = nodes.Count <= NetworkHistory.Limit;
            foreach (var node in nodes.Take(NetworkHistory.Limit))
                result.Devices.Add(new KeyValuePair<NodeId, NodeKind>(node, graph.KindOf(node) ?? NodeKind.Terminal));

            var status = graph.Contains(id) ? graph.GetStatus(id) : new NodeStatus(NodeState.Disconnected, null);
            bool linked = status.State == NodeState.Connected && status.Controller.HasValue;
            var tier = linked ? graph.TierOf(status.Controller.Value) ?? ControllerTier.Simple : ControllerTier.Simple;
            bool loaded = !ConnectionMode.Conduits || (linked && ConduitTopology.Complete(id));
            bool powered = tier == ControllerTier.Simple || (ConnectionMode.Conduits
                ? ConduitTopology.Powered(status.Controller.Value)
                : ServerTopology.PowerItemAt(RscBlocks.FromNodeId(status.Controller.Value))?.IsPowered == true);
            string state = status.State == NodeState.Conflict ? "Conflict: separate the controllers"
                : !linked ? "Disconnected: restore the controller connection"
                : !loaded ? "Unavailable: load the complete conduit path"
                : !powered ? "Unpowered: check controller supply" : "Ready";
            bool usable = linked && loaded && powered;
            result.Summary = state + "; " + nodes.Count + " devices";
            if (linked) result.Summary += "\nController: " + DeviceLabel(user, RscBlocks.FromNodeId(status.Controller.Value));
            if (!result.Complete)
                result.Summary += "\nDevice limit reached (512); provider diagnostics unavailable. History is incomplete.";

            if (probe?.ItemClass == null || probe.IsEmpty()) probe = null;
            if (providers && result.Complete && linked)
            {
                var catalog = TransferService.CollectProviders(world, graph, status.Controller.Value, tier);
                result.Total = catalog.Count;
                result.Page = ClampPage(requestedPage, result.Total);
                result.Summary += "\n" + result.Total + " providers; " + (probe == null
                    ? "no held-item probe" : "probe: " + probe.ItemClass.GetLocalizedItemName());
                foreach (var provider in catalog.Skip(result.Page * NetworkPage.PageSize).Take(NetworkPage.PageSize))
                    result.Rows.Add(ProviderRow(user, provider, usable, state, probe));
            }
            else if (!providers)
            {
                result.Total = Math.Min(nodes.Count, NetworkHistory.Limit);
                result.Page = ClampPage(requestedPage, result.Total);
                foreach (var node in nodes.Take(NetworkHistory.Limit).Skip(result.Page * NetworkPage.PageSize).Take(NetworkPage.PageSize))
                {
                    var pos = RscBlocks.FromNodeId(node);
                    var kind = graph.KindOf(node) ?? NodeKind.Terminal;
                    string settings = "";
                    if ((kind == NodeKind.Interface || kind == NodeKind.DriveCabinet)
                        && DeviceInspection.MayRename(user, pos, kind, out _))
                        settings = "\n" + Settings(NodeConfigFile.Store.Get(node.Value));
                    result.Rows.Add(DeviceLabel(user, pos) + "\n" + state + settings);
                }
            }
            return result;
        }

        internal static int ClampPage(int page, int count) => Math.Max(0, Math.Min(page, Math.Max(0, (count - 1) / NetworkPage.PageSize)));

        private static string DeviceLabel(PlatformUserIdentifierAbs user, Vector3i pos)
        {
            var world = GameManager.Instance.World;
            if (world.GetChunkFromWorldPos(pos) == null) return "Unavailable device " + pos;
            var value = world.GetBlock(pos);
            if (!RscBlocks.TryGetRole(value.Block, out var kind, out _)) return "Unavailable device " + pos;
            string label = NodeConfigFile.Store.Get(RscBlocks.ToNodeId(pos).Value).Label;
            if (kind == NodeKind.DriveCabinet && !DeviceInspection.MayRename(user, pos, kind, out _)) label = "";
            return (label.Length > 0 ? label : value.Block.GetLocalizedBlockName()) + " " + pos;
        }

        private static string Settings(NodeConfig config) => "Priority " + config.Priority + "; "
            + (config.Filter.Mode == Routing.FilterMode.None ? "no deposit filter" : config.Filter.Mode + " filter (" + config.Filter.Names.Count + " names)");

        private static string ProviderRow(PlatformUserIdentifierAbs user, StorageProvider provider, bool usable, string networkState, ItemValue probe)
        {
            bool canView = provider.CanView(user), deposit = provider.CanDeposit(user);
            var configNode = provider.ConfigNode.Value;
            var configPos = RscBlocks.FromNodeId(configNode);
            string title;
            if (provider is ContainerStorage container)
                title = "Container " + container.Container.Position;
            else title = "Disk slot " + (((DiskStorage)provider).Slot + 1) + " in " + configPos; // no disk identity, tier or owner
            if (!canView && !deposit) return title + "\nLocked / permission denied. Contents hidden.";
            if (provider is ContainerStorage namedContainer) title = ContainerAliasService.Label(namedContainer.Container, user);
            string source = DeviceLabel(user, configPos);
            title += " via " + source;
            if (!usable) return title + "\n" + networkState + ". Contents unavailable.";
            if (provider.InUse) return title + "\nIn use. Close the native container window before transferring.";

            var config = NodeConfigFile.Store.Get(configNode.Value);
            bool showSettings = DeviceInspection.MayRename(user, configPos,
                provider is ContainerStorage ? NodeKind.Interface : NodeKind.DriveCabinet, out _);
            string extra = showSettings ? "\n" + Settings(config) : "";
            // Deposit-only access permits a rejection probe, never stock/capacity reads.
            bool filtered = deposit && probe != null && !config.Filter.Accepts(probe.ItemClass.GetItemName());
            string depositState = !deposit ? "Deposit denied" : filtered ? "Filtered: held item rejected"
                : probe == null && config.Filter.Mode != Routing.FilterMode.None ? "Deposit filter active" : "Deposit ready";
            if (!canView) return title + "\n" + depositState + "; deposit only, contents hidden." + extra;

            bool full;
            long quantity = 0;
            int variants;
            if (provider is DiskStorage disk)
            {
                full = disk.Record.Free == 0;
                variants = 0;
                foreach (var pair in disk.Record.Items)
                    if (ItemKeys.ToItemValue(pair.Key).ItemClass != null) { variants++; quantity += pair.Value; }
            }
            else
            {
                var physical = ((ContainerStorage)provider).Container;
                var keys = new HashSet<ItemKey>();
                full = true;
                for (int i = 0; i < physical.Grid.Length; i++)
                {
                    var stack = physical.Grid[i];
                    if (GridEndpoint.IsEmpty(stack)) { if (!physical.SlotLocked(i)) full = false; continue; }
                    // Slot-locked stacks cannot be withdrawn through Sources().
                    if (!physical.SlotLocked(i))
                    {
                        keys.Add(ItemKeys.FromItemValue(stack.itemValue));
                        quantity += stack.count;
                        if (stack.count < (stack.itemValue.ItemClass?.MaxCount ?? stack.count)) full = false;
                    }
                }
                variants = keys.Count;
                if (probe != null) full = physical.RoomFor(ItemKeys.FromItemValue(probe), probe.ItemClass.MaxCount) == 0;
            }
            if (deposit && !filtered && full) depositState = probe == null ? "Full (no writable room)" : "Full for held item";
            return title + "\n" + depositState + "; withdrawable: " + variants + " variants / " + quantity + " items" + extra;
        }
    }
}
