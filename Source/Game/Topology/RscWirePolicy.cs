using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    // Server-side decision for a wire that a player is about to make.
    // NET-06: only a controller, or a dock that stands alone, may be wired from the game's own power; storage
    // blocks only feed storage blocks. NET-04: a wire between two networks is rejected.
    internal static class RscWirePolicy
    {
        /// <summary>Decides on a wire.</summary>
        /// <param name="childPos">Block picked second.</param>
        /// <param name="parentPos">Block picked first.</param>
        /// <param name="bothStorage">True if RSC has to make this wire itself, because it runs between storage blocks.</param>
        /// <returns>Whether it is allowed, the reason for the log, and the message for the player.</returns>
        public static (bool allowed, string reason, string tooltipKey) Evaluate(Vector3i childPos, Vector3i parentPos, out bool bothStorage)
        {
            bothStorage = false;
            var world = GameManager.Instance.World;
            if (world == null)
                return (true, "no world", null);
            NodeKind? childKind = KindAt(world, childPos), parentKind = KindAt(world, parentPos);
            if (!childKind.HasValue && !parentKind.HasValue)
                return (true, "not an RSC wire", null);
            if (childKind == NodeKind.Conduit || parentKind == NodeKind.Conduit)
                return (false, "conduits never accept wires", ConnectionMode.Conduits ? "rscWireSwitchFirst" : "rscWireNoConduit");
            switch (NetworkRegistry.EvaluateWireKinds(childKind, parentKind))
            {
                case LinkCheck.VanillaChild:
                    return (false, "storage blocks cannot power vanilla devices", "rscWireVanillaChild");
                case LinkCheck.VanillaParent:
                    return (false, "only a storage controller can connect to vanilla wiring", "rscWireVanillaParent");
            }
            if (!childKind.HasValue || !parentKind.HasValue)
                return (true, "vanilla power", null);
            if (ConnectionMode.Conduits)
                return (false, "this world still uses conduits", "rscWireSwitchFirst");
            bothStorage = true;
            switch (WireTopology.Check(parentPos, childPos))
            {
                case LinkCheck.ControllerConflict:
                    return (false, "would join two storage controllers", "rscWireConflict");
                case LinkCheck.WireLimit:
                    return (false, "too many wires out of one block", "ttWireLimit");
                default:
                    return (true, "ok", null);
            }
        }

        private static NodeKind? KindAt(World world, Vector3i pos) =>
            RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var kind, out _) ? kind : (NodeKind?)null;
    }
}
