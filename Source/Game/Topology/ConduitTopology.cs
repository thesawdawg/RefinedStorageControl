using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    // Loaded-block index, maintained by lifecycle hooks. Unknown frontier chunks
    // fail closed; no global world scans or chunk observers are introduced.
    internal static class ConduitTopology
    {
        private static readonly Dictionary<NodeId, ConduitGraph.Part> Parts = new Dictionary<NodeId, ConduitGraph.Part>();
        private static NetworkRegistry _graph;
        public static IReadOnlyDictionary<NodeId, ConduitGraph.Part> Known => Parts;
        public static bool Active => ConnectionMode.Conduits;

        public static void Track(Vector3i pos, BlockValue value)
        {
            var id = RscBlocks.ToNodeId(pos);
            if (value.ischild || !RscBlocks.TryGetRole(value.Block, out var kind, out var tier))
            { Remove(pos); return; }
            byte caps = kind == NodeKind.Conduit ? (byte)(value.meta2and1 & 63) : (byte)0;
            int watts = RscBlocks.Watts(value.Block);
            if (Parts.TryGetValue(id, out var old) && old.Kind == kind && old.Tier == tier && old.Caps == caps && old.Watts == watts)
                return;
            Parts[id] = new ConduitGraph.Part { X = pos.x, Y = pos.y, Z = pos.z, Kind = kind, Tier = tier, Caps = caps, Watts = watts };
            Invalidate();
        }

        public static void Remove(Vector3i pos)
        {
            if (Parts.Remove(RscBlocks.ToNodeId(pos))) Invalidate();
        }

        /// <summary>
        /// Returns an object that stays the same while a placed RSC block stays loaded, so a held review can tell
        /// that its block was replaced or reloaded. A tile entity cannot serve here: the game creates it only when
        /// the wire tool touches a block, which blocks joined by conduits never need.
        /// </summary>
        /// <param name="pos">Block position.</param>
        /// <returns>The block's current placement, or null if no RSC block is loaded there.</returns>
        public static object Placement(Vector3i pos) => Parts.TryGetValue(RscBlocks.ToNodeId(pos), out var part) ? part : null;

        public static void Invalidate()
        {
            _graph = null;
            if (Active) NetworkPower.Invalidate();
        }

        public static NetworkRegistry Snapshot() => _graph ?? (_graph = ConduitGraph.Build(Parts.Values));

        public static bool CanApply(Vector3i pos, BlockValue value)
        {
            if (!ConnectionMode.Ready) return true; // UI prediction only; server access remains gated
            if (!Active || !RscBlocks.TryGetRole(value.Block, out var kind, out var tier)) return true;
            var proposed = new Dictionary<NodeId, ConduitGraph.Part>(Parts);
            var id = RscBlocks.ToNodeId(pos);
            proposed[id] = new ConduitGraph.Part { X = pos.x, Y = pos.y, Z = pos.z, Kind = kind, Tier = tier,
                Caps = kind == NodeKind.Conduit ? (byte)(value.meta2and1 & 63) : (byte)0 };
            return ConduitGraph.Build(proposed.Values).GetStatus(id).State != NodeState.Conflict;
        }

        public static bool Complete(NodeId member)
        {
            var world = GameManager.Instance.World;
            var graph = Snapshot();
            if (world == null || !graph.Contains(member)) return false;
            // Inspect every enabled frontier, including capped counterpart nodes.
            var status = graph.GetStatus(member);
            if (!status.Controller.HasValue) return false;
            foreach (var id in graph.Members(status.Controller.Value))
            {
                var part = Parts[id];
                for (int f = 0; f < 6; f++)
                {
                    if ((part.Caps & (1 << f)) != 0) continue;
                    var neighbor = Neighbor(part, f);
                    if (neighbor.y < 0 || neighbor.y > 255) continue;
                    if (world.GetChunkFromWorldPos(neighbor) == null) return false;
                }
            }
            return true;
        }

        public static Vector3i Neighbor(ConduitGraph.Part part, int face) =>
            new Vector3i(part.X + ConduitGraph.Dx[face], part.Y + ConduitGraph.Dy[face], part.Z + ConduitGraph.Dz[face]);

        public static byte VisibleFaces(WorldBase world, Vector3i pos)
        {
            var value = world.GetBlock(pos);
            if (value.ischild || !RscBlocks.TryGetRole(value.Block, out var kind, out _) || kind == NodeKind.Beacon) return 0;
            var part = new ConduitGraph.Part { Kind = kind, Caps = kind == NodeKind.Conduit ? (byte)(value.meta2and1 & 63) : (byte)0 };
            byte result = 0;
            for (int f = 0; f < 6; f++)
            {
                var p = new Vector3i(pos.x + ConduitGraph.Dx[f], pos.y + ConduitGraph.Dy[f], pos.z + ConduitGraph.Dz[f]);
                var n = world.GetBlock(p);
                if (n.ischild || !RscBlocks.TryGetRole(n.Block, out var nk, out _) || nk == NodeKind.Beacon) continue;
                var other = new ConduitGraph.Part { Kind = nk, Caps = nk == NodeKind.Conduit ? (byte)(n.meta2and1 & 63) : (byte)0 };
                if (ConduitGraph.Joins(part, other, f)) result |= (byte)(1 << f);
            }
            return result;
        }

        /// <summary>Takes storage wires off the game's wire tree. In a conduit world only controllers and docks
        /// have a wire, and it comes from the game's own power.</summary>
        public static void DetachWires()
        {
            var pm = PowerManager.Instance;
            foreach (var part in Parts.Values)
            {
                var item = pm.GetPowerItemByWorldPos(RscBlocks.FromNodeId(part.Id));
                if (item == null) continue;
                // Repeated because wire data can arrive late, with a chunk that loads after the world.
                if (item.Parent != null && ((part.Kind != NodeKind.Controller && part.Kind != NodeKind.Dock)
                    || WireTopology.IsStorage(item.Parent)))
                    Detach(item);
                foreach (var child in item.Children.ToArray()) Detach(child);
            }
        }

        private static void Detach(PowerItem item)
        {
            var parent = item.Parent;
            PowerManager.Instance.RemoveParent(item);
            if (item.TileEntity != null)
            {
                item.TileEntity.parentPosition = new Vector3i(-9999, -9999, -9999);
                item.TileEntity.SetModified();
                item.TileEntity.SendWireData();
            }
            if (parent?.TileEntity != null)
            {
                parent.TileEntity.CreateWireDataFromPowerItem();
                parent.TileEntity.SetModified();
                parent.TileEntity.SendWireData();
            }
        }

        public static void Reset() { Parts.Clear(); Invalidate(); }
    }
}
