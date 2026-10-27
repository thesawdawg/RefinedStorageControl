using System;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Routing;

namespace RefinedStorageControl.Game.Providers
{
    // One authority boundary for UI, network packages and player console commands.
    // Settings remain editable during power/network outages, like device names.
    internal static class RoutingSettingsService
    {
        public static bool TryRead(PlatformUserIdentifierAbs user, Vector3i pos,
            out NodeConfig config, out int containers, out string reason)
        {
            config = null;
            containers = 0;
            var world = GameManager.Instance.World;
            reason = "World data is not ready; refresh before changing routing settings.";
            if (!ConnectionManager.Instance.IsServer || world == null || !ConnectionMode.Ready) return false;
            reason = "The interface or drive cabinet is removed or unavailable.";
            if (world.GetChunkFromWorldPos(pos) == null
                || !RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var kind, out _)
                || (kind != NodeKind.Interface && kind != NodeKind.DriveCabinet)) return false;
            if (!DeviceInspection.MayConfigure(user, pos, kind, out reason)) return false;
            config = NodeConfigFile.Store.Get(RscBlocks.ToNodeId(pos).Value);
            if (kind == NodeKind.Interface) containers = TransferService.ContainersAround(world, pos).Count;
            reason = null;
            return true;
        }

        public static bool TryApply(PlatformUserIdentifierAbs user, Vector3i pos, NodeConfig change, out string reason)
        {
            if (!TryRead(user, pos, out var current, out _, out reason)) return false;
            reason = "Invalid routing settings; refresh and try again.";
            if (change == null || !Enum.IsDefined(typeof(FilterMode), change.Filter.Mode)
                || change.Filter.Names.Count > 4096
                || change.Filter.Names.Any(n => ItemClass.GetItemClass(n) == null)) return false;
            NodeConfigFile.Store.Set(RscBlocks.ToNodeId(pos).Value, current.WithRouting(change.Priority, change.Filter));
            reason = null;
            return true;
        }
    }
}
