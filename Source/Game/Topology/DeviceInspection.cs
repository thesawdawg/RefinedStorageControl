using System;
using System.Linq;
using RefinedStorageControl.Access;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Topology
{
    // A local, host-built status projection. It never enumerates provider stock.
    internal sealed class DeviceInspection
    {
        public string Title = "RSC Inspect";
        public string Label = "";
        public string Status = "";
        public string Details = "";
        public string Message = "";
        public bool CanRename;
        public int AliasCount;
        public string AliasToken = "";

        public static DeviceInspection Build(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos,
            int action = 0, string proposed = "")
        {
            var view = new DeviceInspection();
            var world = GameManager.Instance.World;
            if (!ConnectionManager.Instance.IsServer || world == null || player == null || user == null
                || Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * .5f) > 8)
            { view.Status = "Move within 8 blocks of the device and refresh."; return view; }
            if (world.GetChunkFromWorldPos(pos) == null || !RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var kind, out _))
            { view.Status = "The device is removed or unavailable."; return view; }

            var value = world.GetBlock(pos);
            long key = RscBlocks.ToNodeId(pos).Value;
            view.CanRename = MayRename(user, pos, kind, out string denied);
            var config = NodeConfigFile.Store.Get(key);
            if (kind == NodeKind.Interface) view.AliasCount = Providers.TransferService.ContainersAround(world, pos).Count;
            if (action != 0)
            {
                if (!ConnectionMode.Ready) view.Message = "World data is not ready; refresh before renaming.";
                else if (!view.CanRename) view.Message = denied;
                else if (action == 2)
                {
                    config = config.WithLabel("");
                    NodeConfigFile.Store.Set(key, config);
                    view.Message = "Default name restored.";
                }
                else if (action == 1 && DeviceNames.TryNormalize(proposed, out var name))
                {
                    config = config.WithLabel(name);
                    NodeConfigFile.Store.Set(key, config);
                    view.Message = "Device renamed.";
                }
                else view.Message = "Use 1-40 characters; control characters and < > [ ] { } are not allowed.";
            }
            // A cabinet's private name is only disclosed to its configuration users.
            view.Label = kind != NodeKind.DriveCabinet || view.CanRename ? config.Label : "";
            string fallback = value.Block.GetLocalizedBlockName() + " " + pos;
            view.Title = view.Label.Length > 0 ? view.Label : fallback;
            view.Details = fallback + "\n" + (ConnectionMode.Conduits ? "Conduit connections" : "Wire connections");
            if (kind == NodeKind.Conduit && ConnectionMode.Conduits)
            {
                int mask = value.meta2and1 & 63;
                var faces = new[] { "east", "west", "up", "down", "north", "south" };
                view.Details += "\nCapped faces: " + (mask == 0 ? "none" : string.Join(", ", faces.Where((_, i) => (mask & (1 << i)) != 0)));
            }
            if (!ConnectionMode.Ready) view.Status = "World connections are not ready.";
            else if (kind == NodeKind.Conduit && !ConnectionMode.Conduits)
                view.Status = "Not in use. This world connects storage blocks with wires, so you can remove this conduit.";
            else Describe(pos, view);
            if (view.CanRename && (kind == NodeKind.Interface || kind == NodeKind.DriveCabinet))
            {
                view.Details += "\nDeposit priority: " + config.Priority + "; filter: " + config.Filter.Mode;
                if (config.Filter.Names.Count > 0)
                    view.Details += " (" + config.Filter.Names.Count + " item names)";
            }
            if (!view.CanRename) view.Details += "\n" + denied;
            return view;
        }

        internal static bool MayRename(PlatformUserIdentifierAbs user, Vector3i pos, NodeKind kind, out string reason) =>
            MayConfigure(user, pos, kind, out reason);

        internal static bool MayConfigure(PlatformUserIdentifierAbs user, Vector3i pos, NodeKind kind, out string reason)
        {
            reason = "Device configuration requires native build permission at this device.";
            var manager = GameManager.Instance;
            var profile = user == null ? null : manager.persistentPlayers?.GetPlayerData(user);
            if (profile == null || manager.World == null || !manager.World.CanPlaceBlockAt(pos, profile)) return false;
            System.Collections.Generic.IEnumerable<DigitalAcl> disks = Array.Empty<DigitalAcl>();
            if (kind == NodeKind.DriveCabinet)
            {
                reason = "Device configuration requires Configure on every installed disk.";
                var store = DiskFile.Store;
                if (store == null) return false;
                disks = store.Slots(RscBlocks.ToNodeId(pos).Value)
                    .Where(slot => slot.HasValue).Select(slot => store.Get(slot.Value)?.Acl);
            }
            if (!DeviceConfigurationAccess.Allows(user.CombinedString, true, disks)) return false;
            reason = "";
            return true;
        }

        private static string ConnectHint => ConnectionMode.Conduits ? "Connect this device to one storage controller."
            : "Use the wire tool to connect it to a storage controller, or to any block that is already connected.";

        private static void Describe(Vector3i pos, DeviceInspection view)
        {
            var graph = ServerTopology.Snapshot();
            var id = RscBlocks.ToNodeId(pos);
            if (!graph.Contains(id))
            { view.Status = "Disconnected. " + ConnectHint; return; }
            var status = graph.GetStatus(id);
            if (graph.KindOf(id) == NodeKind.Dock && !status.Controller.HasValue)
            { view.Status = "Stand-alone dock. It can receive, and unloads into boxes beside it."; return; }
            if (status.State == NodeState.Conflict)
            { view.Status = "Conflict. Remove the connection joining two controllers."; return; }
            if (!status.Controller.HasValue)
            { view.Status = "Disconnected. Connect this branch to one storage controller."; return; }
            var controller = status.Controller.Value;
            var members = graph.Members(controller);
            bool advanced = graph.TierOf(controller) == ControllerTier.Advanced;
            if (ConnectionMode.Conduits && !ConduitTopology.Complete(id))
                view.Status = "Unavailable. Move closer to load the whole conduit path.";
            else if (advanced && !NetworkPower.Powered(controller))
                view.Status = "No power. Check the controller's vanilla power source and available watts.";
            else view.Status = advanced ? "Ready. Powered storage network." : "Ready. Simple storage network (no power required).";
            view.Details += "\nController: " + DisplayName(RscBlocks.FromNodeId(controller));
            view.Details += "\nConnected devices: " + members.Count + " ("
                + members.Count(n => graph.KindOf(n) == NodeKind.Interface) + " interfaces, "
                + members.Count(n => graph.KindOf(n) == NodeKind.Terminal) + " terminals, "
                + members.Count(n => graph.KindOf(n) == NodeKind.DriveCabinet) + " cabinets)";
            if (advanced)
            {
                var item = ServerTopology.PowerItemAt(RscBlocks.FromNodeId(controller));
                view.Details += "\nController demand: " + (item == null ? "awaiting power connection" : item.RequiredPower + " W");
            }
        }

        private static string DisplayName(Vector3i pos)
        {
            var label = NodeConfigFile.Store.Get(RscBlocks.ToNodeId(pos).Value).Label;
            return (label.Length > 0 ? label : GameManager.Instance.World.GetBlock(pos).Block.GetLocalizedBlockName()) + " " + pos;
        }
    }
}
