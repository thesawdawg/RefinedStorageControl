using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>
    /// Blocks for which the mod keeps something that the game has no place for, such as a trap without power. Each entry belongs to the
    /// block that made it, its holder, and ends with it, so that nothing stays stuck.
    /// </summary>
    public sealed class HoldList
    {
        private const int MaxBlockBytes = 512, MaxMarks = 100000;

        private sealed class Mark
        {
            public string Block;
            public long Holder;
        }

        private readonly Dictionary<long, Mark> _marks = new Dictionary<long, Mark>();

        /// <summary>Whether there is something to save.</summary>
        public bool Dirty { get; set; }
        public int Count => _marks.Count;
        /// <summary>Positions of the blocks.</summary>
        public long[] Devices => _marks.Keys.ToArray();

        public bool Has(long device) => _marks.ContainsKey(device);

        /// <summary>Adds a block, or gives it another holder.</summary>
        /// <param name="device">Its position.</param>
        /// <param name="block">Its internal name.</param>
        /// <param name="holder">Position of the block that did it.</param>
        public void Add(long device, string block, long holder)
        {
            _marks[device] = new Mark { Block = block, Holder = holder };
            Dirty = true;
        }

        public void Remove(long device) => Dirty |= _marks.Remove(device);

        /// <summary>Drops what no longer fits the world.</summary>
        /// <param name="blockAt">Returns the name of the block at a position, or null if it is gone.</param>
        /// <param name="unseen">Whether nobody can tell now what is at a position. It is then left alone.</param>
        /// <param name="lost">Whether a holder, the first position, certainly no longer reaches a block, the second.</param>
        /// <param name="heir">Returns another holder that reaches a block, or null.</param>
        /// <returns>Blocks that are still there and are free now.</returns>
        public long[] Tidy(Func<long, string> blockAt, Func<long, bool> unseen, Func<long, long, bool> lost, Func<long, long?> heir)
        {
            var free = new List<long>();
            foreach (var pair in _marks.Where(p => !unseen(p.Key)).ToArray())
            {
                if (blockAt(pair.Key) != pair.Value.Block)
                {
                    Remove(pair.Key);
                    continue;
                }
                if (!lost(pair.Value.Holder, pair.Key))
                    continue;
                var other = heir(pair.Key);
                if (other.HasValue)
                {
                    pair.Value.Holder = other.Value;
                    Dirty = true;
                    continue;
                }
                Remove(pair.Key);
                free.Add(pair.Key);
            }
            return free.ToArray();
        }

        /// <summary>Writes the list to a save file.</summary>
        public void Write(BinaryWriter w)
        {
            w.Write(_marks.Count);
            foreach (var mark in _marks) { w.Write(mark.Key); w.Write(mark.Value.Block); w.Write(mark.Value.Holder); }
        }

        /// <summary>Reads what <see cref="Write"/> wrote.</summary>
        /// <exception cref="InvalidDataException">The file is damaged.</exception>
        public static HoldList Read(BinaryReader r)
        {
            var list = new HoldList();
            int count = SupplyWire.Count(r, MaxMarks);
            for (int i = 0; i < count; i++)
                list._marks[r.ReadInt64()] = new Mark { Block = SupplyWire.Text(r, MaxBlockBytes), Holder = r.ReadInt64() };
            return list;
        }
    }
}
