using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    // Mapping between RSC block properties and the pure topology enums.
    internal static class RscBlocks
    {
        public static bool TryGetRole(Block block, out NodeKind kind, out ControllerTier? tier)
        {
            kind = NodeKind.Hub;
            tier = null;
            if (block == null || !block.Properties.Values.TryGetValue("RscRole", out string role))
                return false;
            switch (role)
            {
                case "Controller":
                    kind = NodeKind.Controller;
                    if (block.Properties.Values.TryGetValue("RscTier", out string tierName))
                    {
                        if (tierName == "Simple") tier = ControllerTier.Simple;
                        else if (tierName == "Advanced") tier = ControllerTier.Advanced;
                    }
                    return tier.HasValue;
                case "Hub": kind = NodeKind.Hub; return true;
                case "Interface": kind = NodeKind.Interface; return true;
                case "Terminal": kind = NodeKind.Terminal; return true;
                case "DriveCabinet": kind = NodeKind.DriveCabinet; return true;
                case "Conduit": kind = NodeKind.Conduit; return true;
                case "Dock": kind = NodeKind.Dock; return true;
                case "Monitor": kind = NodeKind.Monitor; return true;
                case "Camera": kind = NodeKind.Camera; return true;
                case "PowerAlerter": kind = NodeKind.PowerAlerter; return true;
                case "PowerPanel": kind = NodeKind.PowerPanel; return true;
                case "Beacon": kind = NodeKind.Beacon; return true; // never part of a network
                default: return false;
            }
        }

        /// <summary>Returns the watts a block adds to its network.</summary>
        /// <param name="block">Storage block.</param>
        /// <returns>Watts from the block's XML; 0 if it uses none.</returns>
        public static int Watts(Block block) => block is BlockPowered powered ? System.Math.Max(0, powered.RequiredPower) : 0;

        public static NodeId ToNodeId(Vector3i pos) => new NodeId(PositionKey.Pack(pos.x, pos.y, pos.z));

        public static Vector3i FromNodeId(NodeId id)
        {
            PositionKey.Unpack(id.Value, out int x, out int y, out int z);
            return new Vector3i(x, y, z);
        }
    }
}
