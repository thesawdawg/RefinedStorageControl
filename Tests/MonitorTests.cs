using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        byte[] bytes = report.Encode();
        Check(MonitorReport.Read(bytes).Encode().SequenceEqual(bytes), "A report survives being sent.");
        Reject<IOException>(() => MonitorReport.Read(bytes.Take(bytes.Length - 1).ToArray()), "A cut report is refused.");

        Check(string.Join(" ", new long[] { 0, 9999, 12345, 999949, 999950, 1300000, -45678 }.Select(MonitorReport.Short))
            == "0 9,999 12.3k 999.9k 1M 1.3M -45.7k", "Large numbers are shortened.");
    }
}
