using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>When a group is on. Saved as a number, so only append.</summary>
    public enum GroupMode : byte { Hand, Night, Day }

    /// <summary>Devices that a Power Panel switches together. A device is in one group at most, so that no two disagree.</summary>
    public sealed class PowerGroup
    {
        internal readonly Dictionary<long, string> Parts = new Dictionary<long, string>();

        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public GroupMode Mode { get; internal set; }
        /// <summary>The panel that shows the group while it has no devices.</summary>
        public long Home { get; internal set; }
        /// <summary>For which part of the day it was switched last: true for the night. Null has it switched at once.</summary>
        public bool? Done { get; internal set; }
        /// <summary>Positions of its devices. One that was destroyed stays, and counts again when it is rebuilt.</summary>
        public IReadOnlyCollection<long> Members => Parts.Keys;

        /// <summary>Whether its devices should be on in this part of the day. Only for a group that is not switched by hand.</summary>
        public bool WantsOn(bool night) => night == (Mode == GroupMode.Night);
    }

    /// <summary>
    /// What the Power Panels of a world keep: the groups, and the devices that are off although the game has no switch for them.
    /// </summary>
    public sealed class PanelBoard
    {
        public const int MaxGroups = 64, MaxNameLength = 20, MaxMembers = 300;
        private const int Version = 1, MaxBlockBytes = 512, MaxMarks = 100000;

        private readonly List<PowerGroup> _groups = new List<PowerGroup>();
        private readonly Dictionary<long, bool> _waiting = new Dictionary<long, bool>();
        private int _lastId;
        private bool _changed;

        /// <summary>Whether there is something to save.</summary>
        public bool Dirty
        {
            get => _changed || Off.Dirty;
            set => _changed = Off.Dirty = value;
        }
        /// <summary>Devices that are held off, each by a panel. Without that panel, a device comes back on.</summary>
        public HoldList Off { get; private set; } = new HoldList();
        public IReadOnlyList<PowerGroup> Groups => _groups;
        /// <summary>Whether any device is held off, which is asked for every block whenever power is handed out.</summary>
        public bool AnyOff => Off.Count > 0;
        /// <summary>Switch blocks that were set while their area was not loaded, with what their lever must still show.</summary>
        public IReadOnlyDictionary<long, bool> Waiting => _waiting;

        /// <summary>Returns a group, or null.</summary>
        public PowerGroup Get(int id) => _groups.FirstOrDefault(g => g.Id == id);

        /// <summary>Returns the group of a device, or null.</summary>
        public PowerGroup GroupOf(long device) => _groups.FirstOrDefault(g => g.Parts.ContainsKey(device));

        /// <summary>Adds an empty group.</summary>
        /// <param name="name">Its name, which no other group may have.</param>
        /// <param name="home">The panel where it was made.</param>
        /// <exception cref="InvalidOperationException">The name cannot be used, or there are too many groups.</exception>
        public PowerGroup Create(string name, long home)
        {
            name = Checked(name, null);
            if (_groups.Count >= MaxGroups)
                throw new InvalidOperationException("There are already " + MaxGroups + " groups.");
            var group = new PowerGroup { Id = ++_lastId, Name = name, Home = home };
            _groups.Add(group);
            _changed = true;
            return group;
        }

        /// <summary>Gives a group another name.</summary>
        /// <exception cref="InvalidOperationException">The name cannot be used.</exception>
        public void Rename(PowerGroup group, string name)
        {
            group.Name = Checked(name, group);
            _changed = true;
        }

        private string Checked(string name, PowerGroup own)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0)
                throw new InvalidOperationException("Type a name for the group first.");
            if (name.Length > MaxNameLength || name.Any(char.IsControl))
                throw new InvalidOperationException("A group name can have " + MaxNameLength + " letters at most.");
            if (_groups.Any(g => g != own && string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("There is already a group called " + name + ".");
            return name;
        }

        /// <summary>Removes a group. Its devices stay as they are.</summary>
        public void Delete(PowerGroup group) => _changed |= _groups.Remove(group);

        /// <summary>Chooses when a group is on.</summary>
        public void SetMode(PowerGroup group, GroupMode mode)
        {
            group.Mode = mode;
            group.Done = null;
            _changed = true;
        }

        /// <summary>Notes that a group was switched for a part of the day, so that a player can still switch it by hand until the next.</summary>
        public void SetDone(PowerGroup group, bool night)
        {
            group.Done = night;
            _changed = true;
        }

        /// <summary>Has another panel show a group while it is empty.</summary>
        public void SetHome(PowerGroup group, long panel)
        {
            group.Home = panel;
            _changed = true;
        }

        /// <summary>Puts a device in a group and takes it out of its old one.</summary>
        /// <param name="device">Its position.</param>
        /// <param name="block">Internal name of its block.</param>
        /// <param name="group">The new group, or null for none.</param>
        /// <exception cref="InvalidOperationException">The group is full.</exception>
        public void Put(long device, string block, PowerGroup group)
        {
            if (group != null && !group.Parts.ContainsKey(device) && group.Parts.Count >= MaxMembers)
                throw new InvalidOperationException("A group can have " + MaxMembers + " devices at most.");
            foreach (var other in _groups)
                other.Parts.Remove(device);
            if (group != null)
                group.Parts[device] = block;
            _changed = true;
        }

        /// <summary>Remembers what the lever of a switch must show once its area is loaded.</summary>
        public void Await(long device, bool on)
        {
            _waiting[device] = on;
            _changed = true;
        }

        /// <summary>Forgets a switch that shows the right thing or is gone.</summary>
        public void Settled(long device) => _changed |= _waiting.Remove(device);

        /// <summary>Drops what no longer fits the world.</summary>
        /// <param name="blockAt">Returns the name of the powered block at a position, or null if there is none.</param>
        /// <param name="panelGone">Whether there is certainly no panel at a position.</param>
        /// <param name="lost">Whether a panel, the first position, certainly no longer reaches a device that could have power, the second.</param>
        /// <param name="heir">Returns another panel that reaches a device, or null.</param>
        /// <returns>Devices that get power again.</returns>
        public long[] Tidy(Func<long, string> blockAt, Func<long, bool> panelGone, Func<long, long, bool> lost, Func<long, long?> heir)
        {
            foreach (var group in _groups)
                foreach (long device in group.Parts.Keys.Where(d => Replaced(blockAt(d), group.Parts[d])).ToArray())
                    _changed |= group.Parts.Remove(device);
            _changed |= _groups.RemoveAll(g => g.Parts.Count == 0 && panelGone(g.Home)) > 0;
            return Off.Tidy(blockAt, device => false, (panel, device) => panelGone(panel) || lost(panel, device), heir);
        }

        private static bool Replaced(string now, string before) => now != null && now != before;

        /// <summary>Writes everything to a save file.</summary>
        public void Write(BinaryWriter w)
        {
            w.Write(Version);
            w.Write(_lastId);
            w.Write(_groups.Count);
            foreach (var group in _groups)
            {
                w.Write(group.Id); w.Write(group.Name); w.Write((byte)group.Mode); w.Write(group.Home);
                w.Write((byte)(group.Done.HasValue ? group.Done.Value ? 2 : 1 : 0));
                w.Write(group.Parts.Count);
                foreach (var part in group.Parts) { w.Write(part.Key); w.Write(part.Value); }
            }
            Off.Write(w);
            w.Write(_waiting.Count);
            foreach (var pair in _waiting) { w.Write(pair.Key); w.Write(pair.Value); }
        }

        /// <summary>Reads what <see cref="Write"/> wrote.</summary>
        /// <exception cref="InvalidDataException">The file is damaged or from a newer version.</exception>
        public static PanelBoard Read(BinaryReader r)
        {
            if (r.ReadInt32() != Version)
                throw new InvalidDataException("Unknown version of the power panel file.");
            var board = new PanelBoard { _lastId = r.ReadInt32() };
            int groups = SupplyWire.Count(r, MaxGroups);
            for (int i = 0; i < groups; i++)
            {
                var group = new PowerGroup { Id = r.ReadInt32(), Name = SupplyWire.Text(r, MaxNameLength * 4), Mode = ReadMode(r), Home = r.ReadInt64() };
                byte done = r.ReadByte();
                group.Done = done == 0 ? (bool?)null : done == 2;
                int parts = SupplyWire.Count(r, MaxMembers);
                for (int p = 0; p < parts; p++)
                    group.Parts[r.ReadInt64()] = SupplyWire.Text(r, MaxBlockBytes);
                board._groups.Add(group);
            }
            board.Off = HoldList.Read(r);
            int waiting = SupplyWire.Count(r, MaxMarks);
            for (int i = 0; i < waiting; i++)
                board._waiting[r.ReadInt64()] = r.ReadBoolean();
            return board;
        }

        internal static GroupMode ReadMode(BinaryReader r)
        {
            byte mode = r.ReadByte();
            return Enum.IsDefined(typeof(GroupMode), mode) ? (GroupMode)mode : throw new InvalidDataException("Unknown group mode.");
        }
    }
}
