using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.View;
using static Harness;

internal static class NetworkHistoryTests
{
    private static KeyValuePair<NodeId, NodeKind> Device(int id, NodeKind kind = NodeKind.Interface) =>
        new KeyValuePair<NodeId, NodeKind>(new NodeId(id), kind);
    public static void Run()
    {
        var history = new NetworkHistory();
        history.Observe(new[] { Device(1), Device(2), Device(3) }, true);
        Check(history.Count == 3 && !history.Missing.Any(), "Initial connected devices are remembered.");
        history.Observe(new[] { Device(1), Device(3) }, true);
        Check(history.Missing.Single().Key == new NodeId(2), "A removed branch remains identifiable.");
        history.Observe(new[] { Device(3) }, false);
        Check(history.Missing.Count() == 1, "Incomplete observations cannot invent disconnected devices.");
        history.Observe(new[] { Device(1), Device(2, NodeKind.Terminal), Device(3) }, true);
        Check(!history.Missing.Any() && history.Count == 3, "Reconnection removes old missing status without duplicate identities.");
        history.Observe(new KeyValuePair<NodeId, NodeKind>[0], true);
        Check(history.Missing.Single(d => d.Key == new NodeId(2)).Value == NodeKind.Terminal,
            "Replacement updates public role metadata, never private labels or stock.");
        Check(!new NetworkHistory().Missing.Any(), "A new terminal session starts without prior history.");
        var bounded = new NetworkHistory();
        bounded.Observe(Enumerable.Range(0, NetworkHistory.Limit + 20).Select(n => Device(n)), true);
        Check(bounded.Count == NetworkHistory.Limit && bounded.Truncated, "History retains a bounded set and reports truncation.");
        bounded.Observe(new[] { Device(0) }, true);
        Check(bounded.Missing.Count() == NetworkHistory.Limit - 1, "Bounded history still recognizes its observed missing devices.");

        var graph = new NetworkRegistry();
        graph.AddNode(new NodeId(1), NodeKind.Terminal);
        graph.AddNode(new NodeId(2), NodeKind.Interface);
        graph.Link(new NodeId(1), new NodeId(2));
        Check(graph.ComponentMembers(new NodeId(1)).Count == 2 && graph.GetStatus(new NodeId(1)).State == NodeState.Disconnected,
            "Diagnostics enumerate a disconnected component without granting a controller.");
        Check(graph.ComponentMembers(new NodeId(99)).Count == 0, "Unknown components produce an empty diagnostic list.");
    }
}
