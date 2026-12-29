using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    /// <summary>
    /// Power for storage networks. An advanced controller is the only block that draws from the game's electricity:
    /// it asks for the watts of its whole network and hands them on. The other blocks draw nothing themselves, so
    /// a network is either powered or not, however long its wires are.
    /// </summary>
    internal static class NetworkPower
    {
        /// <summary>A wired block whose wires show whether its network is working.</summary>
        private sealed class Light
        {
            public PowerItem Item;
            public NodeId? Controller;
            public bool Advanced;
        }

        private static readonly Dictionary<NodeId, int> Demands = new Dictionary<NodeId, int>();
        // Controllers that were given what they ask for now. An old allocation never counts for a grown network.
        private static readonly HashSet<NodeId> Verified = new HashSet<NodeId>();
        private static readonly List<Light> Lights = new List<Light>();
        private static readonly HashSet<NodeId> Lit = new HashSet<NodeId>();
        private static bool _dirty = true;

        /// <summary>Has the demand worked out again after the network changed.</summary>
        public static void Invalidate() => _dirty = true;

        /// <summary>Forgets everything about the current world.</summary>
        public static void Reset()
        {
            Demands.Clear();
            Verified.Clear();
            Lights.Clear();
            Lit.Clear();
            _dirty = true;
        }

        /// <summary>Tells whether an advanced controller has all the power its network needs.</summary>
        /// <param name="controller">Controller block.</param>
        /// <returns>True if the network is powered.</returns>
        public static bool Powered(NodeId controller)
        {
            Refresh();
            return Working(controller);
        }

        /// <summary>Brings the game's power demand in line with the storage networks. Host only.</summary>
        public static void Refresh()
        {
            if (!ConnectionMode.Ready || !ConnectionManager.Instance.IsServer || PowerManager.Instance == null)
                return;
            if (ConnectionMode.Conduits)
                ConduitTopology.DetachWires();
            bool dirty = _dirty;
            _dirty = false;
            if (dirty)
                Measure();
            foreach (var pair in Demands)
            {
                var item = ItemOf(pair.Key);
                if (item == null)
                    continue;
                // A demand too large for the game is never met, rather than wrapping round to a small one.
                ushort watts = pair.Value < 0 ? ushort.MaxValue : (ushort)pair.Value;
                if (item.RequiredPower == watts && (!dirty || Verified.Contains(pair.Key)))
                    continue;
                Verified.Remove(pair.Key);
                item.isPowered = false;
                item.RequiredPower = watts;
                item.TileEntity?.SetModified();
                item.SendHasLocalChangesToRoot();
            }
            foreach (var light in Lights)
                Show(light);
        }

        /// <summary>Records that the game gave a controller the power it asked for.</summary>
        /// <param name="item">Power item that was just served.</param>
        public static void Allocated(PowerItem item)
        {
            if (!ConnectionManager.Instance.IsServer)
                return;
            var id = RscBlocks.ToNodeId(item.Position);
            if (!_dirty && Demands.TryGetValue(id, out int watts) && watts == item.RequiredPower)
                Verified.Add(id);
        }

        /// <summary>Withdraws the power of every controller on a source that is about to share it out again.</summary>
        /// <param name="source">Power source.</param>
        /// <param name="force">Also when the source reports no change.</param>
        public static void BeginAllocation(PowerSource source, bool force = false)
        {
            if (!ConnectionMode.Ready || !ConnectionManager.Instance.IsServer || (!force && !source.hasChangesLocal))
                return;
            foreach (var id in Demands.Keys)
            {
                var item = ItemOf(id);
                var parent = item?.Parent;
                while (parent != null && parent != source)
                    parent = parent.Parent;
                if (parent == null)
                    continue;
                Verified.Remove(id);
                item.isPowered = false;
            }
        }

        private static void Measure()
        {
            var graph = ServerTopology.Snapshot();
            var parts = ServerTopology.Parts;
            Demands.Clear();
            foreach (var part in parts.Values.Where(p => p.Kind == NodeKind.Controller && p.Tier == ControllerTier.Advanced))
                Demands[part.Id] = ConduitGraph.Demand(graph, part.Id, parts);
            Verified.IntersectWith(Demands.Keys);
            Lights.Clear();
            if (ConnectionMode.Conduits)
                return;
            foreach (var part in parts.Values.Where(p => !Demands.ContainsKey(p.Id)))
                SetOwnDemand(part);
            foreach (var part in parts.Values)
            {
                var item = ItemOf(part.Id);
                // A dock with its own power is a plain electrical device, which the game looks after.
                if (item == null || OwnPower(part, item))
                    continue;
                var controller = graph.GetStatus(part.Id).Controller;
                Lights.Add(new Light { Item = item, Controller = controller,
                    Advanced = controller.HasValue && graph.TierOf(controller.Value) == ControllerTier.Advanced });
            }
        }

        // The controller already pays for this block, so the game must not charge for it a second time.
        private static void SetOwnDemand(ConduitGraph.Part part)
        {
            var item = ItemOf(part.Id);
            ushort watts = item != null && OwnPower(part, item) ? (ushort)part.Watts : (ushort)0;
            if (item == null || item.RequiredPower == watts)
                return;
            item.RequiredPower = watts;
            item.SendHasLocalChangesToRoot();
        }

        private static bool OwnPower(ConduitGraph.Part part, PowerItem item) =>
            part.Kind == NodeKind.Dock && item.Parent != null && !WireTopology.IsStorage(item.Parent);

        // The powered flag of a storage block says whether its network works. The game already sends that flag to
        // the other players, and the purple flow in the wires is drawn from it.
        private static void Show(Light light)
        {
            bool working = light.Controller.HasValue && (!light.Advanced || Working(light.Controller.Value));
            var id = RscBlocks.ToNodeId(light.Item.Position);
            bool own = Demands.ContainsKey(id);
            if (Lit.Contains(id) == working && (own || light.Item.isPowered == working))
                return;
            if (working)
                Lit.Add(id);
            else
                Lit.Remove(id);
            // An advanced controller's own flag belongs to the game's power system.
            if (!own)
                light.Item.isPowered = working;
            light.Item.TileEntity?.SetModified();
            light.Item.TileEntity?.MarkWireDirty();
        }

        private static bool Working(NodeId controller)
        {
            var item = ItemOf(controller);
            return Verified.Contains(controller) && item != null && item.IsPowered && item.Parent != null;
        }

        private static PowerItem ItemOf(NodeId id) => ServerTopology.PowerItemAt(RscBlocks.FromNodeId(id));
    }

    [HarmonyPatch(typeof(PowerManager), nameof(PowerManager.Update))]
    internal static class NetworkDemandPatch
    {
        private static void Prefix() => NetworkPower.Refresh();
    }

    [HarmonyPatch(typeof(PowerItem), nameof(PowerItem.HandlePowerReceived))]
    internal static class NetworkAllocationPatch
    {
        private static void Postfix(PowerItem __instance) => NetworkPower.Allocated(__instance);
    }

    [HarmonyPatch]
    internal static class BeginAllocationPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(PowerSource), nameof(PowerSource.HandleSendPower));
            yield return AccessTools.DeclaredMethod(typeof(PowerBatteryBank), nameof(PowerSource.HandleSendPower));
            yield return AccessTools.DeclaredMethod(typeof(PowerSolarPanel), nameof(PowerSource.HandleSendPower));
        }

        private static void Prefix(PowerSource __instance) => NetworkPower.BeginAllocation(__instance);
    }

    [HarmonyPatch(typeof(PowerBatteryBank), nameof(PowerBatteryBank.HandlePowerReceived))]
    internal static class BatteryAllocationPatch
    {
        private static void Prefix(PowerBatteryBank __instance) => NetworkPower.BeginAllocation(__instance, true);
    }
}
