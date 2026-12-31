using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>
    /// What a powered trap is doing. Armed waits for a sensor and Off was switched off by a player. NoPower was not, and CutOff has
    /// lost its wire. Unlocked is a turret whose ammo is not locked in, so it does not fire.
    /// </summary>
    public enum TrapState { Working, Armed, Off, Unlocked, NoPower, CutOff, Empty, Broken }

    /// <summary>One powered trap on the wires of a watched power source.</summary>
    public readonly struct TrapReading
    {
        /// <summary>Below this much health, and below this many shots, a trap needs attention.</summary>
        public const int LowHealth = 50, LowAmmo = 50;
        /// <summary>Up to this much health a trap may be gone after the next few hits.</summary>
        private const int LastHealth = 25;
        private const int MaxNameBytes = 512;

        /// <summary>The internal name of the trap's block.</summary>
        public string Block { get; }
        public TrapState State { get; }
        /// <summary>Health in percent, or -1 if nobody was near it since the game started.</summary>
        public int Health { get; }
        /// <summary>Shots that are left, or -1 for a trap that needs none.</summary>
        public int Ammo { get; }
        /// <summary>Where it is: east, up and north.</summary>
        public int X { get; }
        public int Y { get; }
        public int Z { get; }
        /// <summary>Tells traps of the same kind apart, from 1 on. 0 if there is no other.</summary>
        public int Number { get; }

        /// <summary>Whether it stands without power although nobody switched it off.</summary>
        public bool Dark => State == TrapState.NoPower || State == TrapState.CutOff;

        /// <summary>How urgent it is to look after it.</summary>
        public PowerLevel Level =>
            Dark || State == TrapState.Empty || State == TrapState.Broken || (Health >= 0 && Health <= LastHealth) ? PowerLevel.Critical
            : State == TrapState.Unlocked || (Health >= 0 && Health < LowHealth) || (Ammo >= 0 && Ammo < LowAmmo) ? PowerLevel.Low : PowerLevel.Good;

        private TrapReading(string block, TrapState state, int health, int ammo, int x, int y, int z, int number)
        {
            Block = block;
            State = state;
            Health = health;
            Ammo = ammo;
            X = x;
            Y = y;
            Z = z;
            Number = number;
        }

        /// <summary>Creates a reading.</summary>
        /// <param name="block">Internal name of the block.</param>
        /// <param name="supply">What its wires say: Working, Armed, Off, NoPower or CutOff.</param>
        /// <param name="health">Health in percent, or -1 if unknown.</param>
        /// <param name="stopsAt">The health in percent at which this kind of trap stops working, or 0.</param>
        /// <param name="ammo">Shots left, or -1 for a trap that needs none.</param>
        /// <param name="locked">Whether the ammo is locked in, without which a turret does not fire.</param>
        /// <param name="x">Position to the east.</param>
        /// <param name="y">Height.</param>
        /// <param name="z">Position to the north.</param>
        public static TrapReading Of(string block, TrapState supply, int health, int stopsAt, int ammo, bool locked, int x, int y, int z)
        {
            // The reason that takes a repair or a refill comes first: power alone would not bring the trap back.
            var state = stopsAt > 0 && health >= 0 && health <= stopsAt ? TrapState.Broken
                : ammo == 0 ? TrapState.Empty
                : supply == TrapState.NoPower || supply == TrapState.CutOff ? supply
                : ammo > 0 && !locked ? TrapState.Unlocked : supply;
            return new TrapReading(block, state, health, ammo, x, y, z, 0);
        }

        /// <summary>Numbers traps of the same kind and puts the most urgent first.</summary>
        /// <param name="readings">In an order that stays the same, such as by position.</param>
        public static TrapReading[] Sort(IReadOnlyList<TrapReading> readings)
        {
            var counts = readings.GroupBy(r => r.Block).ToDictionary(g => g.Key, g => g.Count());
            var used = new Dictionary<string, int>();
            return readings.Select(r =>
            {
                if (counts[r.Block] == 1)
                    return r;
                used.TryGetValue(r.Block, out int number);
                used[r.Block] = ++number;
                return new TrapReading(r.Block, r.State, r.Health, r.Ammo, r.X, r.Y, r.Z, number);
            }).OrderByDescending(r => r.Level).ThenByDescending(r => r.State).ThenBy(r => r.Health < 0 ? 100 : r.Health)
                .ThenBy(r => r.Block, StringComparer.Ordinal).ThenBy(r => r.Number).ToArray();
        }

        /// <summary>Returns the way to a place as one of eight: 0 is north, 1 north-east, and so on clockwise. -1 is right here.</summary>
        /// <param name="east">Blocks to the east.</param>
        /// <param name="north">Blocks to the north.</param>
        public static int WayTo(int east, int north) =>
            east == 0 && north == 0 ? -1 : ((int)Math.Round(Math.Atan2(east, north) / (Math.PI / 4)) + 8) % 8;

        /// <summary>Writes readings.</summary>
        public static void Write(BinaryWriter w, TrapReading[] readings)
        {
            w.Write(readings.Length);
            foreach (var r in readings)
            {
                w.Write(r.Block); w.Write((int)r.State); w.Write(r.Health); w.Write(r.Ammo);
                w.Write(r.X); w.Write(r.Y); w.Write(r.Z); w.Write(r.Number);
            }
        }

        /// <summary>Reads and checks what <see cref="Write"/> wrote.</summary>
        /// <param name="most">The most readings to accept.</param>
        public static TrapReading[] Read(BinaryReader r, int most)
        {
            var readings = new TrapReading[SupplyWire.Count(r, most)];
            for (int i = 0; i < readings.Length; i++)
                readings[i] = new TrapReading(SupplyWire.Text(r, MaxNameBytes), MonitorReport.ReadState<TrapState>(r), r.ReadInt32(), r.ReadInt32(),
                    r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            return readings;
        }
    }
}
