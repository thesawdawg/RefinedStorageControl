using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using static Harness;

internal static class WirePlanTests
{
    // A wire tree that applies plans the way the game does, so a plan is judged by the tree it leaves behind.
    private sealed class Tree
    {
        private readonly Dictionary<NodeId, NodeId?> _parents = new Dictionary<NodeId, NodeId?>();
        private readonly Dictionary<NodeId, ControllerTier?> _tiers = new Dictionary<NodeId, ControllerTier?>();

        public NodeId Add(int x, ControllerTier? tier = null, NodeId? parent = null)
        {
            var id = new NodeId(PositionKey.Pack(x, 60, 0));
            _parents[id] = parent;
            _tiers[id] = tier;
            return id;
        }

        public NodeId? Parent(NodeId id) => _parents[id];
        public int Children(NodeId id) => _parents.Count(p => p.Value == id);

        public NetworkRegistry Graph()
        {
            var graph = new NetworkRegistry();
            foreach (var pair in _tiers)
                graph.AddNode(pair.Key, pair.Value.HasValue ? NodeKind.Controller : NodeKind.Hub, pair.Value);
            foreach (var pair in _parents.Where(p => p.Value.HasValue))
                graph.LoadLink(pair.Key, pair.Value.Value);
            return graph;
        }

        public LinkCheck Join(NodeId first, NodeId second)
        {
            var check = WirePlan.Join(Graph(), Parent, Children, first, second, out var moves);
            foreach (var move in moves)
            {
                Check(!move.Parent.HasValue || !WirePlan.Path(move.Parent.Value, Parent).Contains(move.Child),
                    "A planned wire must never close a circle, because the game would ignore it.");
                _parents[move.Child] = move.Parent;
            }
            return check;
        }
    }

    public static void Run()
    {
        foreach (bool backwards in new[] { false, true })
        {
            var tree = new Tree();
            var controller = tree.Add(0, ControllerTier.Simple);
            var top = tree.Add(1);
            var middle = tree.Add(2, parent: top);
            var end = tree.Add(3, parent: middle);
            Check((backwards ? tree.Join(end, controller) : tree.Join(controller, end)) == LinkCheck.Ok
                && tree.Parent(controller) == null && tree.Graph().Members(controller).Count == 4,
                "Joining the far end of a loose chain must connect all of it, in either order.");
            Check(tree.Join(end, controller) == LinkCheck.AlreadyLinked, "An existing wire must be reported as such.");

            var loose = tree.Add(4);
            Check((backwards ? tree.Join(loose, middle) : tree.Join(middle, loose)) == LinkCheck.Ok
                && tree.Graph().Members(controller).Count == 5,
                "Adding a block must not take the block it is wired to off the network.");
            Check((backwards ? tree.Join(top, controller) : tree.Join(controller, top)) == LinkCheck.Ok
                && tree.Parent(top) == controller && tree.Graph().Members(controller).Count == 5,
                "A block may be rewired closer to its controller.");

            var other = tree.Add(20, ControllerTier.Advanced);
            var far = tree.Add(21, parent: other);
            Check((backwards ? tree.Join(far, end) : tree.Join(end, far)) == LinkCheck.ControllerConflict
                && tree.Graph().Members(controller).Count == 5 && tree.Graph().Members(other).Count == 2,
                "A wire between two networks must be refused and change neither.");
        }

        var full = new Tree();
        var hub = full.Add(0, ControllerTier.Simple);
        for (int i = 1; i <= WirePlan.MaxChildren; i++)
            full.Join(hub, full.Add(i));
        var extra = full.Add(10);
        Check(full.Join(hub, extra) == LinkCheck.WireLimit && full.Join(extra, hub) == LinkCheck.WireLimit,
            "A block must not get more wires than the game's own tool allows.");

        ReachTests();
    }

    private static void ReachTests()
    {
        NodeId At(int x, int z = 0) => new NodeId(PositionKey.Pack(x, 60, z));
        var start = new Dictionary<NodeId, int> { [At(0)] = 0 };

        var near = Enumerable.Range(1, 24).Select(i => At(i % 6 + 1, i / 6 + 1)).ToList();
        var plan = WirePlan.Reach(start, _ => 0, near, out var missed);
        Check(missed.Count == 0 && plan.Select(m => m.Child).Distinct().Count() == near.Count
            && plan.GroupBy(m => m.Parent).All(g => g.Count() <= WirePlan.MaxChildren),
            "More blocks than one can feed must all be connected within the wire limit.");

        plan = WirePlan.Reach(start, _ => 0, new[] { At(30), At(15), At(46) }, out missed);
        Check(plan.Count == 2 && plan[0].Child == At(15) && plan[1].Parent == At(15) && missed.Single() == At(46),
            "Blocks are chained across the wire length, and one that is too far is reported.");
    }
}
