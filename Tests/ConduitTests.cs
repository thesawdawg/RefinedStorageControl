using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using static Harness;

internal static class ConduitTests
{
    private static ConduitGraph.Part Part(int x, int y, int z, NodeKind kind = NodeKind.Conduit,
        ControllerTier? tier = null, byte caps = 0, int watts = 0) =>
        new ConduitGraph.Part { X = x, Y = y, Z = z, Kind = kind, Tier = tier, Caps = caps, Watts = watts };

    public static void Run()
    {
        // Every axis and reciprocal cap, including negative world coordinates.
        for (int f = 0; f < 6; f++)
        {
            var c = Part(-3, 30, -5, NodeKind.Controller, ControllerTier.Simple);
            var p = Part(c.X + ConduitGraph.Dx[f], c.Y + ConduitGraph.Dy[f], c.Z + ConduitGraph.Dz[f]);
            var g = ConduitGraph.Build(new[] { c, p });
            Check(g.IsConnected(p.Id, c.Id), "Conduit joins face " + f);
            p.Caps = (byte)(1 << (f ^ 1));
            Check(!ConduitGraph.Build(new[] { c, p }).IsConnected(p.Id, c.Id), "Reciprocal cap isolates face " + f);
            p.Caps = 0; c.Caps = (byte)(1 << f);
            Check(!ConduitGraph.Build(new[] { c, p }).IsConnected(p.Id, c.Id), "Local cap isolates face " + f);
        }
        foreach (NodeKind kind in new[] { NodeKind.Interface, NodeKind.Terminal, NodeKind.Hub, NodeKind.DriveCabinet, NodeKind.Conduit })
            for (int f = 0; f < 6; f++)
            {
                var first = Part(0, 60, 0, kind);
                var neighborForFace = Part(ConduitGraph.Dx[f], 60 + ConduitGraph.Dy[f], ConduitGraph.Dz[f]);
                var c = Part(0, 60, 3, NodeKind.Controller, ControllerTier.Simple);
                var partsForFace = new[] { first, neighborForFace, c };
                var graphForFace = ConduitGraph.Build(partsForFace);
                // LoadLink from a separate controller tests actual component reach
                // across this face, not only the Joins predicate.
                graphForFace.LoadLink(c.Id, first.Id);
                Check(graphForFace.IsConnected(neighborForFace.Id, c.Id), kind + " accepts conduit on face " + f);
            }
        var vertical = new List<ConduitGraph.Part> { Part(0, 40, 0, NodeKind.Controller, ControllerTier.Simple) };
        for (int y = 41; y <= 50; y++) vertical.Add(Part(0, y, 0));
        var top = Part(1, 50, 0, NodeKind.Terminal);
        vertical.Add(top);
        Check(ConduitGraph.Build(vertical).IsConnected(top.Id, vertical[0].Id), "Ten-block vertical riser connects to horizontal terminal branch");
        vertical.Find(p => p.Y == 45).Caps = 1 << 2;
        Check(!ConduitGraph.Build(vertical).IsConnected(top.Id, vertical[0].Id), "Upper cap interrupts vertical riser");
        var controller = Part(0, 30, 0, NodeKind.Controller, ControllerTier.Advanced, watts: 10);
        var adjacent = Part(1, 30, 0, NodeKind.Terminal, watts: 3);
        Check(ConduitGraph.Build(new[] { controller, adjacent }).IsConnected(adjacent.Id, controller.Id),
            "Face-adjacent devices join directly");
        var downstream = Part(2, 30, 0, NodeKind.Interface);
        Check(ConduitGraph.Build(new[] { controller, adjacent, downstream }).IsConnected(downstream.Id, controller.Id),
            "A device passes the connection through to its neighbor");
        var touchingController = Part(-1, 30, 0, NodeKind.Controller, ControllerTier.Simple);
        Check(ConduitGraph.HasConflict(ConduitGraph.Build(new[] { controller, touchingController })),
            "Touching controllers produce a conflict");
        var diagonal = Part(1, 30, 1);
        Check(ConduitGraph.Build(new[] { controller, diagonal }).GetStatus(diagonal.Id).State == NodeState.Disconnected,
            "Diagonals never join");

        // Square loop with two separate routes from controller to terminal.
        var pathA = Part(1, 30, 0);
        var pathB = Part(0, 30, 1);
        var corner = Part(1, 30, 1);
        var terminal = Part(2, 30, 1, NodeKind.Terminal, watts: 3);
        var parts = new[] { controller, pathA, pathB, corner, terminal };
        var graph = ConduitGraph.Build(parts);
        Check(graph.IsConnected(terminal.Id, controller.Id), "Loop serves terminal");
        Check(graph.Members(controller.Id).Count == 5, "Loop members deduplicate");
        Check(ConduitGraph.Demand(graph, controller.Id, parts.ToDictionary(p => p.Id)) == 13,
            "Loop consumes each device once");
        Check(ConduitGraph.Build(parts.Where(p => p != pathA)).IsConnected(terminal.Id, controller.Id),
            "Removing one side preserves redundant path");
        Check(!ConduitGraph.Build(parts.Where(p => p != pathA && p != pathB)).IsConnected(terminal.Id, controller.Id),
            "Removing both paths isolates terminal");

        var second = Part(2, 30, 0, NodeKind.Controller, ControllerTier.Simple);
        var merged = ConduitGraph.Build(parts.Concat(new[] { second }));
        Check(ConduitGraph.HasConflict(merged), "Multi-neighbor bridge detects conflict");
        Check(merged.GetStatus(controller.Id).State == NodeState.Conflict
            && merged.GetStatus(terminal.Id).State == NodeState.Conflict,
            "Forced merge denies all component members");
        Check(merged.Members(controller.Id).Count == 0, "Conflict exposes no provider membership");
        pathA.Caps = 1; // cap toward second controller
        Check(!ConduitGraph.HasConflict(ConduitGraph.Build(new[] { controller, pathA, second })),
            "Capping a bridge separates controllers");
        pathA.Caps = 0;
        Check(ConduitGraph.HasConflict(ConduitGraph.Build(new[] { controller, pathA, second })),
            "Opening a bridge must be preflighted for conflict");

        var iface = Part(-1, 30, 1, NodeKind.Interface, watts: 2);
        var disk = Part(0, 30, 2, NodeKind.DriveCabinet, watts: 5);
        var mixed = parts.Concat(new[] { iface, disk }).ToArray();
        var mixedGraph = ConduitGraph.Build(mixed);
        Check(ConduitGraph.Demand(mixedGraph, controller.Id, mixed.ToDictionary(p => p.Id)) == 20,
            "Advanced component charges 10+3+2+5 W with zero-watt conduit");
        terminal.Watts = 65530;
        Check(ConduitGraph.Demand(ConduitGraph.Build(parts), controller.Id, parts.ToDictionary(p => p.Id)) == -1,
            "Overflow rejects native ushort wraparound");
        Reject<ArgumentException>(() => ConduitGraph.Build(new[] { Part(0, 1, 0, caps: 64) }), "Reject invalid cap bits");
        Reject<ArgumentException>(() => ConduitGraph.Build(new[] { Part(0, 1, 0, watts: -1) }), "Reject negative demand");
        var floor = Part(0, 0, 0);
        var ceiling = Part(0, 255, 0);
        Check(ConduitGraph.Build(new[] { floor, ceiling }).NodeCount == 2, "Vertical bounds do not wrap");

        // Large connected run exercises the intended index without a hard cap.
        var longRun = new List<ConduitGraph.Part> { controller };
        for (int x = 1; x <= 1000; x++) longRun.Add(Part(x, 30, 0));
        var large = ConduitGraph.Build(longRun);
        Check(large.Members(controller.Id).Count == 1001, "Thousand-segment run rebuilds once with unique membership");
    }
}
