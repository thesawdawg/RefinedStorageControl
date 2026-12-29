using System;
using System.Collections.Generic;
using System.Linq;

namespace RefinedStorageControl.Core
{
    /// <summary>One change to the wire tree: a block gets a new parent, or none.</summary>
    public readonly struct WireMove
    {
        public WireMove(NodeId child, NodeId? parent)
        {
            Child = child;
            Parent = parent;
        }

        public NodeId Child { get; }
        public NodeId? Parent { get; }
    }

    /// <summary>
    /// Works out wire changes between storage blocks. The game stores wires as a tree in which every block has at
    /// most one parent. A storage network has no direction, so the rules here pick the parent themselves and keep
    /// the controller at the top.
    /// </summary>
    public static class WirePlan
    {
        /// <summary>The game's wire tool reaches this far, in blocks.</summary>
        public const int MaxSpan = 15;

        /// <summary>The game's wire tool refuses a tenth wire out of a block.</summary>
        public const int MaxChildren = 9;

        // A block that is removed takes everything wired after it off the network, so a longer wire to a block near
        // the controller is worth more than a short one at the end of a chain.
        private const double DepthCost = 4;

        /// <summary>
        /// Plans a wire between two storage blocks, in whichever order they were picked. Joining never takes a block
        /// off the network it is on: the part without a controller is turned around to hang from the other one.
        /// </summary>
        /// <param name="graph">Current wire network.</param>
        /// <param name="parentOf">Storage block a block hangs from, or null.</param>
        /// <param name="childCount">Number of wires out of a block.</param>
        /// <param name="first">Block picked first; the parent when nothing else decides it.</param>
        /// <param name="second">Block picked second.</param>
        /// <param name="moves">Changes to make in order; empty unless the result is Ok.</param>
        /// <returns>Ok, or why the wire is not possible.</returns>
        public static LinkCheck Join(NetworkRegistry graph, Func<NodeId, NodeId?> parentOf, Func<NodeId, int> childCount,
            NodeId first, NodeId second, out List<WireMove> moves)
        {
            moves = new List<WireMove>();
            if (!graph.Contains(first) || !graph.Contains(second))
                return LinkCheck.UnknownNode;
            if (first == second)
                return LinkCheck.SelfLink;
            if (parentOf(first) == second || parentOf(second) == first)
                return LinkCheck.AlreadyLinked;

            NodeId parent = first, child = second;
            bool sameNetwork = graph.ComponentMembers(first).Contains(second);
            if (sameNetwork)
            {
                if (Path(first, parentOf).Contains(second))
                    (parent, child) = (second, first);
                if (childCount(parent) >= MaxChildren)
                    return LinkCheck.WireLimit;
                moves.Add(new WireMove(child, parent));
                return LinkCheck.Ok;
            }

            bool firstServed = graph.GetStatus(first).State != NodeState.Disconnected;
            bool secondServed = graph.GetStatus(second).State != NodeState.Disconnected;
            if (firstServed && secondServed)
                return LinkCheck.ControllerConflict;
            if (secondServed)
                (parent, child) = (second, first);

            var path = Path(child, parentOf);
            if (childCount(parent) >= MaxChildren || (path.Count > 1 && childCount(child) >= MaxChildren))
                return LinkCheck.WireLimit;
            // Detach first: the game ignores a wire that would close a circle.
            moves.Add(new WireMove(child, null));
            for (int i = 1; i < path.Count; i++)
                moves.Add(new WireMove(path[i], path[i - 1]));
            moves.Add(new WireMove(child, parent));
            return LinkCheck.Ok;
        }

        /// <summary>Plans wires that bring a set of blocks onto a network.</summary>
        /// <param name="start">Blocks already on the network and the number of wires between each and the controller.</param>
        /// <param name="childCount">Number of wires out of a block before the plan.</param>
        /// <param name="blocks">Blocks to connect.</param>
        /// <param name="unreached">Blocks that are too far from every other block, or found no free wire.</param>
        /// <returns>Pairs of blocks to join, in an order in which every parent is connected first.</returns>
        public static List<WireMove> Reach(IReadOnlyDictionary<NodeId, int> start, Func<NodeId, int> childCount,
            IEnumerable<NodeId> blocks, out List<NodeId> unreached)
        {
            var depth = start.ToDictionary(p => p.Key, p => p.Value);
            var wires = depth.Keys.ToDictionary(id => id, childCount);
            var waiting = new SortedSet<NodeId>(blocks.Where(id => !depth.ContainsKey(id)));
            var plan = new List<WireMove>();
            while (waiting.Count > 0)
            {
                double best = double.MaxValue;
                NodeId parent = default, child = default;
                foreach (var from in depth.Keys.OrderBy(id => id))
                {
                    if (wires[from] >= MaxChildren)
                        continue;
                    foreach (var to in waiting)
                    {
                        double span = Span(from, to), cost = span + DepthCost * depth[from];
                        if (span > MaxSpan || cost >= best)
                            continue;
                        (best, parent, child) = (cost, from, to);
                    }
                }
                if (best == double.MaxValue)
                    break;
                plan.Add(new WireMove(child, parent));
                waiting.Remove(child);
                wires[parent]++;
                // A block may bring wires of its own along, and gains one if it has to be turned around.
                wires[child] = childCount(child) + 1;
                depth[child] = depth[parent] + 1;
            }
            unreached = waiting.ToList();
            return plan;
        }

        /// <summary>Returns the length of a wire as the game measures it.</summary>
        /// <param name="a">One block.</param>
        /// <param name="b">The other block.</param>
        /// <returns>Distance in blocks.</returns>
        public static double Span(NodeId a, NodeId b)
        {
            PositionKey.Unpack(a.Value, out int ax, out int ay, out int az);
            PositionKey.Unpack(b.Value, out int bx, out int by, out int bz);
            double dx = ax - bx, dy = ay - by, dz = az - bz;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Lists a block and everything above it in the wire tree.</summary>
        /// <param name="id">Block to start at.</param>
        /// <param name="parentOf">Storage block a block hangs from, or null.</param>
        /// <returns>The block, its parent, and so on up to the top.</returns>
        public static List<NodeId> Path(NodeId id, Func<NodeId, NodeId?> parentOf)
        {
            var path = new List<NodeId> { id };
            for (var next = parentOf(id); next.HasValue && !path.Contains(next.Value); next = parentOf(next.Value))
                path.Add(next.Value);
            return path;
        }
    }
}
