using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>
    /// What a machine is doing. The first group is for stations that burn fuel; Working has an order and Burning only heats. The second is
    /// for collectors such as the dew collector.
    /// </summary>
    public enum MachineState { Working, Burning, Off, InUse, NotLit, NoFuel, OutputFull, Filling, Full, NoSupply, NoAnimals, Blocked, Idle }

    /// <summary>One machine beside an interface.</summary>
    public sealed class MachineReading
    {
        /// <summary>With less fuel than this, in seconds, a burning station needs attention.</summary>
        public const int LowFuel = 600;
        public const int MaxMetals = 16;
        private const int MaxNameBytes = 512;

        /// <summary>The internal name of its block.</summary>
        public string Block = "";
        public MachineState State;
        /// <summary>The internal name of what it makes, or an empty text, and how many are still to come.</summary>
        public string Item = "";
        public int Count;
        /// <summary>Whether it is a station with a fire, and the seconds that its fuel would last. 0 while it burns, see <see cref="Ends"/>.</summary>
        public bool Station;
        public int Fuel;
        /// <summary>Second on the host's clock when the fuel is gone or a collector has the next item, or 0 if neither is under way.</summary>
        public int Ends;
        /// <summary>How many places of a collector have something to take, and how many there are.</summary>
        public int Ready, Places;
        /// <summary>The molten materials in a forge.</summary>
        public MonitorLine[] Metals = new MonitorLine[0];
        /// <summary>Where it is: east, up and north.</summary>
        public int X, Y, Z;
        /// <summary>Tells machines of the same kind apart, from 1 on. 0 if there is no other.</summary>
        public int Number;
        /// <summary>How urgent it is to look after it.</summary>
        public PowerLevel Level;

        /// <summary>Returns what a station that burns fuel is doing.</summary>
        /// <param name="inUse">Whether a player has it open, who then sees to it.</param>
        /// <param name="ordered">Whether something is queued.</param>
        /// <param name="burning">Whether its fire is on.</param>
        /// <param name="fuel">Whether it has fuel.</param>
        /// <param name="full">Whether a finished item finds no room.</param>
        /// <param name="putOut">Whether a player put its fire out at a terminal, which is no reason for an alarm.</param>
        public static MachineState OfStation(bool inUse, bool ordered, bool burning, bool fuel, bool full, bool putOut = false) =>
            inUse ? MachineState.InUse
            : !ordered || !burning && putOut ? burning ? MachineState.Burning : MachineState.Off
            : !burning ? fuel ? MachineState.NotLit : MachineState.NoFuel
            : full ? MachineState.OutputFull : MachineState.Working;

        /// <summary>Returns what a collector is doing. It works as long as one of its products can go on.</summary>
        /// <param name="blocked">Whether it is under a roof or under water.</param>
        /// <param name="kinds">How many products it has.</param>
        /// <param name="full">How many of them have no room.</param>
        /// <param name="starved">How many of the others lack what they are made from.</param>
        /// <param name="animals">Whether it has the animals that it needs, if any.</param>
        public static MachineState OfCollector(bool blocked, int kinds, int full, int starved, bool animals) =>
            blocked ? MachineState.Blocked
            : full >= kinds ? MachineState.Full
            : !animals ? MachineState.NoAnimals
            : full + starved >= kinds ? MachineState.NoSupply : MachineState.Filling;

        /// <summary>Judges what was filled in. Lacking supplies are shown, but are no warning: many leave a collector idle on purpose.</summary>
        /// <param name="fuel">Seconds that the fuel of a station lasts.</param>
        public MachineReading Judge(double fuel = 0)
        {
            bool stopped = State == MachineState.NotLit || State == MachineState.NoFuel || State == MachineState.OutputFull;
            bool low = (State == MachineState.Working || State == MachineState.Burning) && fuel < LowFuel;
            Level = stopped ? PowerLevel.Critical : low || State == MachineState.Full ? PowerLevel.Low : PowerLevel.Good;
            return this;
        }

        /// <summary>Numbers machines of the same kind and puts the most urgent first.</summary>
        /// <param name="readings">In an order that stays the same, such as by position.</param>
        public static MachineReading[] Sort(IReadOnlyList<MachineReading> readings)
        {
            foreach (var kind in readings.GroupBy(r => r.Block).Where(g => g.Count() > 1))
            {
                int number = 0;
                foreach (var reading in kind)
                    reading.Number = ++number;
            }
            return readings.OrderByDescending(r => r.Level).ThenByDescending(r => r.Station).ThenBy(r => r.State)
                .ThenBy(r => r.Block, StringComparer.Ordinal).ThenBy(r => r.Number).ToArray();
        }

        /// <summary>Writes readings.</summary>
        public static void Write(BinaryWriter w, MachineReading[] readings)
        {
            w.Write(readings.Length);
            foreach (var r in readings)
            {
                w.Write(r.Block); w.Write((int)r.State); w.Write(r.Item); w.Write(r.Count); w.Write(r.Station); w.Write(r.Fuel); w.Write(r.Ends);
                w.Write(r.Ready); w.Write(r.Places); w.Write(r.X); w.Write(r.Y); w.Write(r.Z); w.Write(r.Number); w.Write((int)r.Level);
                w.Write(r.Metals.Length);
                foreach (var metal in r.Metals)
                {
                    w.Write(metal.Name); w.Write(metal.Count);
                }
            }
        }

        /// <summary>Reads and checks what <see cref="Write"/> wrote.</summary>
        /// <param name="most">The most readings to accept.</param>
        public static MachineReading[] Read(BinaryReader r, int most)
        {
            var readings = new MachineReading[SupplyWire.Count(r, most)];
            for (int i = 0; i < readings.Length; i++)
            {
                var reading = readings[i] = new MachineReading
                {
                    Block = SupplyWire.Text(r, MaxNameBytes), State = MonitorReport.ReadState<MachineState>(r), Item = SupplyWire.Text(r, MaxNameBytes),
                    Count = r.ReadInt32(), Station = r.ReadBoolean(), Fuel = r.ReadInt32(), Ends = r.ReadInt32(), Ready = r.ReadInt32(),
                    Places = r.ReadInt32(), X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(), Number = r.ReadInt32(),
                    Level = MonitorReport.ReadState<PowerLevel>(r), Metals = new MonitorLine[SupplyWire.Count(r, MaxMetals)]
                };
                for (int j = 0; j < reading.Metals.Length; j++)
                    reading.Metals[j] = new MonitorLine(SupplyWire.Text(r, MaxNameBytes), r.ReadInt64());
            }
            return readings;
        }
    }
}
