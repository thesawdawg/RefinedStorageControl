using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Logistics
{
    /// <summary>One slot of cargo: an exact item state and how many of it.</summary>
    public sealed class CargoStack
    {
        public const int MaxKeyBytes = 65536;

        public string ItemName { get; }
        public ItemKey Key { get; }
        public int Count { get; }
        public int MaxStack { get; }

        public CargoStack(string itemName, ItemKey key, int count, int maxStack)
        {
            if (string.IsNullOrEmpty(itemName) || key.RawBytes == null || key.RawBytes.Length > MaxKeyBytes)
                throw new ArgumentException("Cargo needs a named item with bounded state.");
            if (count <= 0 || maxStack <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), "Cargo counts must be positive.");
            ItemName = itemName;
            Key = key;
            Count = count;
            MaxStack = maxStack;
        }

        /// <summary>A short, stable name for this exact item, used to recognise a clicked row.</summary>
        public long Fingerprint => FingerprintOf(Key);

        /// <summary>Returns the FNV-1a hash of an item's exact state.</summary>
        public static long FingerprintOf(ItemKey key)
        {
            ulong hash = 14695981039346656037;
            foreach (byte b in key.RawBytes)
                hash = unchecked((hash ^ b) * 1099511628211);
            return unchecked((long)hash);
        }

        /// <summary>Returns the same item with another count.</summary>
        public CargoStack WithCount(int count) => new CargoStack(ItemName, Key, count, MaxStack);
    }

    /// <summary>
    /// A bounded row of cargo slots. Room is checked against the capacity given with each call, because
    /// the host can lower the setting while more is already stored: that cargo stays, nothing is added.
    /// </summary>
    public sealed class CargoHold
    {
        public const int MaxSlots = 256;
        private readonly List<CargoStack> _stacks = new List<CargoStack>();

        public IReadOnlyList<CargoStack> Stacks => _stacks;
        public bool IsEmpty => _stacks.Count == 0;
        public long Units => _stacks.Sum(s => (long)s.Count);

        /// <summary>Returns how many units of an item fit.</summary>
        public int RoomFor(CargoStack cargo, int slots)
        {
            long room = Math.Max(0L, slots - _stacks.Count) * cargo.MaxStack;
            if (_stacks.Count <= slots)
                room += _stacks.Where(s => s.Key == cargo.Key).Sum(s => (long)Math.Max(0, cargo.MaxStack - s.Count));
            return (int)Math.Min(int.MaxValue, room);
        }

        /// <summary>Adds what fits, topping up matching slots first.</summary>
        /// <returns>How many units were added.</returns>
        public int Add(CargoStack cargo, int slots)
        {
            int accepted = Math.Min(cargo.Count, RoomFor(cargo, slots)), left = accepted;
            for (int i = 0; i < _stacks.Count && left > 0; i++)
            {
                if (_stacks[i].Key != cargo.Key)
                    continue;
                int add = Math.Min(left, Math.Max(0, cargo.MaxStack - _stacks[i].Count));
                if (add == 0)
                    continue;
                _stacks[i] = _stacks[i].WithCount(_stacks[i].Count + add);
                left -= add;
            }
            for (; left > 0; left -= Math.Min(left, cargo.MaxStack))
                _stacks.Add(cargo.WithCount(Math.Min(left, cargo.MaxStack)));
            return accepted;
        }

        /// <summary>Removes units from one slot.</summary>
        /// <returns>The removed cargo.</returns>
        public CargoStack Take(int slot, int count)
        {
            if (slot < 0 || slot >= _stacks.Count || count <= 0 || count > _stacks[slot].Count)
                throw new InvalidOperationException("That cargo is no longer there. Refresh first.");
            var taken = _stacks[slot].WithCount(count);
            if (count == _stacks[slot].Count)
                _stacks.RemoveAt(slot);
            else
                _stacks[slot] = _stacks[slot].WithCount(_stacks[slot].Count - count);
            return taken;
        }

        /// <summary>Moves as much as fits into another hold; every unit is in exactly one of the two.</summary>
        /// <returns>How many units moved.</returns>
        public long MoveTo(CargoHold target, int slots)
        {
            if (ReferenceEquals(target, this))
                throw new ArgumentException("A hold cannot move into itself.", nameof(target));
            long moved = 0;
            for (int i = 0; i < _stacks.Count;)
            {
                int before = _stacks[i].Count, added = target.Add(_stacks[i], slots);
                if (added > 0)
                    Take(i, added);
                moved += added;
                if (added < before)
                    i++;
            }
            return moved;
        }

        // Save-restore path; the serializer has already checked the bounds.
        internal void Restore(CargoStack stack) => _stacks.Add(stack);
    }
}
