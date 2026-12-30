using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.View
{
    /// <summary>The items that players pinned to monitors, by the monitor's position. Names only, never stock.</summary>
    public sealed class MonitorPins
    {
        /// <summary>The most items on one monitor.</summary>
        public const int Max = 16;
        public const int MaxNameLength = 128;
        private const int Magic = 0x4D435352, Version = 1; // RSCM
        private static readonly string[] None = new string[0];
        private readonly Dictionary<long, string[]> _pins = new Dictionary<long, string[]>();

        /// <summary>Whether there is something to save.</summary>
        public bool Dirty { get; set; }

        /// <summary>Returns a monitor's items in the order they were pinned.</summary>
        public string[] Get(long monitor) => _pins.TryGetValue(monitor, out var names) ? names : None;

        /// <summary>Replaces a monitor's items. No items forget the monitor.</summary>
        public void Set(long monitor, string[] names)
        {
            Check(names);
            if (Get(monitor).SequenceEqual(names))
                return;
            if (names.Length == 0)
                _pins.Remove(monitor);
            else
                _pins[monitor] = names;
            Dirty = true;
        }

        /// <summary>Returns a list with an item pinned or taken away. A full list stays as it is.</summary>
        /// <param name="names">The list before.</param>
        /// <param name="name">Internal name of the item.</param>
        /// <param name="pinned">Whether it should be on the list.</param>
        public static string[] Change(string[] names, string name, bool pinned)
        {
            if (!pinned)
                return names.Where(n => n != name).ToArray();
            return names.Length >= Max || names.Contains(name) ? names : names.Concat(new[] { name }).ToArray();
        }

        /// <summary>Writes all monitors.</summary>
        public void Write(BinaryWriter w)
        {
            w.Write(Magic); w.Write(Version); w.Write(_pins.Count);
            foreach (var pair in _pins.OrderBy(p => p.Key))
            {
                w.Write(pair.Key); w.Write(pair.Value.Length);
                foreach (string name in pair.Value)
                    w.Write(name);
            }
        }

        /// <summary>Reads and checks what <see cref="Write"/> wrote.</summary>
        public static MonitorPins Read(BinaryReader r)
        {
            try
            {
                if (r.ReadInt32() != Magic || r.ReadInt32() != Version)
                    throw new InvalidDataException("Unknown monitor file.");
                var store = new MonitorPins();
                int count = Count(r, 1 << 20);
                for (int i = 0; i < count; i++)
                {
                    long monitor = r.ReadInt64();
                    var names = new string[Count(r, Max)];
                    for (int n = 0; n < names.Length; n++)
                        names[n] = r.ReadString();
                    Check(names);
                    store._pins.Add(monitor, names);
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

        private static void Check(string[] names)
        {
            if (names.Length > Max || names.Distinct().Count() != names.Length || names.Any(n => string.IsNullOrEmpty(n) || n.Length > MaxNameLength))
                throw new ArgumentException("Invalid pinned items.");
        }
    }
}
