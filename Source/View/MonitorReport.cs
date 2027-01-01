using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RefinedStorageControl.Stock;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>Whether a monitor has anything to show.</summary>
    public enum MonitorState { Ready, Partial, Disconnected, Conflict, NoPower }

    /// <summary>What a monitor shows. The number is kept in the block, so only add at the end.</summary>
    public enum MonitorPage { Overview, Items, Changes, LowStock, Alerts, Pinned, Drones, Crafting, Camera, Power, Traps, Machines }

    /// <summary>One kind of item on a monitor.</summary>
    public readonly struct MonitorLine
    {
        /// <summary>The game's internal name; each player's game translates it.</summary>
        public string Name { get; }
        public long Count { get; }

        /// <summary>Creates a line.</summary>
        public MonitorLine(string name, long count)
        {
            Name = name;
            Count = count;
        }
    }

    /// <summary>An item of which there is less than the player's Keep stock target.</summary>
    public readonly struct MonitorShortage
    {
        /// <summary>The game's internal name.</summary>
        public string Name { get; }
        public long Stored { get; }
        public int Target { get; }

        /// <summary>Creates a line.</summary>
        public MonitorShortage(string name, long stored, int target)
        {
            Name = name;
            Stored = stored;
            Target = target;
        }
    }

    /// <summary>A camera that a monitor can show.</summary>
    public readonly struct MonitorCamera
    {
        /// <summary>Where it is, packed into a number.</summary>
        public long Position { get; }

        /// <summary>The name that a player gave it, or nothing.</summary>
        public string Name { get; }

        /// <summary>Creates an entry.</summary>
        public MonitorCamera(long position, string name)
        {
            Position = position;
            Name = name;
        }
    }

    /// <summary>What a monitor warns of. The order is the order on the screen.</summary>
    public enum MonitorAlertKind { PowerOut, TrapsDark, TrapDown, MachineStopped, DroneHeld, PowerLow, TrapWorn, FuelLow, CollectorFull, DisksFull, BoxesFull, OutOfStock, LowStock }

    /// <summary>One warning.</summary>
    public readonly struct MonitorAlert
    {
        public MonitorAlertKind Kind { get; }

        /// <summary>The item that is short. Only set for the two kinds about stock.</summary>
        public MonitorShortage Item { get; }

        /// <summary>How full the storage is. Only set for the two kinds about room.</summary>
        public int Percent { get; }

        /// <summary>The source that runs out. Only set for the two kinds about power.</summary>
        public PowerReading Power { get; }

        /// <summary>The trap that needs attention. Only set for TrapDown and TrapWorn.</summary>
        public TrapReading Trap { get; }

        /// <summary>The machine that needs attention. Only set for MachineStopped, FuelLow and CollectorFull.</summary>
        public MachineReading Machine { get; }

        /// <summary>The drone that waits for help. Only set for DroneHeld.</summary>
        public MonitorFlight? Flight { get; }

        /// <summary>How many traps have no power. Only set for TrapsDark: one dead wire would otherwise fill the page.</summary>
        public int Count { get; }

        /// <summary>Whether it is more than an early warning.</summary>
        public bool Urgent => Kind == MonitorAlertKind.PowerOut || Kind == MonitorAlertKind.TrapsDark
            || Kind == MonitorAlertKind.TrapDown || Kind == MonitorAlertKind.MachineStopped || Kind == MonitorAlertKind.DroneHeld
            || Kind == MonitorAlertKind.OutOfStock || Percent >= 98;

        /// <summary>Creates a warning about room.</summary>
        public MonitorAlert(MonitorAlertKind kind, int percent)
        {
            Kind = kind;
            Percent = percent;
            Item = default;
            Power = default;
            Trap = default;
            Machine = null;
            Flight = null;
            Count = 0;
        }

        /// <summary>Creates a warning about a power source.</summary>
        public MonitorAlert(PowerReading power)
        {
            Kind = power.Level == PowerLevel.Critical ? MonitorAlertKind.PowerOut : MonitorAlertKind.PowerLow;
            Percent = 0;
            Item = default;
            Power = power;
            Trap = default;
            Machine = null;
            Flight = null;
            Count = 0;
        }

        /// <summary>Creates a warning about one trap.</summary>
        public MonitorAlert(TrapReading trap) : this(trap.Level == PowerLevel.Critical ? MonitorAlertKind.TrapDown : MonitorAlertKind.TrapWorn, 0) =>
            Trap = trap;

        /// <summary>Creates the warning about all traps without power.</summary>
        /// <param name="traps">How many there are.</param>
        public static MonitorAlert Dark(int traps) => new MonitorAlert(MonitorAlertKind.TrapsDark, 0, traps);

        /// <summary>Creates a warning about a machine.</summary>
        public MonitorAlert(MachineReading machine) : this(machine.Level == PowerLevel.Critical ? MonitorAlertKind.MachineStopped
            : machine.Station ? MonitorAlertKind.FuelLow : MonitorAlertKind.CollectorFull, 0) => Machine = machine;

        /// <summary>Creates a warning about a drone.</summary>
        public MonitorAlert(MonitorFlight flight) : this(MonitorAlertKind.DroneHeld, 0) => Flight = flight;

        private MonitorAlert(MonitorAlertKind kind, int percent, int count) : this(kind, percent) => Count = count;

        /// <summary>Creates a warning about an item.</summary>
        public MonitorAlert(MonitorShortage item)
        {
            Kind = item.Stored == 0 ? MonitorAlertKind.OutOfStock : MonitorAlertKind.LowStock;
            Percent = 0;
            Item = item;
            Power = default;
            Trap = default;
            Machine = null;
            Flight = null;
            Count = 0;
        }
    }

    /// <summary>What one player sees on the monitors of one network. It only counts storage that this player may open.</summary>
    public sealed class MonitorReport
    {
        public const int MaxCameras = 64;
        /// <summary>How long each camera is shown when they take turns.</summary>
        public const int SecondsPerCamera = 10;
        public const int MaxLines = 16, MaxPoints = MonitorHistory.MaxSamples + 1;
        /// <summary>From this percentage on, storage counts as nearly full.</summary>
        public const int NearlyFull = 90;
        private const int MaxNameBytes = 512;

        public MonitorState State;
        public long Items;
        public int Types;
        public int Disks;
        public long DiskUsed, DiskCapacity;
        public int Boxes, SlotsUsed, Slots;
        public int Devices, Watts;

        /// <summary>Boxes and disks that this player may not open and that are therefore not counted.</summary>
        public int Locked;

        /// <summary>The items there are most of.</summary>
        public MonitorLine[] Top = new MonitorLine[0];

        /// <summary>The largest changes since the first point of the graph.</summary>
        public MonitorLine[] Changes = new MonitorLine[0];

        /// <summary>Total items over time, oldest first, ending with now.</summary>
        public long[] Graph = new long[0];

        /// <summary>Minutes since the first point of the graph.</summary>
        public int GraphMinutes;

        /// <summary>The player's Keep stock targets for this network, and how many of them are not met.</summary>
        public int Targets, Unmet;

        /// <summary>The items that are shortest of their target, the emptiest first.</summary>
        public MonitorShortage[] Low = new MonitorShortage[0];

        /// <summary>What players pinned to this monitor, in their order, with what is stored.</summary>
        public MonitorLine[] Pinned = new MonitorLine[0];

        /// <summary>The docks this player may use, and how many there are in all.</summary>
        public MonitorFlight[] Flights = new MonitorFlight[0];
        public int Docks;

        /// <summary>What the stations beside interfaces make, how many entries there are in all, and how many stations.</summary>
        public MonitorJob[] Jobs = new MonitorJob[0];
        public int JobCount, Stations;

        /// <summary>The cameras of the network, always in the same order.</summary>
        public MonitorCamera[] Cameras = new MonitorCamera[0];

        /// <summary>The camera chosen for this monitor (0 for the first one), and whether it shows all in turn.</summary>
        public long Camera;
        public bool CameraCycles;

        /// <summary>What the network's Power Alerters watch, the most urgent first, and how many sources there are in all.</summary>
        public PowerReading[] Power = new PowerReading[0];
        public int Sources;

        /// <summary>The powered traps on the wires of those sources, the most urgent first, and how many there are in all.</summary>
        public TrapReading[] Traps = new TrapReading[0];
        public int TrapCount;
        /// <summary>The machines beside interfaces, the most urgent first, how many there are in all and how many need attention.</summary>
        public MachineReading[] Machines = new MachineReading[0];
        public int MachineCount, MachinesBad;

        /// <summary>How many of all traps are without power, and how many others need attention.</summary>
        public int TrapsDark, TrapsBad;

        /// <summary>Returns which of <see cref="Cameras"/> to show, or -1 if there is none. All players see the same one.</summary>
        /// <param name="clock">Seconds on the host's clock.</param>
        public int CameraAt(int clock) => Cameras.Length == 0 ? -1
            : CameraCycles ? clock / SecondsPerCamera % Cameras.Length
            : Math.Max(0, Array.FindIndex(Cameras, c => c.Position == Camera)); // the first one, if the chosen one is gone

        /// <summary>Number of warnings, including those that <see cref="Alerts"/> has no room for.</summary>
        public int AlertCount => Alerts.Length + TrapsBad - Traps.Count(Bad) + MachinesBad - Machines.Count(Bad)
            + (State == MonitorState.Ready ? Unmet - Low.Length : 0);

        /// <summary>What needs attention, the most important first.</summary>
        public MonitorAlert[] Alerts
        {
            get
            {
                var alerts = Power.Where(p => p.Level != PowerLevel.Good).Select(p => new MonitorAlert(p)).ToList();
                if (TrapsDark > 0)
                    alerts.Add(MonitorAlert.Dark(TrapsDark));
                alerts.AddRange(Traps.Where(Bad).Select(t => new MonitorAlert(t)));
                alerts.AddRange(Machines.Where(Bad).Select(m => new MonitorAlert(m)));
                alerts.AddRange(Flights.Where(f => f.NeedsHelp).Select(f => new MonitorAlert(f)));
                if (Percent(DiskUsed, DiskCapacity) >= NearlyFull)
                    alerts.Add(new MonitorAlert(MonitorAlertKind.DisksFull, Percent(DiskUsed, DiskCapacity)));
                if (Percent(SlotsUsed, Slots) >= NearlyFull)
                    alerts.Add(new MonitorAlert(MonitorAlertKind.BoxesFull, Percent(SlotsUsed, Slots)));
                // What is in an unloaded box would seem to have run out.
                if (State == MonitorState.Ready)
                    alerts.AddRange(Low.Select(item => new MonitorAlert(item)));
                return alerts.OrderBy(a => a.Kind).ToArray();
            }
        }

        /// <summary>Returns how full something is, rounded down, and 0 if there is no room at all.</summary>
        public static int Percent(long used, long room) => room > 0 ? (int)(100.0 * used / room) : 0;

        /// <summary>Fills the parts about Keep stock.</summary>
        /// <param name="targets">All targets of the player with what is stored. Items the game no longer knows are left out.</param>
        public void SetTargets(IEnumerable<StockShortage> targets)
        {
            var known = targets.Where(t => t.Resolved).ToArray();
            var low = known.Where(t => t.Missing > 0).ToArray();
            Targets = known.Length;
            Unmet = low.Length;
            Low = low.OrderBy(t => (double)t.Stored / t.Line.Target).ThenByDescending(t => t.Missing)
                .ThenBy(t => t.Line.Item.ItemName, StringComparer.Ordinal).Take(MaxLines)
                .Select(t => new MonitorShortage(t.Line.Item.ItemName, t.Stored, t.Line.Target)).ToArray();
        }

        /// <summary>Returns the same report for a monitor with its own setup.</summary>
        /// <param name="setup">What players chose for it.</param>
        /// <param name="counts">Items by internal name.</param>
        public MonitorReport WithSetup(MonitorSetup setup, IReadOnlyDictionary<string, long> counts)
        {
            if (setup.Equals(MonitorSetup.Default))
                return this;
            var copy = (MonitorReport)MemberwiseClone();
            copy.Pinned = setup.Pins.Select(n => new MonitorLine(n, counts.TryGetValue(n, out long count) ? count : 0)).ToArray();
            copy.Camera = setup.Camera;
            copy.CameraCycles = setup.Cycles;
            return copy;
        }

        /// <summary>Fills the part about drones.</summary>
        /// <param name="flights">All docks in the order of the screen.</param>
        public void SetFlights(MonitorFlight[] flights)
        {
            Docks = flights.Length;
            Flights = flights.Take(MaxLines).ToArray();
        }

        /// <summary>Fills the part about power.</summary>
        /// <param name="readings">All watched sources in an order that stays the same.</param>
        public void SetPower(IReadOnlyList<PowerReading> readings)
        {
            Sources = readings.Count;
            Power = PowerReading.Sort(PowerReading.Numbered(readings)).Take(MaxLines).ToArray();
        }

        /// <summary>Fills the part about traps.</summary>
        /// <param name="readings">All watched traps in an order that stays the same.</param>
        public void SetTraps(IReadOnlyList<TrapReading> readings)
        {
            TrapCount = readings.Count;
            TrapsDark = readings.Count(t => t.Dark);
            TrapsBad = readings.Count(Bad);
            Traps = TrapReading.Sort(readings).Take(MaxLines).ToArray();
        }

        /// <summary>Fills the part about machines.</summary>
        /// <param name="readings">All machines in an order that stays the same.</param>
        public void SetMachines(IReadOnlyList<MachineReading> readings)
        {
            MachineCount = readings.Count;
            MachinesBad = readings.Count(Bad);
            Machines = MachineReading.Sort(readings).Take(MaxLines).ToArray();
        }

        private static bool Bad(MachineReading machine) => machine.Level != PowerLevel.Good;

        private static bool Bad(TrapReading trap) => !trap.Dark && trap.Level != PowerLevel.Good;

        /// <summary>Fills the part about crafting.</summary>
        /// <param name="stations">Number of stations beside interfaces.</param>
        /// <param name="jobs">All queue entries in the order of the screen.</param>
        public void SetJobs(int stations, MonitorJob[] jobs)
        {
            Stations = stations;
            JobCount = jobs.Length;
            Jobs = jobs.Take(MaxLines).ToArray();
        }

        /// <summary>Fills the parts that depend on what is stored.</summary>
        /// <param name="counts">Items by internal name.</param>
        /// <param name="history">Earlier counts.</param>
        /// <param name="now">Seconds on any clock that the history uses too.</param>
        public void SetItems(IReadOnlyDictionary<string, long> counts, MonitorHistory history, double now)
        {
            Items = counts.Values.Sum();
            Types = counts.Count;
            Top = Largest(counts, count => count);
            Changes = Largest(history.ChangesTo(counts), Math.Abs);
            Graph = history.Totals.Concat(new[] { Items }).ToArray();
            GraphMinutes = history.MinutesAt(now);
        }

        // Names break ties, so that equal counts do not swap places.
        private static MonitorLine[] Largest(IReadOnlyDictionary<string, long> counts, Func<long, long> size) =>
            counts.OrderByDescending(p => size(p.Value)).ThenBy(p => p.Key, StringComparer.Ordinal).Take(MaxLines)
                .Select(p => new MonitorLine(p.Key, p.Value)).ToArray();

        /// <summary>Serializes the report. Equal reports give equal bytes.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write((int)State); w.Write(Items); w.Write(Types); w.Write(Disks); w.Write(DiskUsed); w.Write(DiskCapacity);
            w.Write(Boxes); w.Write(SlotsUsed); w.Write(Slots); w.Write(Devices); w.Write(Watts); w.Write(Locked);
            foreach (var lines in new[] { Top, Changes, Pinned })
            {
                w.Write(lines.Length);
                foreach (var line in lines)
                {
                    w.Write(line.Name); w.Write(line.Count);
                }
            }
            w.Write(Graph.Length);
            foreach (long point in Graph)
                w.Write(point);
            w.Write(GraphMinutes);
            w.Write(Targets); w.Write(Unmet); w.Write(Low.Length);
            foreach (var item in Low)
            {
                w.Write(item.Name); w.Write(item.Stored); w.Write(item.Target);
            }
            w.Write(Docks); w.Write(Flights.Length);
            foreach (var flight in Flights)
            {
                w.Write(flight.Dock); w.Write(flight.Target); w.Write((int)flight.State); w.Write(flight.Ends); w.Write(flight.Items); w.Write(flight.Item);
            }
            w.Write(Stations); w.Write(JobCount); w.Write(Jobs.Length);
            foreach (var job in Jobs)
            {
                w.Write(job.Item); w.Write(job.Count); w.Write(job.Station); w.Write((int)job.State); w.Write(job.Ends);
            }
            w.Write(Camera); w.Write(CameraCycles); w.Write(Cameras.Length);
            foreach (var camera in Cameras)
            {
                w.Write(camera.Position); w.Write(camera.Name);
            }
            w.Write(Sources);
            PowerReading.Write(w, Power);
            w.Write(TrapCount); w.Write(TrapsDark); w.Write(TrapsBad);
            TrapReading.Write(w, Traps);
            w.Write(MachineCount); w.Write(MachinesBad);
            MachineReading.Write(w, Machines);
        });

        /// <summary>Reads and checks a report.</summary>
        /// <param name="bytes">Result of <see cref="Encode"/>.</param>
        public static MonitorReport Read(byte[] bytes)
        {
            var report = new MonitorReport();
            SupplyWire.Decode(bytes, r =>
            {
                report.State = ReadState<MonitorState>(r);
                report.Items = r.ReadInt64(); report.Types = r.ReadInt32(); report.Disks = r.ReadInt32();
                report.DiskUsed = r.ReadInt64(); report.DiskCapacity = r.ReadInt64();
                report.Boxes = r.ReadInt32(); report.SlotsUsed = r.ReadInt32(); report.Slots = r.ReadInt32();
                report.Devices = r.ReadInt32(); report.Watts = r.ReadInt32(); report.Locked = r.ReadInt32();
                report.Top = ReadLines(r);
                report.Changes = ReadLines(r);
                report.Pinned = ReadLines(r);
                report.Graph = new long[SupplyWire.Count(r, MaxPoints)];
                for (int i = 0; i < report.Graph.Length; i++)
                    report.Graph[i] = r.ReadInt64();
                report.GraphMinutes = r.ReadInt32();
                report.Targets = r.ReadInt32(); report.Unmet = r.ReadInt32();
                report.Low = new MonitorShortage[SupplyWire.Count(r, MaxLines)];
                for (int i = 0; i < report.Low.Length; i++)
                    report.Low[i] = new MonitorShortage(SupplyWire.Text(r, MaxNameBytes), r.ReadInt64(), r.ReadInt32());
                report.Docks = r.ReadInt32();
                report.Flights = new MonitorFlight[SupplyWire.Count(r, MaxLines)];
                for (int i = 0; i < report.Flights.Length; i++)
                    report.Flights[i] = new MonitorFlight(SupplyWire.Text(r, MaxNameBytes), SupplyWire.Text(r, MaxNameBytes),
                        ReadState<MonitorFlightState>(r), r.ReadInt32(), r.ReadInt64(), SupplyWire.Text(r, MaxNameBytes));
                report.Stations = r.ReadInt32(); report.JobCount = r.ReadInt32();
                report.Jobs = new MonitorJob[SupplyWire.Count(r, MaxLines)];
                for (int i = 0; i < report.Jobs.Length; i++)
                    report.Jobs[i] = new MonitorJob(SupplyWire.Text(r, MaxNameBytes), r.ReadInt32(), SupplyWire.Text(r, MaxNameBytes),
                        ReadState<MonitorJobState>(r), r.ReadInt32());
                report.Camera = r.ReadInt64(); report.CameraCycles = r.ReadBoolean();
                report.Cameras = new MonitorCamera[SupplyWire.Count(r, MaxCameras)];
                for (int i = 0; i < report.Cameras.Length; i++)
                    report.Cameras[i] = new MonitorCamera(r.ReadInt64(), SupplyWire.Text(r, MaxNameBytes));
                report.Sources = r.ReadInt32();
                report.Power = PowerReading.Read(r, MaxLines);
                report.TrapCount = r.ReadInt32(); report.TrapsDark = r.ReadInt32(); report.TrapsBad = r.ReadInt32();
                report.Traps = TrapReading.Read(r, MaxLines);
                report.MachineCount = r.ReadInt32(); report.MachinesBad = r.ReadInt32();
                report.Machines = MachineReading.Read(r, MaxLines);
            });
            return report;
        }

        /// <summary>Reads the number of an enum and refuses one that does not exist.</summary>
        internal static T ReadState<T>(BinaryReader r) where T : struct
        {
            int number = r.ReadInt32();
            return Enum.IsDefined(typeof(T), number) ? (T)(object)number : throw new InvalidDataException("Invalid " + typeof(T).Name + ".");
        }

        private static MonitorLine[] ReadLines(BinaryReader r)
        {
            var lines = new MonitorLine[SupplyWire.Count(r, MaxLines)];
            for (int i = 0; i < lines.Length; i++)
                lines[i] = new MonitorLine(SupplyWire.Text(r, MaxNameBytes), r.ReadInt64());
            return lines;
        }

        /// <summary>Writes a time as 0:05, 12:30 or 1h 05m.</summary>
        /// <param name="seconds">Any time; less than nothing counts as nothing.</param>
        public static string Clock(int seconds)
        {
            seconds = Math.Max(0, seconds);
            return seconds < 3600 ? seconds / 60 + ":" + (seconds % 60).ToString("00")
                : seconds / 3600 + "h " + (seconds / 60 % 60).ToString("00") + "m";
        }

        /// <summary>Shortens a number to what fits on a small screen: 9,999, then 12.3k, 45k, 4.5M and so on.</summary>
        /// <param name="number">Any number.</param>
        /// <param name="from">The first number to shorten.</param>
        public static string Short(long number, int from = 10000)
        {
            double size = Math.Abs((double)number);
            if (size < from)
                return number.ToString("#,0", CultureInfo.InvariantCulture);
            int unit = 0;
            // 999,950 would otherwise be rounded to 1000.0k.
            for (size /= 1000; size >= 999.95 && unit < 3; size /= 1000)
                unit++;
            return (number < 0 ? "-" : "") + size.ToString("0.#", CultureInfo.InvariantCulture) + "kMBT"[unit];
        }
    }

    /// <summary>
    /// Earlier counts of one network as one player sees it, kept in memory only. It covers the last hour, with one
    /// sample every two minutes.
    /// </summary>
    public sealed class MonitorHistory
    {
        public const int MaxSamples = 30;
        private const double SecondsBetween = 120;
        private readonly Queue<KeyValuePair<double, IReadOnlyDictionary<string, long>>> _samples =
            new Queue<KeyValuePair<double, IReadOnlyDictionary<string, long>>>();
        private double _last = double.NegativeInfinity;

        /// <summary>Total items at each sample, oldest first.</summary>
        public IEnumerable<long> Totals => _samples.Select(s => s.Value.Values.Sum());

        /// <summary>Keeps the counts if the last sample is old enough.</summary>
        /// <param name="now">Seconds on any clock that only goes forward.</param>
        /// <param name="counts">Items by name. Must not change afterwards.</param>
        public void Add(double now, IReadOnlyDictionary<string, long> counts)
        {
            if (now - _last < SecondsBetween)
                return;
            _last = now;
            _samples.Enqueue(new KeyValuePair<double, IReadOnlyDictionary<string, long>>(now, counts));
            if (_samples.Count > MaxSamples)
                _samples.Dequeue();
        }

        /// <summary>Returns how much of each item came or went since the oldest sample, without those that stayed the same.</summary>
        /// <param name="counts">Items now.</param>
        public IReadOnlyDictionary<string, long> ChangesTo(IReadOnlyDictionary<string, long> counts)
        {
            var changes = new Dictionary<string, long>();
            if (_samples.Count == 0)
                return changes;
            var before = _samples.Peek().Value;
            foreach (string name in before.Keys.Union(counts.Keys))
            {
                before.TryGetValue(name, out long old);
                counts.TryGetValue(name, out long current);
                if (current != old)
                    changes[name] = current - old;
            }
            return changes;
        }

        /// <summary>Returns the whole minutes since the oldest sample.</summary>
        /// <param name="now">Seconds on the clock used for the samples.</param>
        public int MinutesAt(double now) => _samples.Count == 0 ? 0 : (int)((now - _samples.Peek().Key) / 60);
    }
}
