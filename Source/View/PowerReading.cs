using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>What a generator, battery bank or solar bank is doing. NoParts has no engine, battery or cell in it.</summary>
    public enum PowerState { Running, Off, Charging, Standby, NoSun, NoParts }

    /// <summary>How urgent it is to look after a power source.</summary>
    public enum PowerLevel { Good, Low, Critical }

    /// <summary>One power source as a Power Alerter sees it.</summary>
    public readonly struct PowerReading
    {
        private const int MaxNameBytes = 512;

        /// <summary>The internal name of the source's block.</summary>
        public string Block { get; }
        /// <summary>The name that a player gave the alerter, or nothing.</summary>
        public string Label { get; }
        /// <summary>Whether the alerter watches more than this source, so that its name alone does not tell which one is meant.</summary>
        public bool Shared { get; }
        /// <summary>Tells sources apart that would have the same title, from 1 on. 0 if there is no other.</summary>
        public int Number { get; }
        public PowerState State { get; }
        /// <summary>Fuel or charge that is left. 0 only if there is none at all, and -1 for a source that stores nothing.</summary>
        public int Percent { get; }
        /// <summary>Watts it gives now, and the most it can give.</summary>
        public int Used { get; }
        public int Output { get; }
        /// <summary>How long it lasts at its use of the last half minute, or -1 if it is not running down.</summary>
        public int Minutes { get; }
        public PowerLevel Level { get; }

        /// <summary>Creates a reading.</summary>
        public PowerReading(string block, PowerState state, int percent, int used, int output, int minutes,
            PowerLevel level = PowerLevel.Good, string label = "", bool shared = false, int number = 0)
        {
            Block = block;
            State = state;
            Percent = percent;
            Used = used;
            Output = output;
            Minutes = minutes;
            Level = level;
            Label = label;
            Shared = shared;
            Number = number;
        }

        /// <summary>Returns the same reading as judged by one alerter.</summary>
        public PowerReading SeenBy(string label, bool shared, PowerLevel level) =>
            new PowerReading(Block, State, Percent, Used, Output, Minutes, level, label, shared, Number);

        /// <summary>Numbers the readings that would have the same title.</summary>
        /// <param name="readings">In an order that stays the same, such as by position.</param>
        public static PowerReading[] Numbered(IReadOnlyList<PowerReading> readings)
        {
            (string, string) Title(PowerReading r) => (r.Label, r.Label.Length == 0 || r.Shared ? r.Block : "");
            var counts = readings.GroupBy(Title).ToDictionary(g => g.Key, g => g.Count());
            var used = new Dictionary<(string, string), int>();
            return readings.Select(r =>
            {
                var title = Title(r);
                if (counts[title] == 1)
                    return r;
                used.TryGetValue(title, out int number);
                used[title] = ++number;
                return new PowerReading(r.Block, r.State, r.Percent, r.Used, r.Output, r.Minutes, r.Level, r.Label, r.Shared, number);
            }).ToArray();
        }

        /// <summary>Puts readings in the order of the screen: the most urgent first, then those with the least left.</summary>
        public static PowerReading[] Sort(IEnumerable<PowerReading> readings) =>
            readings.OrderByDescending(r => r.Level).ThenBy(r => r.Percent < 0 ? int.MaxValue : r.Percent)
                .ThenBy(r => r.Label, StringComparer.Ordinal).ThenBy(r => r.Block, StringComparer.Ordinal).ThenBy(r => r.Number).ToArray();

        /// <summary>Writes readings.</summary>
        public static void Write(BinaryWriter w, PowerReading[] readings)
        {
            w.Write(readings.Length);
            foreach (var r in readings)
            {
                w.Write(r.Block); w.Write(r.Label); w.Write(r.Shared); w.Write(r.Number); w.Write((int)r.State); w.Write(r.Percent);
                w.Write(r.Used); w.Write(r.Output); w.Write(r.Minutes); w.Write((int)r.Level);
            }
        }

        /// <summary>Reads and checks what <see cref="Write"/> wrote.</summary>
        /// <param name="most">The most readings to accept.</param>
        public static PowerReading[] Read(BinaryReader r, int most)
        {
            var readings = new PowerReading[SupplyWire.Count(r, most)];
            for (int i = 0; i < readings.Length; i++)
            {
                string block = SupplyWire.Text(r, MaxNameBytes), label = SupplyWire.Text(r, MaxNameBytes);
                bool shared = r.ReadBoolean();
                int number = r.ReadInt32();
                var state = MonitorReport.ReadState<PowerState>(r);
                int percent = r.ReadInt32(), used = r.ReadInt32(), output = r.ReadInt32(), minutes = r.ReadInt32();
                readings[i] = new PowerReading(block, state, percent, used, output, minutes, MonitorReport.ReadState<PowerLevel>(r), label, shared, number);
            }
            return readings;
        }
    }

    /// <summary>Works out how long one source lasts. Traps and other devices switch on and off, so it uses the average of about half a minute.</summary>
    public sealed class PowerMeter
    {
        /// <summary>How often the game takes the watts in use from a source (PowerManager.UPDATE_TIME_SEC).</summary>
        public const double SecondsPerDraw = 0.16;
        private const double SecondsToFollow = 30, Nothing = 0.5;
        private double _average, _last;

        /// <summary>Takes a sample.</summary>
        /// <param name="now">Seconds on any clock that only goes forward.</param>
        /// <param name="draining">Whether it lives on what it has stored.</param>
        /// <param name="units">What is stored. The game takes as many units each time as there are watts in use.</param>
        /// <param name="used">Watts in use.</param>
        /// <returns>Whole minutes left, or -1 if it is not running down.</returns>
        public int Sample(double now, bool draining, double units, int used)
        {
            double passed = now - _last;
            _last = now;
            if (!draining)
            {
                _average = 0;
                return -1;
            }
            // From nothing it starts at once: after a restart the first sample can come before the first draw.
            _average = _average < Nothing ? used : _average + (used - _average) * (1 - Math.Exp(-passed / SecondsToFollow));
            if (_average < Nothing)
                return -1;
            double minutes = Math.Min(units / _average * SecondsPerDraw / 60, 6000);
            // Nobody needs hours to the minute, and each change is sent to the other players.
            return minutes >= 120 ? (int)(minutes / 5) * 5 : (int)minutes;
        }
    }

    /// <summary>
    /// When an alerter warns. Each limit is one of a few steps, so that both fit into the block's own 4 + 4 spare bits, which the
    /// game saves and sends to all players. In them 0 is the default.
    /// </summary>
    public readonly struct PowerLimits
    {
        private const int DefaultStep = 5, UrgentMinutes = 5;
        private static readonly int[] Percents = { 0, 5, 10, 15, 20, 25, 30, 40, 50, 60, 75 };
        private static readonly int[] Times = { 0, 5, 10, 15, 20, 30, 45, 60, 90, 120, 180, 240, 360 };
        private readonly int _percent, _time;

        /// <summary>Warns below this much fuel or charge. 0 is never.</summary>
        public int Percent => Percents[(_percent + DefaultStep) % Percents.Length];
        /// <summary>Warns when it lasts less than this. 0 is never.</summary>
        public int Minutes => Times[(_time + DefaultStep) % Times.Length];
        /// <summary>The numbers to keep in the block.</summary>
        public byte PercentBits => (byte)_percent;
        public byte TimeBits => (byte)_time;

        /// <summary>Creates limits from what is kept in a block.</summary>
        public PowerLimits(int percentBits, int timeBits)
        {
            _percent = percentBits % Percents.Length;
            _time = timeBits % Times.Length;
        }

        /// <summary>Returns the limits with another percentage: the next larger or smaller step, if there is one.</summary>
        public PowerLimits WithPercentStep(int step) => new PowerLimits(Step(_percent, step, Percents.Length), _time);

        /// <summary>Returns the limits with another time: the next larger or smaller step, if there is one.</summary>
        public PowerLimits WithTimeStep(int step) => new PowerLimits(_percent, Step(_time, step, Times.Length));

        private static int Step(int bits, int step, int count)
        {
            int index = Math.Max(0, Math.Min(count - 1, (bits + DefaultStep) % count + step));
            return (index - DefaultStep + count) % count;
        }

        /// <summary>Judges a source. A warning ends a little above its limit, so that it does not come and go.</summary>
        /// <param name="reading">The source.</param>
        /// <param name="before">What it was judged the last time.</param>
        public PowerLevel Judge(PowerReading reading, PowerLevel before)
        {
            if (reading.State == PowerState.NoParts || reading.Percent < 0)
                return PowerLevel.Good; // it has nothing that could run out
            if (reading.Percent == 0)
                return PowerLevel.Critical;
            bool timed = Minutes > 0 && reading.Minutes >= 0;
            if (timed && reading.Minutes < UrgentMinutes + (before == PowerLevel.Critical ? 1 : 0))
                return PowerLevel.Critical;
            bool warned = before != PowerLevel.Good;
            return (Percent > 0 && reading.Percent < Percent + (warned ? 3 : 0)) || (timed && reading.Minutes < Minutes * (warned ? 1.25 : 1))
                ? PowerLevel.Low : PowerLevel.Good;
        }
    }
}
