using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Logistics;
using RefinedStorageControl.Stock;
using RefinedStorageControl.Storage;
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
        Activity(report);
        report = report.WithSetup(new MonitorSetup(new[] { "iron", "steel", "gold" }, 6, false), new Dictionary<string, long> { ["iron"] = 50, ["steel"] = 20, ["wood"] = 9 });
        Check(string.Join(" ", report.Pinned.Select(l => l.Name + l.Count)) == "iron50 steel20 gold0",
            "Pinned items keep their order and are shown when there are none.");
        Cameras(report);
        Setups();
        Walls();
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

    private static void Activity(MonitorReport report)
    {
        var store = new LogisticsStore(Guid.NewGuid());
        Dock Add(string name, int x, string owner)
        {
            var dock = store.AddDock(Guid.NewGuid(), x, 60, 0, owner);
            store.Rename(dock.Id, owner, name);
            return dock;
        }
        Dock home = Add("Home", 0, "me"), mine = Add("Mine", 100, "me"), other = Add("Hidden", 200, "someone");
        var iron = new CargoStack("iron", new ItemKey(new byte[] { 1 }), 40, 100);
        store.Approve(home.Id, mine.Id, "me");
        store.Stage(home.Id, iron, 10);
        var rules = new FreightRules { CourierSlots = 10, BufferSlots = 10, MaxRange = 1000, BlocksPerSecond = 10, ChargeSecondsPer100 = 5 };
        string Shown(double now, bool power = true) => string.Join(" ", MonitorFlight.For(store, "me", now, d => power)
            .Select(f => f.Dock + ">" + f.Target + ":" + f.State + (f.Ends > 0 ? "@" + f.Ends : "") + ":" + f.Items + f.Item));
        Check(Shown(100) == "Home>:Parked:40iron Mine>:Parked:0", "The drone page lists the docks a player may use, and no others.");
        var flight = store.Launch(home.Id, mine.Id, "me", rules.Plan(home, mine), null);
        Check(Shown(100) == "Home>Mine:Leaving@" + (100 + flight.Remaining) + ":40iron Mine>:Parked:0", "A charging drone leaves at a known time.");
        Check(Shown(100, false).StartsWith("Home>Mine:NoPower:40iron"), "Without power it does not leave.");
        store.Advance(flight.Remaining, id => true, 10);
        Check(Shown(200) == "Home>Mine:Outbound@" + (200 + flight.TravelSeconds) + ":40iron Mine>:Parked:0", "A flying drone lands at a known time.");
        store.Advance(flight.TravelSeconds, id => true, 0);
        Check(Shown(300) == "Home>Mine:Stuck:40iron Mine>:Parked:0", "A drone that cannot unload asks for help.");
        report.SetFlights(MonitorFlight.For(store, "me", 300, d => true));
        report.SetJobs(2, MonitorJob.Sort(new[]
        {
            new MonitorJob("steel", 3, "forge", MonitorJobState.Queued, 90), new MonitorJob("iron", 5, "forge", MonitorJobState.Running, 40),
            new MonitorJob("stew", 1, "campfire", MonitorJobState.NoFuel, 0)
        }));
        Check(string.Join(" ", report.Jobs.Select(j => j.Item)) == "stew iron steel", "A stopped station comes first, then what is done next.");
        Check(string.Join(" ", new[] { -3, 5, 750, 3900 }.Select(MonitorReport.Clock)) == "0:00 0:05 12:30 1h 05m", "Times are short.");
    }

    private static void Cameras(MonitorReport report)
    {
        Check(report.CameraAt(0) == -1, "A network can have no camera.");
        report.Cameras = new[] { new MonitorCamera(5, "Gate"), new MonitorCamera(6, ""), new MonitorCamera(9, "") };
        Check(report.CameraAt(25) == 1, "A monitor shows the camera chosen for it.");
        report.Camera = 7;
        Check(report.CameraAt(25) == 0, "If that camera is gone, it shows the first one.");
        report.CameraCycles = true;
        Check(string.Join(" ", new[] { 0, 9, 10, 25, 30 }.Select(report.CameraAt)) == "0 0 1 2 0", "Cameras take turns.");
    }

    private static void Setups()
    {
        var store = new MonitorSetups();
        store.Set(7, store.Get(7).WithPin("ammo", true).WithPin("food", true).WithCamera(12, true));
        store.Set(8, store.Get(8).WithPin("ammo", true));
        store.Set(8, store.Get(8).WithPin("ammo", false));
        var bytes = new MemoryStream();
        store.Write(new BinaryWriter(bytes));
        var copy = MonitorSetups.Read(new BinaryReader(new MemoryStream(bytes.ToArray())));
        Check(copy.Get(7).Pins.SequenceEqual(new[] { "ammo", "food" }) && copy.Get(7).Camera == 12 && copy.Get(7).Cycles
            && copy.Get(8).Equals(MonitorSetup.Default) && !copy.Dirty, "What players chose for a monitor survives a restart.");
        Reject<InvalidDataException>(() => MonitorSetups.Read(new BinaryReader(new MemoryStream(bytes.ToArray(), 0, (int)bytes.Length - 1))),
            "A cut monitor file is refused.");
        var full = new MonitorSetup(Enumerable.Range(0, MonitorSetup.MaxPins).Select(i => "item" + i).ToArray(), 0, false);
        Check(full.WithPin("more", true).Pins.Count == MonitorSetup.MaxPins, "A monitor holds a limited number of pinned items.");
    }

    private static void Walls()
    {
        // Seen from the front; the screen in question is the capital letter.
        string Area(Func<Func<int, int, bool>, WallArea> find, params string[] wall)
        {
            int row = Array.FindIndex(wall, r => r.Any(char.IsUpper)), column = wall[row].ToList().FindIndex(char.IsUpper);
            char own = char.ToLower(wall[row][column]);
            var a = find((x, y) => row + y >= 0 && row + y < wall.Length && column + x >= 0 && column + x < wall[row + y].Length
                && char.ToLower(wall[row + y][column + x]) == own);
            return a.Left + "," + a.Top + " " + a.Width + "x" + a.Height;
        }
        Check(Area(ScreenWall.Linked, "aabb", "aAbb") == "-1,-1 2x2", "Two pictures side by side stay apart.");
        Check(Area(ScreenWall.Linked, "aa.", "aAa") == "0,0 1x1", "A picture with a missing screen falls back to single screens.");
        Check(Area(ScreenWall.Linked, "A.a") == "0,0 1x1" && Area(ScreenWall.Linked, "Aaaaaaaaa") == "0,0 1x1", "A gap or too many screens do not join.");
        Check(Area(ScreenWall.Largest, "a...", "aaAa", "aaa.") == "-2,0 3x2", "The largest full rectangle is joined.");
        Check(Area(ScreenWall.Largest, "aaaaaAaaaa") == "-5,0 8x1", "A picture has a largest size.");
    }
}
