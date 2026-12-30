using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>Whether a monitor has anything to show.</summary>
    public enum MonitorState { Ready, Partial, Disconnected, Conflict, NoPower }

    /// <summary>What a monitor shows. The number is kept in the block, so only add at the end.</summary>
    public enum MonitorPage { Overview, Items, Changes }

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

    /// <summary>What one player sees on the monitors of one network. It only counts storage that this player may open.</summary>
    public sealed class MonitorReport
    {
        public const int MaxLines = 8, MaxPoints = MonitorHistory.MaxSamples + 1;
        private const int MaxNameBytes = 256;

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
            foreach (var lines in new[] { Top, Changes })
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
        });

        /// <summary>Reads and checks a report.</summary>
        /// <param name="bytes">Result of <see cref="Encode"/>.</param>
        public static MonitorReport Read(byte[] bytes)
        {
            var report = new MonitorReport();
            SupplyWire.Decode(bytes, r =>
            {
                report.State = (MonitorState)r.ReadInt32();
                if (!Enum.IsDefined(typeof(MonitorState), report.State))
                    throw new InvalidDataException("Invalid monitor state.");
                report.Items = r.ReadInt64(); report.Types = r.ReadInt32(); report.Disks = r.ReadInt32();
                report.DiskUsed = r.ReadInt64(); report.DiskCapacity = r.ReadInt64();
                report.Boxes = r.ReadInt32(); report.SlotsUsed = r.ReadInt32(); report.Slots = r.ReadInt32();
                report.Devices = r.ReadInt32(); report.Watts = r.ReadInt32(); report.Locked = r.ReadInt32();
                report.Top = ReadLines(r);
                report.Changes = ReadLines(r);
                report.Graph = new long[SupplyWire.Count(r, MaxPoints)];
                for (int i = 0; i < report.Graph.Length; i++)
                    report.Graph[i] = r.ReadInt64();
                report.GraphMinutes = r.ReadInt32();
            });
            return report;
        }

        private static MonitorLine[] ReadLines(BinaryReader r)
        {
            var lines = new MonitorLine[SupplyWire.Count(r, MaxLines)];
            for (int i = 0; i < lines.Length; i++)
                lines[i] = new MonitorLine(SupplyWire.Text(r, MaxNameBytes), r.ReadInt64());
            return lines;
        }

        /// <summary>Shortens a number to what fits on a small screen: 9,999, then 12.3k, 45k, 4.5M and so on.</summary>
        /// <param name="number">Any number.</param>
        public static string Short(long number)
        {
            double size = Math.Abs((double)number);
            if (size < 10000)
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
