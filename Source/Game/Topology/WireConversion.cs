using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Game.Topology
{
    /// <summary>
    /// Replaces the conduits of an older world with wires. Every block, its settings and its contents stay where
    /// they are; only the connections change. It can be used again at any controller, so a network that was not
    /// loaded during the switch, or wires lost in a crash right after it, can be caught up later.
    /// </summary>
    internal static class WireConversion
    {
        private const int ListedBlocks = 3;

        /// <summary>The wires for some networks, and the blocks that need the player's attention.</summary>
        private sealed class Plan
        {
            public readonly List<WireMove> Wires = new List<WireMove>();
            public readonly List<NodeId> Unreached = new List<NodeId>();
        }

        /// <summary>Tells whether a controller should offer the switch.</summary>
        /// <param name="world">Current world.</param>
        /// <param name="controller">Controller position.</param>
        /// <returns>True in a conduit world, or where old conduits still touch the controller.</returns>
        public static bool Offered(WorldBase world, Vector3i controller)
        {
            if (ConnectionMode.Conduits)
                return true;
            for (int f = 0; f < 6; f++)
            {
                var next = controller + new Vector3i(ConduitGraph.Dx[f], ConduitGraph.Dy[f], ConduitGraph.Dz[f]);
                if (RscBlocks.TryGetRole(world.GetBlock(next).Block, out var kind, out _) && kind == NodeKind.Conduit)
                    return true;
            }
            return false;
        }

        /// <summary>Describes what the switch would do.</summary>
        /// <param name="controller">Controller the player is using.</param>
        /// <param name="possible">False if there is nothing to do or something has to be fixed first.</param>
        /// <returns>Message for the player.</returns>
        public static string Preview(Vector3i controller, out bool possible)
        {
            string problem = Problem(controller);
            possible = problem == null;
            if (!possible)
                return problem;
            var plan = PlanAll(controller);
            possible = ConnectionMode.Conduits || plan.Wires.Count > 0;
            if (!possible)
                return plan.Unreached.Count == 0 ? "Everything on these conduits is already wired." : Missed(plan).Trim();
            string text = (ConnectionMode.Conduits ? "This whole world will use wires instead of conduits. " : "")
                + "New wires: " + plan.Wires.Count + "." + Missed(plan);
            int away = ConnectionMode.Conduits ? ControllersNotLoaded() : 0;
            return away == 0 ? text : text + "\n\nNot loaded now: " + away
                + " other controller(s). Use this action there afterwards.";
        }

        /// <summary>Switches the world to wires if needed, then makes the wires.</summary>
        /// <param name="controller">Controller the player is using.</param>
        /// <returns>Message for the player.</returns>
        public static string Apply(Vector3i controller)
        {
            string problem = Problem(controller);
            if (problem != null)
                return problem;
            // The networks have to be read before the switch, which changes what counts as connected.
            var controllers = Controllers(controller);
            if (ConnectionMode.Conduits)
            {
                if (!ConnectionMode.EnableWires())
                    return "The choice could not be saved, so nothing was changed.";
                Providers.TransferQueue.Reset();
                Providers.TransferService.Reset();
                RscLog.Out("Host switched this world from conduits to wires");
            }
            var plan = PlanFor(controllers);
            int made = plan.Wires.Count(w => WireTopology.Join(RscBlocks.FromNodeId(w.Parent.Value), RscBlocks.FromNodeId(w.Child)) == LinkCheck.Ok);
            NetworkPower.Refresh();
            string result = "Wires made: " + made + " of " + plan.Wires.Count + "." + Missed(plan);
            RscLog.Out("Conduits replaced. " + result.Replace("\n\n", " "));
            return result + "\n\nThe old conduits do nothing now. Leave them, or pick them up once nothing rests on them.";
        }

        private static string Problem(Vector3i controller)
        {
            if (Crafting.CraftService.HasActiveWork)
                return "Finish all terminal crafting first.";
            var graph = ConduitTopology.Snapshot();
            var id = RscBlocks.ToNodeId(controller);
            if (!graph.Contains(id))
                return "This controller is not loaded yet. Try again.";
            if (ConnectionMode.Conduits ? ConduitGraph.HasConflict(graph) : graph.GetStatus(id).State == NodeState.Conflict)
                return "Some conduits join two controllers. Separate them first.";
            return null;
        }

        private static Plan PlanAll(Vector3i controller) => PlanFor(Controllers(controller));

        // The switch covers the world, so it wires every network that is loaded. Later uses only serve their own.
        private static List<NodeId> Controllers(Vector3i controller) => ConnectionMode.Conduits
            ? ConduitTopology.Known.Values.Where(p => p.Kind == NodeKind.Controller).Select(p => p.Id).OrderBy(id => id).ToList()
            : new List<NodeId> { RscBlocks.ToNodeId(controller) };

        private static Plan PlanFor(List<NodeId> controllers)
        {
            var plan = new Plan();
            var old = ConduitTopology.Snapshot();
            foreach (var controller in controllers)
            {
                var blocks = old.Members(controller).Where(id => old.KindOf(id) != NodeKind.Conduit);
                var wired = ConnectionMode.Conduits || !WireTopology.Parts.ContainsKey(controller)
                    ? new Dictionary<NodeId, int> { [controller] = 0 }
                    : WireTopology.Snapshot().Members(controller).ToDictionary(id => id, id => WirePlan.Path(id, WireTopology.ParentOf).Count - 1);
                plan.Wires.AddRange(WirePlan.Reach(wired, StorageWires, blocks, out var unreached));
                plan.Unreached.AddRange(unreached);
            }
            return plan;
        }

        // A conduit world drops every wire that leaves a storage block, so none counts before the switch.
        private static int StorageWires(NodeId id) => ConnectionMode.Conduits ? 0 : WireTopology.ChildCount(id);

        private static string Missed(Plan plan)
        {
            if (plan.Unreached.Count == 0)
                return "";
            var world = GameManager.Instance.World;
            var names = plan.Unreached.Take(ListedBlocks).Select(id => RscBlocks.FromNodeId(id))
                .Select(pos => world.GetBlock(pos).Block.GetLocalizedBlockName() + " " + pos);
            return "\n\nToo far for a wire: " + plan.Unreached.Count + " (" + string.Join(", ", names)
                + (plan.Unreached.Count > ListedBlocks ? ", ..." : "") + "). Place a Storage Relay in between and wire them by hand.";
        }

        private static int ControllersNotLoaded() => PowerManager.Instance.PowerItemDictionary.Values.Count(item =>
            RscBlocks.TryGetRole(Block.list[item.BlockID], out var kind, out _) && kind == NodeKind.Controller
            && !ConduitTopology.Known.ContainsKey(RscBlocks.ToNodeId(item.Position)));
    }
}
