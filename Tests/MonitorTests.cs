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
        Power(report);
        Traps(report);
        Machines(report);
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

    private static void Power(MonitorReport report)
    {
        // A full generator: 1000 fuel of 11,250 units each at 300 W, a draw every 0.16 s.
        var meter = new PowerMeter();
        Check(meter.Sample(0, true, 1000 * 11250, 0) == -1 && meter.Sample(1, true, 1000 * 11250, 300) == 100, "Time left follows from what is stored and the use.");
        Check(meter.Sample(2, true, 1000 * 11250, 600) > 90, "A device that switches on for a moment hardly changes the time left.");
        for (int i = 3; i < 200; i++)
            meter.Sample(i, true, 1000 * 11250, 600);
        Check(meter.Sample(200, true, 1000 * 11250, 600) == 50 && meter.Sample(201, false, 1000 * 11250, 0) == -1, "A lasting change counts in full.");

        var limits = new PowerLimits(0, 0);
        Check(limits.Percent == 25 && limits.Minutes == 30, "An alerter that nobody set up warns at 25% or 30 minutes.");
        var never = limits;
        for (int i = 0; i < 20; i++)
            never = never.WithPercentStep(-1).WithTimeStep(-1);
        var most = limits;
        for (int i = 0; i < 20; i++)
            most = most.WithPercentStep(1).WithTimeStep(1);
        Check(never.Percent == 0 && never.Minutes == 0 && most.Percent == 75 && most.Minutes == 360 && most.PercentBits < 16 && most.TimeBits < 16
            && new PowerLimits(most.PercentBits, most.TimeBits).Equals(most), "Limits stop at both ends and fit into the block.");

        PowerReading Of(int percent, int minutes, PowerState state = PowerState.Running) => new PowerReading("generatorbank", state, percent, 200, 300, minutes);
        Check(limits.Judge(Of(80, 200), PowerLevel.Good) == PowerLevel.Good && limits.Judge(Of(24, 200), PowerLevel.Good) == PowerLevel.Low
            && limits.Judge(Of(80, 29), PowerLevel.Good) == PowerLevel.Low && limits.Judge(Of(80, 4), PowerLevel.Good) == PowerLevel.Critical
            && limits.Judge(Of(0, -1, PowerState.Off), PowerLevel.Good) == PowerLevel.Critical, "Either limit raises an alert, and an empty source is urgent.");
        Check(limits.Judge(Of(26, 200), PowerLevel.Low) == PowerLevel.Low && limits.Judge(Of(28, 200), PowerLevel.Low) == PowerLevel.Good,
            "An alert does not come and go at its limit.");
        Check(never.Judge(Of(1, 1), PowerLevel.Good) == PowerLevel.Good && never.Judge(Of(0, -1), PowerLevel.Good) == PowerLevel.Critical
            && limits.Judge(Of(-1, -1, PowerState.NoSun), PowerLevel.Good) == PowerLevel.Good && limits.Judge(Of(0, -1, PowerState.NoParts), PowerLevel.Good) == PowerLevel.Good,
            "Limits can be switched off, and a source without storage or parts raises no alert.");

        report.SetPower(new[]
        {
            Of(90, 100), Of(12, 40).SeenBy("", false, PowerLevel.Low), Of(-1, -1).SeenBy("Roof", false, PowerLevel.Good), Of(0, -1).SeenBy("Main", true, PowerLevel.Critical),
        });
        Check(string.Join(" ", report.Power.Select(p => p.Label + p.Number + "/" + p.Percent)) == "Main0/0 2/12 1/90 Roof0/-1",
            "The most urgent source comes first, and equal ones are numbered.");
        Check(string.Join(" ", report.Alerts.Take(3).Select(a => a.Kind)) == "PowerOut DroneHeld PowerLow" && report.Alerts[0].Urgent && !report.Alerts[2].Urgent,
            "Low power is an alert.");
    }

    private static void Machines(MonitorReport report)
    {
        Check(MachineReading.OfStation(false, true, false, true, false) == MachineState.NotLit && MachineReading.OfStation(false, true, false, false, false) == MachineState.NoFuel
            && MachineReading.OfStation(false, true, true, true, true) == MachineState.OutputFull && MachineReading.OfStation(false, false, false, false, false) == MachineState.Off
            && MachineReading.OfStation(true, true, false, false, false) == MachineState.InUse, "A station tells why it stands still.");
        Check(MachineReading.OfStation(false, true, false, true, false, putOut: true) == MachineState.Off, "A fire that was put out on purpose is no alarm.");
        Check(MachineReading.OfCollector(false, 3, 2, 0, true) == MachineState.Filling && MachineReading.OfCollector(false, 3, 3, 0, true) == MachineState.Full
            && MachineReading.OfCollector(false, 3, 1, 2, true) == MachineState.NoSupply && MachineReading.OfCollector(true, 1, 1, 0, true) == MachineState.Blocked,
            "A collector is only full when nothing can go on.");

        MachineReading Of(MachineState state, double fuel) => new MachineReading { Block = "forge", Station = true, State = state,
            Metals = new[] { new MonitorLine("unit_iron", 1200) } }.Judge(fuel);
        Check(Of(MachineState.Off, 0).Level == PowerLevel.Good && Of(MachineState.InUse, 5).Level == PowerLevel.Good
            && Of(MachineState.Burning, 599).Level == PowerLevel.Low && Of(MachineState.Working, 600).Level == PowerLevel.Good
            && Of(MachineState.NotLit, 900).Level == PowerLevel.Critical, "A machine with nothing to do needs no fuel.");
        int before = report.AlertCount;
        report.SetMachines(new[] { Of(MachineState.Off, 0), Of(MachineState.Working, 60), Of(MachineState.NoFuel, 0),
            new MachineReading { Block = "cntDewCollector", State = MachineState.Full, Ready = 9, Places = 9 }.Judge() });
        Check(report.Machines[0].State == MachineState.NoFuel && report.Machines[0].Number == 3 && report.Machines[1].Number == 2 && report.AlertCount == before + 3
            && report.Alerts.Count(a => a.Machine != null) == 3 && report.Alerts.Single(a => a.Kind == MonitorAlertKind.MachineStopped).Urgent, "Machines raise alerts.");
    }

    private static void Traps(MonitorReport report)
    {
        TrapReading Of(TrapState supply, int health, int ammo = -1, bool locked = true, int stopsAt = 0) =>
            TrapReading.Of(ammo < 0 ? "bladeTrap" : "autoTurret", supply, health, stopsAt, ammo, locked, 0, 0, 0);
        Check(Of(TrapState.Working, 26, stopsAt: 25).State == TrapState.Working && Of(TrapState.NoPower, 25, stopsAt: 25).State == TrapState.Broken
            && Of(TrapState.Off, 100, 0).State == TrapState.Empty && Of(TrapState.Working, 100, 80, false).State == TrapState.Unlocked
            && Of(TrapState.NoPower, 100, 80, false).State == TrapState.NoPower, "A trap tells the reason that has to be seen to first.");
        Check(Of(TrapState.Off, 100, 500).Level == PowerLevel.Good && Of(TrapState.Armed, 100).Level == PowerLevel.Good
            && Of(TrapState.Working, -1).Level == PowerLevel.Good && Of(TrapState.Working, 49).Level == PowerLevel.Low
            && Of(TrapState.Working, 100, 49).Level == PowerLevel.Low && Of(TrapState.NoPower, 100).Level == PowerLevel.Critical
            && Of(TrapState.CutOff, 100).Level == PowerLevel.Critical, "A trap that was switched off is no alarm, a lost wire is.");
        Check(TrapReading.WayTo(0, 5) == 0 && TrapReading.WayTo(5, 0) == 2 && TrapReading.WayTo(-1, -9) == 4 && TrapReading.WayTo(-5, 5) == 7
            && TrapReading.WayTo(0, 0) == -1, "The way to a trap is right.");

        int before = report.AlertCount;
        report.SetTraps(Enumerable.Range(0, 30).Select(i => Of(TrapState.NoPower, 100)).Concat(Enumerable.Range(0, 3).Select(i => Of(TrapState.Working, 100, 0)))
            .Concat(new[] { Of(TrapState.Working, 90) }).ToArray());
        Check(report.TrapCount == 34 && report.Traps.Length == MonitorReport.MaxLines && report.Traps[0].State == TrapState.Empty && report.AlertCount == before + 4
            && report.Alerts.Count(a => a.Kind == MonitorAlertKind.TrapsDark && a.Count == 30 && a.Urgent) == 1, "Many traps without power are one alert.");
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
        int before = report.AlertCount;
        report.SetFlights(MonitorFlight.For(store, "me", 300, d => true));
        Check(report.AlertCount == before + 1 && report.Alerts.Single(a => a.Kind == MonitorAlertKind.DroneHeld && a.Urgent).Flight?.Dock == "Home",
            "A drone that needs help is an alert, and a parked one is not.");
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
        Check(Area(ScreenWall.Linked, "A.a") == "0,0 1x1" && Area(ScreenWall.Linked, "Aaaa") == "0,0 1x1", "A gap or too many screens do not join.");
        Check(Area(ScreenWall.Largest, "a...", "aaAa", "aaa.") == "-2,0 3x2", "The largest full rectangle is joined.");
        Check(Area(ScreenWall.Largest, "aaaaaAaaaa") == "-2,0 3x1", "A picture has a largest size.");
    }
}
