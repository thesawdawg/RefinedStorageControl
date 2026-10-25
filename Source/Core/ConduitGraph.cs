using System;
using System.Collections.Generic;

namespace RefinedStorageControl.Core
{
    // Faces are world axes, independent of placement rotation. Masks contain
    // capped (disabled) faces; zero is the default fully open conduit.
    public static class ConduitGraph
    {
        public static readonly int[] Dx = { 1, -1, 0, 0, 0, 0 };
        public static readonly int[] Dy = { 0, 0, 1, -1, 0, 0 };
        public static readonly int[] Dz = { 0, 0, 0, 0, 1, -1 };

        public sealed class Part
        {
            public int X, Y, Z;
            public NodeKind Kind;
            public ControllerTier? Tier;
            public byte Caps;
            public int Watts;
            public NodeId Id => new NodeId(PositionKey.Pack(X, Y, Z));
        }

        public static bool Joins(Part a, Part b, int face) =>
            face >= 0 && face < 6 && (a.Kind == NodeKind.Conduit || b.Kind == NodeKind.Conduit)
            && (a.Caps & (1 << face)) == 0 && (b.Caps & (1 << (face ^ 1))) == 0;

        public static NetworkRegistry Build(IEnumerable<Part> parts)
        {
            var indexed = new Dictionary<NodeId, Part>();
            var graph = new NetworkRegistry();
            foreach (var part in parts)
            {
                if (part.Caps > 63 || part.Watts < 0)
                    throw new ArgumentException("Invalid conduit part");
                indexed.Add(part.Id, part);
                graph.AddNode(part.Id, part.Kind, part.Tier);
            }
            foreach (var part in indexed.Values)
                for (int f = 0; f < 6; f += 2)
                {
                    int y = part.Y + Dy[f];
                    if (y < 0 || y > 255) continue;
                    var other = new NodeId(PositionKey.Pack(part.X + Dx[f], y, part.Z + Dz[f]));
                    if (indexed.TryGetValue(other, out var neighbor) && Joins(part, neighbor, f))
                        graph.LoadLink(part.Id, other);
                }
            return graph;
        }

        public static bool HasConflict(NetworkRegistry graph)
        {
            foreach (var id in graph.Nodes)
                if (graph.GetStatus(id).State == NodeState.Conflict) return true;
            return false;
        }

        public static int Demand(NetworkRegistry graph, NodeId controller, IDictionary<NodeId, Part> parts)
        {
            if (graph.GetStatus(controller).State != NodeState.Connected)
                return parts[controller].Watts;
            long sum = 0;
            foreach (var member in graph.Members(controller)) sum += parts[member].Watts;
            // Overflow must deny access, never wrap to a cheaper native load.
            return sum > ushort.MaxValue ? -1 : (int)sum;
        }
    }
}
