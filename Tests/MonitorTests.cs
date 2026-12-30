using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using RefinedStorageControl.View;
using static Harness;

internal static class MonitorTests
{
    public static void Run()
    {
        var before = new Dictionary<string, long> { ["wood"] = 100, ["iron"] = 50, ["stone"] = 7 };
        var now = new Dictionary<string, long> { ["wood"] = 40, ["iron"] = 50, ["steel"] = 20 };
        var history = new MonitorHistory();
        history.Add(1000, before);
        history.Add(1060, now); // too soon to be a sample of its own
        var report = new MonitorReport { State = MonitorState.Ready, Disks = 2, DiskCapacity = 11000, Locked = 1 };
        report.SetItems(now, history, 1180);
        Check(report.Items == 110 && report.Types == 3, "A monitor adds up what is stored.");
        Check(string.Join(" ", report.Top.Select(l => l.Name + l.Count)) == "iron50 wood40 steel20", "The most common items come first.");
        Check(string.Join(" ", report.Changes.Select(l => l.Name + l.Count)) == "wood-60 steel20 stone-7",
            "Changes show what came and what went, the largest first, and leave out what stayed the same.");
        Check(report.Graph.SequenceEqual(new long[] { 157, 110 }) && report.GraphMinutes == 3, "The graph ends with now.");

        for (int i = 1; i <= 200; i++)
            history.Add(1000 + i * 120, now);
        report.SetItems(now, history, 1000 + 200 * 120);
        Check(report.Graph.Length == MonitorReport.MaxPoints && report.Changes.Length == 0, "The history is limited.");

        Alerts(report);
        byte[] bytes = report.Encode();
        Check(MonitorReport.Read(bytes).Encode().SequenceEqual(bytes), "A report survives being sent.");
        Reject<IOException>(() => MonitorReport.Read(bytes.Take(bytes.Length - 1).ToArray()), "A cut report is refused.");

        Check(string.Join(" ", new long[] { 0, 9999, 12345, 999949, 999950, 1300000, -45678 }.Select(n => MonitorReport.Short(n)))
            == "0 9,999 12.3k 999.9k 1M 1.3M -45.7k", "Large numbers are shortened.");
    }

    private static void Alerts(MonitorReport report)
    {
        Guid world = Guid.NewGuid(), controller = Guid.NewGuid();
        var store = new StockTargetStore(world);
        var scope = store.Get("me", controller);
        foreach (var target in new[] { ("bandage", 10), ("wood", 100), ("iron", 50), ("gone", 5) })
            scope = store.Set("me", controller, scope.Revision, LoadoutTests.Item(target.Item1, 1), target.Item2);
        var stored = new[] { new LoadoutCount(LoadoutTests.Item("wood", 1), 40), new LoadoutCount(LoadoutTests.Item("iron", 1), 50) };
        report.SetTargets(StockPreview.Build(scope, stored, null, item => item.ItemName != "gone"));
        Check(report.Targets == 3 && report.Unmet == 2 && string.Join(" ", report.Low.Select(l => l.Name + l.Stored + "/" + l.Target))
            == "bandage0/10 wood40/100", "Low stock lists what is below its target, the emptiest first.");

        report.DiskUsed = report.DiskCapacity * 89 / 100;
        report.SlotsUsed = 9; report.Slots = 10;
        Check(string.Join(" ", report.Alerts.Select(a => a.Kind)) == "BoxesFull OutOfStock LowStock" && report.AlertCount == 3,
            "Alerts tell of storage that is nearly full and of stock that is low.");
        report.State = MonitorState.Partial;
        Check(report.AlertCount == 1, "Items in storage that is not loaded raise no alarm.");
        report.State = MonitorState.Ready;
    }
}
