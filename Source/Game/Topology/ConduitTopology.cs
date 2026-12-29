using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    // Loaded-block index, maintained by lifecycle hooks. Unknown frontier chunks
    // fail closed; no global world scans or chunk observers are introduced.
    internal static class ConduitTopology
    {
        private static readonly Dictionary<NodeId, ConduitGraph.Part> Parts = new Dictionary<NodeId, ConduitGraph.Part>();
        private static NetworkRegistry _graph;
        private static bool _powerDirty = true;
        private static readonly HashSet<NodeId> VerifiedPower = new HashSet<NodeId>();
        public static IEnumerable<ConduitGraph.Part> Known => Parts.Values;
        public static bool Active => ConnectionMode.Conduits;

        public static void Track(Vector3i pos, BlockValue value)
        {
            var id = RscBlocks.ToNodeId(pos);
            if (value.ischild || !RscBlocks.TryGetRole(value.Block, out var kind, out var tier))
            { Remove(pos); return; }
            byte caps = kind == NodeKind.Conduit ? (byte)(value.meta2and1 & 63) : (byte)0;
            int watts = value.Block is BlockPowered powered ? Math.Max(0, powered.RequiredPower) : 0;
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
            _graph = null; _powerDirty = true; VerifiedPower.Clear();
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

        public static void RefreshPower()
        {
            if (!Active || !ConnectionMode.Ready || !ConnectionManager.Instance.IsServer) return;
            var pm = PowerManager.Instance;
            if (pm == null) return;
            bool dirty = _powerDirty;
            _powerDirty = false;
            var graph = Snapshot();
            foreach (var part in Parts.Values)
            {
                var item = pm.GetPowerItemByWorldPos(RscBlocks.FromNodeId(part.Id));
                if (item == null) continue;
                // Migration cleanup is idempotent, including late-loaded wire TE
                // data. Non-controller RSC devices have no electrical parents.
                if (item.Parent != null && ((part.Kind != NodeKind.Controller && part.Kind != NodeKind.Dock) ||
                    RscBlocks.TryGetRole(Block.list[item.Parent.BlockID], out _, out _)))
                {
                    Detach(item);
                }
                foreach (var child in item.Children.ToArray()) Detach(child);
                if (part.Kind != NodeKind.Controller || part.Tier != ControllerTier.Advanced) continue;
                int watts = ConduitGraph.Demand(graph, part.Id, Parts);
                if (watts < 0) { VerifiedPower.Remove(part.Id); watts = ushort.MaxValue; }
                if (dirty || item.RequiredPower != watts)
                {
                    VerifiedPower.Remove(part.Id);
                    item.isPowered = false;
                    item.RequiredPower = (ushort)watts;
                    item.TileEntity?.SetModified();
                    item.SendHasLocalChangesToRoot();
                }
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

        public static bool Powered(NodeId controller)
        {
            RefreshPower();
            var item = ServerTopology.PowerItemAt(RscBlocks.FromNodeId(controller));
            return VerifiedPower.Contains(controller) && item != null && item.IsPowered && item.Parent != null;
        }

        public static void Allocated(PowerItem item)
        {
            if (!Active || !ConnectionManager.Instance.IsServer) return;
            var id = RscBlocks.ToNodeId(item.Position);
            if (Parts.TryGetValue(id, out var part) && part.Kind == NodeKind.Controller && part.Tier == ControllerTier.Advanced
                && ConduitGraph.Demand(Snapshot(), id, Parts) == item.RequiredPower)
                VerifiedPower.Add(id);
        }

        public static void BeginAllocation(PowerSource source, bool force = false)
        {
            if (!Active || !ConnectionMode.Ready || !ConnectionManager.Instance.IsServer || (!force && !source.hasChangesLocal)) return;
            foreach (var part in Parts.Values)
            {
                if (part.Kind != NodeKind.Controller || part.Tier != ControllerTier.Advanced) continue;
                var item = ServerTopology.PowerItemAt(RscBlocks.FromNodeId(part.Id));
                if (item == null) continue;
                var parent = item.Parent;
                while (parent != null && parent != source) parent = parent.Parent;
                if (parent == null) continue;
                VerifiedPower.Remove(part.Id);
                item.isPowered = false;
            }
        }

        public static string Describe(Vector3i pos)
        {
            if (!ConnectionMode.Ready) return "RSC world connections are not ready";
            if (!Active) return "Legacy wire mode. Back up the save before converting to conduits.";
            var graph = Snapshot();
            var id = RscBlocks.ToNodeId(pos);
            if (!graph.Contains(id)) return "Disconnected";
            var state = graph.GetStatus(id);
            if (state.State == NodeState.Conflict) return "Conflict: separate the paths joining controllers";
            if (!state.Controller.HasValue) return "Disconnected: connect this device to one controller";
            if (!Complete(id)) return "Unverified: part of the conduit path is not loaded";
            var controller = state.Controller.Value;
            bool advanced = graph.TierOf(controller) == ControllerTier.Advanced;
            return (advanced ? (Powered(controller) ? "Powered" : "No power / awaiting allocation") : "Unpowered simple network")
                + "; " + graph.Members(controller).Count + " nodes; "
                + (advanced ? ConduitGraph.Demand(graph, controller, Parts) : 0) + " W; controller " + RscBlocks.FromNodeId(controller);
        }

        public static void Reset() { Parts.Clear(); Invalidate(); }
    }

    [HarmonyPatch(typeof(PowerManager), nameof(PowerManager.Update))]
    internal static class ConduitDemandPatch
    {
        private static void Prefix() => ConduitTopology.RefreshPower();
    }

    [HarmonyPatch(typeof(PowerItem), nameof(PowerItem.HandlePowerReceived))]
    internal static class ConduitAllocationPatch
    {
        private static void Postfix(PowerItem __instance) => ConduitTopology.Allocated(__instance);
    }

    [HarmonyPatch]
    internal static class ConduitBeginAllocationPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PowerSource), nameof(PowerSource.HandleSendPower));
            yield return AccessTools.DeclaredMethod(typeof(PowerBatteryBank), nameof(PowerSource.HandleSendPower));
            yield return AccessTools.DeclaredMethod(typeof(PowerSolarPanel), nameof(PowerSource.HandleSendPower));
        }
        private static void Prefix(PowerSource __instance) => ConduitTopology.BeginAllocation(__instance);
    }

    [HarmonyPatch(typeof(PowerBatteryBank), nameof(PowerBatteryBank.HandlePowerReceived))]
    internal static class ConduitBatteryAllocationPatch
    {
        private static void Prefix(PowerBatteryBank __instance) => ConduitTopology.BeginAllocation(__instance, true);
    }
}
