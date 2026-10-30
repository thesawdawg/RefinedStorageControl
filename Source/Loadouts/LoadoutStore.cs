using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Loadouts
{
    // A reference, never inventory. Name guards against an absent mod's numeric item id being reused.
    public sealed class LoadoutItem : IEquatable<LoadoutItem>
    {
        public const int MaxKeyBytes = 16384;
        public string ItemName { get; }
        public ItemKey Key { get; }
        internal int Size => Key.RawBytes.Length + Encoding.UTF8.GetByteCount(ItemName) + 13;
        public LoadoutItem(string itemName, ItemKey key)
        {
            if (string.IsNullOrEmpty(itemName) || itemName.Length > 256 || itemName.Any(c => char.IsControl(c)
                || char.IsSurrogate(c) || "<>[]{}".IndexOf(c) >= 0) || itemName.Trim() != itemName
                || key.RawBytes == null || key.RawBytes.Length > MaxKeyBytes) throw new ArgumentException("Invalid loadout item reference.");
            ItemName = itemName; Key = key;
        }
        public bool Equals(LoadoutItem other) => other != null && ItemName == other.ItemName && Key == other.Key;
        public override bool Equals(object obj) => Equals(obj as LoadoutItem);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(ItemName) ^ Key.GetHashCode();
    }
    public sealed class LoadoutLine
    {
        public LoadoutItem Item { get; }
        public int Target { get; }
        public LoadoutLine(LoadoutItem item, int target)
        { Item = item ?? throw new ArgumentNullException(nameof(item)); if (target <= 0) throw new ArgumentOutOfRangeException(nameof(target)); Target = target; }
    }
    public sealed class LoadoutProfile
    {
        public Guid Id { get; }
        public string Name { get; }
        public long Revision { get; }
        public IReadOnlyList<LoadoutLine> Lines { get; }
        internal LoadoutProfile(Guid id, string name, long revision, IEnumerable<LoadoutLine> lines)
        { Id = id; Name = name; Revision = revision; Lines = Array.AsReadOnly(lines.ToArray()); }
    }
    public sealed class LoadoutStore
    {
        public const int HardProfilesPerPlayer = 100, HardLinesPerProfile = 200, MaxPlayers = 1024, MaxProfiles = 4096;
        public const int MaxTotalLines = 16384, MaxReferenceBytes = 8 << 20;
        internal sealed class State
        {
            internal Guid Id; internal string Name; internal long Revision;
            internal readonly List<LoadoutLine> Lines = new List<LoadoutLine>();
            internal LoadoutProfile Snapshot() => new LoadoutProfile(Id, Name, Revision, Lines);
        }
        internal readonly Dictionary<string, Dictionary<Guid, State>> Owners = new Dictionary<string, Dictionary<Guid, State>>(StringComparer.Ordinal);
        private int _profiles, _lines, _bytes;
        public Guid WorldId { get; }
        public int MaxPerPlayer { get; }
        public int MaxLines { get; }
        public bool Dirty { get; set; }
        public LoadoutStore(Guid world, int maxPerPlayer = 20, int maxLines = 40)
        {
            if (world == Guid.Empty || maxPerPlayer < 1 || maxPerPlayer > HardProfilesPerPlayer
                || maxLines < 1 || maxLines > HardLinesPerProfile) throw new ArgumentException("Invalid loadout store limits.");
            WorldId = world; MaxPerPlayer = maxPerPlayer; MaxLines = maxLines;
        }
        internal static void Actor(string actor)
        {
            if (string.IsNullOrEmpty(actor) || actor.Length > 256 || actor.Trim() != actor
                || actor.Any(c => char.IsControl(c) || char.IsSurrogate(c))) throw new ArgumentException("Invalid loadout player identity.");
        }
        internal static string Name(string name)
        { if (!DeviceNames.TryNormalize(name, out var normalized)) throw new ArgumentException("Loadout names must be 1-40 characters without markup or controls."); return normalized; }
        public LoadoutProfile[] List(string actor)
        {
            Actor(actor);
            return Owners.TryGetValue(actor, out var profiles) ? profiles.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.Id).Select(p => p.Snapshot()).ToArray() : Array.Empty<LoadoutProfile>();
        }
        public LoadoutProfile Get(string actor, Guid id)
        { Actor(actor); return Owners.TryGetValue(actor, out var p) && p.TryGetValue(id, out var state) ? state.Snapshot() : null; }
        private State Edit(string actor, Guid id, long revision)
        {
            Actor(actor);
            if (!Owners.TryGetValue(actor, out var p) || !p.TryGetValue(id, out var state)) throw new InvalidOperationException("Loadout is unavailable.");
            if (revision != state.Revision) throw new InvalidOperationException("Loadout changed; refresh before editing.");
            return state;
        }
        private void Capacity(string actor, int lines, int bytes)
        {
            if (_profiles >= MaxProfiles || (!Owners.ContainsKey(actor) && Owners.Count >= MaxPlayers)
                || (Owners.TryGetValue(actor, out var p) && p.Count >= MaxPerPlayer)) throw new InvalidOperationException("Loadout profile limit reached.");
            ReferenceCapacity(lines, bytes);
        }
        private void ReferenceCapacity(int lines, int bytes)
        {
            if ((long)_lines + lines > MaxTotalLines || (long)_bytes + bytes > MaxReferenceBytes)
                throw new InvalidOperationException("World loadout reference limit reached.");
        }
        private static void Next(State s)
        { if (s.Revision == long.MaxValue) throw new InvalidOperationException("Loadout revision exhausted."); }
        private void Changed(State s) { s.Revision++; Dirty = true; }
        public LoadoutProfile Create(string actor, string name)
        {
            Actor(actor); name = Name(name); Capacity(actor, 0, 0);
            var s = new State { Id = Guid.NewGuid(), Name = name, Revision = 1 };
            AddLoaded(actor, s); Dirty = true; return s.Snapshot();
        }
        public LoadoutProfile CreateFromLines(string actor, string name, IEnumerable<LoadoutLine> lines)
        {
            Actor(actor); name = Name(name);
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            var copy = lines.Take(HardLinesPerProfile + 1).ToArray();
            if (copy.Length > MaxLines) throw new InvalidOperationException("Captured draft exceeds the current line limit. Remove some lines before saving.");
            if (copy.Any(l => l == null) || copy.Select(l => l.Item).Distinct().Count() != copy.Length)
                throw new ArgumentException("Invalid or duplicate captured references.");
            Capacity(actor, copy.Length, copy.Sum(l => l.Item.Size));
            var s = new State { Id = Guid.NewGuid(), Name = name, Revision = 1 }; s.Lines.AddRange(copy);
            AddLoaded(actor, s); Dirty = true; return s.Snapshot();
        }
        public LoadoutProfile Duplicate(string actor, Guid id, long revision, string name)
        {
            var original = Edit(actor, id, revision); name = Name(name);
            if (original.Lines.Count > MaxLines) throw new InvalidOperationException("Loadout exceeds the current line limit.");
            Capacity(actor, original.Lines.Count, original.Lines.Sum(l => l.Item.Size));
            var s = new State { Id = Guid.NewGuid(), Name = name, Revision = 1 }; s.Lines.AddRange(original.Lines);
            AddLoaded(actor, s); Dirty = true; return s.Snapshot();
        }
        public bool Rename(string actor, Guid id, long revision, string name)
        {
            var s = Edit(actor, id, revision); name = Name(name); if (s.Name == name) return false;
            Next(s); s.Name = name; Changed(s); return true;
        }
        public bool Delete(string actor, Guid id, long revision)
        {
            var s = Edit(actor, id, revision); Owners[actor].Remove(id); if (Owners[actor].Count == 0) Owners.Remove(actor);
            _profiles--; _lines -= s.Lines.Count; _bytes -= s.Lines.Sum(l => l.Item.Size); Dirty = true; return true;
        }
        public bool SetTarget(string actor, Guid id, long revision, LoadoutItem item, int target)
        {
            if (item == null || target < 0) throw new ArgumentException("Invalid loadout target.");
            var s = Edit(actor, id, revision); int i = s.Lines.FindIndex(l => l.Item.Equals(item));
            if ((i < 0 && target == 0) || (i >= 0 && s.Lines[i].Target == target)) return false;
            Next(s);
            if (i < 0)
            {
                if (s.Lines.Count >= MaxLines) throw new InvalidOperationException("Loadout line limit reached.");
                ReferenceCapacity(1, item.Size); s.Lines.Add(new LoadoutLine(item, target)); _lines++; _bytes += item.Size;
            }
            else if (target == 0) { _bytes -= s.Lines[i].Item.Size; _lines--; s.Lines.RemoveAt(i); }
            else s.Lines[i] = new LoadoutLine(item, target);
            Changed(s); return true;
        }
        internal void AddLoaded(string actor, State s)
        {
            Actor(actor);
            if (_profiles >= MaxProfiles || (!Owners.ContainsKey(actor) && Owners.Count >= MaxPlayers)
                || s.Id == Guid.Empty || s.Revision < 1 || s.Lines.Count > HardLinesPerProfile
                || s.Lines.Select(l => l.Item).Distinct().Count() != s.Lines.Count || Name(s.Name) != s.Name)
                throw new ArgumentException("Invalid saved loadout.");
            ReferenceCapacity(s.Lines.Count, s.Lines.Sum(l => l.Item.Size));
            if (!Owners.TryGetValue(actor, out var p)) Owners.Add(actor, p = new Dictionary<Guid, State>());
            if (p.Count >= HardProfilesPerPlayer || p.ContainsKey(s.Id)) throw new ArgumentException("Invalid saved profile identity/count.");
            p.Add(s.Id, s); _profiles++; _lines += s.Lines.Count; _bytes += s.Lines.Sum(l => l.Item.Size);
        }
    }
}
