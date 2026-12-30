using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.View
{
    /// <summary>What players chose for one monitor, apart from its page. Never changes; a choice makes a new one.</summary>
    public sealed class MonitorSetup : IEquatable<MonitorSetup>
    {
        /// <summary>The most pinned items on one monitor.</summary>
        public const int MaxPins = 16;
        public const int MaxNameLength = 128;

        /// <summary>A monitor for which nobody chose anything: no items, and the first camera.</summary>
        public static readonly MonitorSetup Default = new MonitorSetup(new string[0], 0, false);

        /// <summary>Internal names of the pinned items, in the order they were pinned. Names only, never stock.</summary>
        public IReadOnlyList<string> Pins { get; }

        /// <summary>Position of the camera to show, packed into a number. 0 is the first one there is.</summary>
        public long Camera { get; }

        /// <summary>Whether it shows all cameras in turn.</summary>
        public bool Cycles { get; }

        /// <summary>Creates a setup.</summary>
        public MonitorSetup(IReadOnlyList<string> pins, long camera, bool cycles)
        {
            if (pins.Count > MaxPins || pins.Distinct().Count() != pins.Count || pins.Any(n => string.IsNullOrEmpty(n) || n.Length > MaxNameLength))
                throw new ArgumentException("Invalid pinned items.");
            Pins = pins;
            Camera = camera;
            Cycles = cycles;
        }

        /// <summary>Returns the setup with an item pinned or taken away. A full list stays as it is.</summary>
        /// <param name="name">Internal name of the item.</param>
        /// <param name="pinned">Whether it should be on the list.</param>
        public MonitorSetup WithPin(string name, bool pinned)
        {
            if (pinned && (Pins.Count >= MaxPins || Pins.Contains(name)))
                return this;
            var others = Pins.Where(n => n != name);
            return new MonitorSetup((pinned ? others.Concat(new[] { name }) : others).ToArray(), Camera, Cycles);
        }

        /// <summary>Returns the setup with another choice of camera.</summary>
        public MonitorSetup WithCamera(long camera, bool cycles) => new MonitorSetup(Pins, camera, cycles);

        public bool Equals(MonitorSetup other) =>
            other != null && Camera == other.Camera && Cycles == other.Cycles && Pins.SequenceEqual(other.Pins);

        public override bool Equals(object obj) => Equals(obj as MonitorSetup);

        public override int GetHashCode() => (Camera, Cycles, Pins.Count).GetHashCode();
    }

    /// <summary>The setups of all monitors, by the monitor's position.</summary>
    public sealed class MonitorSetups
    {
        private const int Magic = 0x4D435352, Version = 2; // RSCM
        private readonly Dictionary<long, MonitorSetup> _setups = new Dictionary<long, MonitorSetup>();

        /// <summary>Whether there is something to save.</summary>
        public bool Dirty { get; set; }

        /// <summary>Returns the setup of a monitor.</summary>
        public MonitorSetup Get(long monitor) => _setups.TryGetValue(monitor, out var setup) ? setup : MonitorSetup.Default;

        /// <summary>Replaces the setup of a monitor. The default one forgets the monitor.</summary>
        public void Set(long monitor, MonitorSetup setup)
        {
            if (Get(monitor).Equals(setup))
                return;
            if (setup.Equals(MonitorSetup.Default))
                _setups.Remove(monitor);
            else
                _setups[monitor] = setup;
            Dirty = true;
        }

        /// <summary>Writes all monitors.</summary>
        public void Write(BinaryWriter w)
        {
            w.Write(Magic); w.Write(Version); w.Write(_setups.Count);
            foreach (var pair in _setups.OrderBy(p => p.Key))
            {
                w.Write(pair.Key); w.Write(pair.Value.Camera); w.Write(pair.Value.Cycles); w.Write(pair.Value.Pins.Count);
                foreach (string name in pair.Value.Pins)
                    w.Write(name);
            }
        }

        /// <summary>Reads and checks what <see cref="Write"/> wrote.</summary>
        public static MonitorSetups Read(BinaryReader r)
        {
            try
            {
                if (r.ReadInt32() != Magic || r.ReadInt32() != Version)
                    throw new InvalidDataException("Unknown monitor file.");
                var store = new MonitorSetups();
                int count = Count(r, 1 << 20);
                for (int i = 0; i < count; i++)
                {
                    long monitor = r.ReadInt64(), camera = r.ReadInt64();
                    bool cycles = r.ReadBoolean();
                    var names = new string[Count(r, MonitorSetup.MaxPins)];
                    for (int n = 0; n < names.Length; n++)
                        names[n] = r.ReadString();
                    store._setups.Add(monitor, new MonitorSetup(names, camera, cycles));
                }
                return store;
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException)
            {
                throw new InvalidDataException("Broken monitor file.", e);
            }
        }

        private static int Count(BinaryReader r, int max)
        {
            int count = r.ReadInt32();
            return count >= 0 && count <= max ? count : throw new InvalidDataException("Invalid monitor count.");
        }
    }
}
