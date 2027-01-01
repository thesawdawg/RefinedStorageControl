using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    /// <summary>What a block that controls others needs to know about its storage network. Host only.</summary>
    internal static class NetworkReach
    {
        /// <summary>Returns every block of a working network.</summary>
        /// <param name="pos">One of its blocks.</param>
        /// <param name="members">Positions of all its blocks, also where nothing is loaded.</param>
        /// <param name="problem">Why there is none, for the player.</param>
        public static bool TryMembers(Vector3i pos, out Vector3i[] members, out string problem)
        {
            members = null;
            var graph = ServerTopology.Snapshot();
            var id = RscBlocks.ToNodeId(pos);
            var status = graph.Contains(id) ? graph.GetStatus(id) : default;
            if (status.State != NodeState.Connected || !status.Controller.HasValue)
            {
                problem = "Wire this block to your storage network.";
                return false;
            }
            var controller = status.Controller.Value;
            // Conduits are only known where somebody is. Half a network would look as if blocks had been taken away.
            if (ConnectionMode.Conduits && !ConduitTopology.Complete(controller))
            {
                problem = "Part of the storage network is too far away.";
                return false;
            }
            if (graph.TierOf(controller) == ControllerTier.Advanced && !NetworkPower.Powered(controller))
            {
                problem = "The storage network has no power, so nothing can be switched.";
                return false;
            }
            members = graph.Members(controller).Select(RscBlocks.FromNodeId).ToArray();
            problem = "";
            return true;
        }

        /// <summary>Returns every block of a kind that is known, loaded or not.</summary>
        public static IEnumerable<Vector3i> Placed(NodeKind kind) =>
            ServerTopology.Parts.Values.Where(p => p.Kind == kind).Select(p => RscBlocks.FromNodeId(p.Id));

        /// <summary>Whether there is certainly no block of a kind at a position.</summary>
        public static bool IsGone(Vector3i pos, NodeKind kind) => IsLoaded(pos) && !IsThere(pos, kind);

        /// <summary>Whether a block of a kind is at a position.</summary>
        public static bool IsThere(Vector3i pos, NodeKind kind) =>
            RscBlocks.TryGetRole(GameManager.Instance.World.GetBlock(pos).Block, out var role, out _) && role == kind;

        public static bool IsLoaded(Vector3i pos) => GameManager.Instance.World.GetChunkFromWorldPos(pos) != null;

        /// <summary>Returns a position as the save files know it.</summary>
        public static long Key(Vector3i pos) => PositionKey.Pack(pos.x, pos.y, pos.z);

        /// <summary>Returns the position of a <see cref="Key"/>.</summary>
        public static Vector3i Place(long key)
        {
            PositionKey.Unpack(key, out int x, out int y, out int z);
            return new Vector3i(x, y, z);
        }
    }
}
