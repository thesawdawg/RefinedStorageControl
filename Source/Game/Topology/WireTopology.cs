using System.Collections.Generic;
using HarmonyLib;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    /// <summary>
    /// The storage network of a world that uses wires, read from the game's own wire tree. The game saves that tree
    /// for the whole world, so blocks that are not loaded keep their place in the network. Data never passes
    /// through a block that is not part of RSC.
    /// </summary>
    internal static class WireTopology
    {
        private static Dictionary<NodeId, ConduitGraph.Part> _parts;
        private static NetworkRegistry _graph;

        /// <summary>Every wired storage block in the world.</summary>
        public static IReadOnlyDictionary<NodeId, ConduitGraph.Part> Parts
        {
            get
            {
                if (_parts == null)
                    Build();
                return _parts;
            }
        }

        /// <summary>Returns the current network graph.</summary>
        /// <returns>A graph that must not be changed.</returns>
        public static NetworkRegistry Snapshot()
        {
            if (_graph == null)
                Build();
            return _graph;
        }

        /// <summary>Drops the cached network after a wire or block changed.</summary>
        public static void Invalidate()
        {
            _parts = null;
            _graph = null;
        }

        /// <summary>Tells whether a power item belongs to a storage block.</summary>
        /// <param name="item">Power item, or null.</param>
        /// <returns>True for a storage block that can be wired.</returns>
        public static bool IsStorage(PowerItem item) => TryGetRole(item, out _, out _);

        /// <summary>Checks a wire between two storage blocks without making it.</summary>
        /// <param name="first">Block picked first.</param>
        /// <param name="second">Block picked second.</param>
        /// <returns>Ok, or why the wire is not possible.</returns>
        public static LinkCheck Check(Vector3i first, Vector3i second) => Plan(first, second, out _);

        /// <summary>Wires two storage blocks together, in whichever order they were picked. Host only.</summary>
        /// <param name="first">Block picked first.</param>
        /// <param name="second">Block picked second.</param>
        /// <returns>Ok, or why the wire was not made.</returns>
        public static LinkCheck Join(Vector3i first, Vector3i second)
        {
            if (EnsureTile(first) == null || EnsureTile(second) == null)
                return LinkCheck.UnknownNode;
            var check = Plan(first, second, out var moves);
            if (check != LinkCheck.Ok)
                return check;
            var parents = new HashSet<PowerItem>();
            var manager = PowerManager.Instance;
            foreach (var move in moves)
            {
                var child = ItemOf(move.Child);
                if (child.Parent != null)
                    parents.Add(child.Parent);
                if (!move.Parent.HasValue)
                {
                    manager.RemoveParent(child);
                    continue;
                }
                var parent = ItemOf(move.Parent.Value);
                manager.SetParent(child, parent);
                parents.Add(parent);
            }
            foreach (var parent in parents)
                Redraw(parent.TileEntity);
            return check;
        }

        /// <summary>
        /// Returns a storage block's tile entity. The game creates it only when the wire tool first touches the
        /// block, and only for the player who holds it, so other blocks and players need it made here.
        /// </summary>
        /// <param name="pos">Block position.</param>
        /// <returns>The tile entity, or null if no storage block is loaded there.</returns>
        public static TileEntityPowered EnsureTile(Vector3i pos)
        {
            var world = GameManager.Instance.World;
            if (world.GetTileEntity(pos) is TileEntityPowered existing)
                return existing;
            if (!(world.GetChunkFromWorldPos(pos) is Chunk chunk) || !(world.GetBlock(pos).Block is BlockPowered block)
                || !RscBlocks.TryGetRole(block, out _, out _))
                return null;
            var tile = block.CreateTileEntity(chunk);
            tile.localChunkPos = World.toBlock(pos);
            var model = chunk.GetBlockEntity(pos);
            if (model != null)
                tile.BlockTransform = model.transform;
            tile.InitializePowerData();
            chunk.AddTileEntity(tile);
            return tile;
        }

        /// <summary>Returns the storage block a storage block hangs from.</summary>
        /// <param name="id">Block to look up.</param>
        /// <returns>The parent, or null if there is none or it is not part of RSC.</returns>
        public static NodeId? ParentOf(NodeId id)
        {
            var parent = ItemOf(id)?.Parent;
            return IsStorage(parent) ? RscBlocks.ToNodeId(parent.Position) : (NodeId?)null;
        }

        /// <summary>Counts the wires that leave a block.</summary>
        /// <param name="id">Block to look up.</param>
        /// <returns>Number of wires.</returns>
        public static int ChildCount(NodeId id) => ItemOf(id)?.Children.Count ?? 0;

        private static LinkCheck Plan(Vector3i first, Vector3i second, out List<WireMove> moves) =>
            WirePlan.Join(Snapshot(), ParentOf, ChildCount, RscBlocks.ToNodeId(first), RscBlocks.ToNodeId(second), out moves);

        private static PowerItem ItemOf(NodeId id) => ServerTopology.PowerItemAt(RscBlocks.FromNodeId(id));

        private static void Redraw(TileEntityPowered tile)
        {
            if (tile == null)
                return;
            tile.CreateWireDataFromPowerItem();
            tile.SetModified();
            tile.SendWireData();
            tile.RemoveWires();
            tile.DrawWires();
        }

        private static void Build()
        {
            _parts = new Dictionary<NodeId, ConduitGraph.Part>();
            _graph = new NetworkRegistry();
            var manager = PowerManager.Instance;
            if (manager == null)
                return;
            foreach (var item in manager.PowerItemDictionary.Values)
            {
                if (!TryGetRole(item, out var kind, out var tier))
                    continue;
                var pos = item.Position;
                var part = new ConduitGraph.Part { X = pos.x, Y = pos.y, Z = pos.z, Kind = kind, Tier = tier,
                    Watts = RscBlocks.Watts(Block.list[item.BlockID]) };
                _parts.Add(part.Id, part);
                _graph.AddNode(part.Id, kind, tier);
            }
            // LoadLink skips the checks: a saved network with two controllers must show as a conflict, not be hidden.
            foreach (var id in _parts.Keys)
                if (ParentOf(id) is NodeId parent)
                    _graph.LoadLink(id, parent);
        }

        // The block's ID is saved with the wire, so this also works where the world is not loaded.
        private static bool TryGetRole(PowerItem item, out NodeKind kind, out ControllerTier? tier)
        {
            kind = default;
            tier = null;
            return item != null && RscBlocks.TryGetRole(Block.list[item.BlockID], out kind, out tier) && kind != NodeKind.Conduit;
        }
    }

    // Every change to the game's wire tree goes through one of these methods, including loading a save.
    [HarmonyPatch]
    internal static class WireTreePatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PowerManager), nameof(PowerManager.SetParent), new[] { typeof(PowerItem), typeof(PowerItem) });
            yield return AccessTools.DeclaredMethod(typeof(PowerManager), nameof(PowerManager.RemoveParent));
            yield return AccessTools.DeclaredMethod(typeof(PowerManager), nameof(PowerManager.RemoveChild));
            yield return AccessTools.DeclaredMethod(typeof(PowerManager), nameof(PowerManager.AddPowerNode));
            yield return AccessTools.DeclaredMethod(typeof(PowerManager), nameof(PowerManager.RemovePowerNode));
        }

        private static void Postfix(PowerItem __0)
        {
            if (!WireTopology.IsStorage(__0))
                return;
            WireTopology.Invalidate();
            NetworkPower.Invalidate();
        }
    }
}
