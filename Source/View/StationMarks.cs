using System;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.View
{
    /// <summary>What players chose for stations with a fire at a storage terminal, as far as the game has no place for it.</summary>
    public sealed class StationMarks
    {
        private const int Version = 1;

        // The order is that of the save file, so only append.
        private readonly HoldList[] _all = { new HoldList(), new HoldList(), new HoldList() };

        /// <summary>Forges that leave raw material as it is.</summary>
        public HoldList Paused => _all[0];
        /// <summary>Stations whose fire goes out once there is nothing left to do.</summary>
        public HoldList AutoOff => _all[1];
        /// <summary>Stations whose fire was put out on purpose, which is no reason for an alarm.</summary>
        public HoldList PutOut => _all[2];

        /// <summary>Whether there is something to save.</summary>
        public bool Dirty
        {
            get => _all.Any(list => list.Dirty);
            set
            {
                foreach (var list in _all)
                    list.Dirty = value;
            }
        }

        /// <summary>Drops what no longer fits the world, as <see cref="HoldList.Tidy"/> does.</summary>
        /// <returns>Forges that have to smelt again.</returns>
        public long[] Tidy(Func<long, string> blockAt, Func<long, bool> unseen, Func<long, long, bool> lost, Func<long, long?> heir) =>
            _all.Select(list => list.Tidy(blockAt, unseen, lost, heir)).ToArray()[0];

        /// <summary>Writes everything to a save file.</summary>
        public void Write(BinaryWriter w)
        {
            w.Write(Version);
            foreach (var list in _all)
                list.Write(w);
        }

        /// <summary>Reads what <see cref="Write"/> wrote.</summary>
        /// <exception cref="InvalidDataException">The file is damaged or from a newer version.</exception>
        public static StationMarks Read(BinaryReader r)
        {
            if (r.ReadInt32() != Version)
                throw new InvalidDataException("Unknown version of the station file.");
            var marks = new StationMarks();
            for (int i = 0; i < marks._all.Length; i++)
                marks._all[i] = HoldList.Read(r);
            return marks;
        }
    }
}
