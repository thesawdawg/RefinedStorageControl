using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Stock
{
    public sealed class StockTargetSet
    {
        public Guid World { get; }
        public string Actor { get; }
        public Guid Controller { get; }
        public long Revision { get; }
        public IReadOnlyList<LoadoutLine> Lines { get; }
        internal StockTargetSet(Guid world, string actor, Guid controller, long revision, IEnumerable<LoadoutLine> lines)
        { World = world; Actor = actor; Controller = controller; Revision = revision; Lines = Array.AsReadOnly(lines.ToArray()); }
    }
    // Personal plans only. The native adapter must supply a durable controller identity, not a coordinate alias.
    public sealed class StockTargetStore
    {
        public const int MaxPerPlayer = 64, MaxLines = 64, MaxPlayers = 1024, MaxSets = 4096, MaxTargets = 16384, MaxBytes = 8 << 20;
        private sealed class State { internal long Revision; internal readonly List<LoadoutLine> Lines = new List<LoadoutLine>(); }
        private readonly Dictionary<string, Dictionary<Guid, State>> _owners = new Dictionary<string, Dictionary<Guid, State>>(StringComparer.Ordinal);
        private int _sets, _lines, _bytes;
        public Guid World { get; }
        public bool Dirty { get; set; }
        public StockTargetStore(Guid world)
        { if (world == Guid.Empty) throw new ArgumentException("Missing stock world."); World = world; }
        private static void Scope(string actor, Guid controller)
        {
            if (string.IsNullOrEmpty(actor) || actor.Length > 256 || actor.Trim() != actor || actor.Any(c => char.IsControl(c) || char.IsSurrogate(c)) || controller == Guid.Empty)
                throw new ArgumentException("Invalid stock target scope.");
        }
        public StockTargetSet Get(string actor, Guid controller)
        {
            Scope(actor, controller);
            var s = _owners.TryGetValue(actor, out var scopes) && scopes.TryGetValue(controller, out var state) ? state : null;
            return new StockTargetSet(World, actor, controller, s?.Revision ?? 0, s?.Lines ?? Enumerable.Empty<LoadoutLine>());
        }
        internal IEnumerable<StockTargetSet> Entries => _owners.OrderBy(o => o.Key, StringComparer.Ordinal)
            .SelectMany(o => o.Value.OrderBy(s => s.Key).Select(s => new StockTargetSet(World, o.Key, s.Key, s.Value.Revision, s.Value.Lines)));
        internal void AddLoaded(string actor, Guid controller, long revision, IEnumerable<LoadoutLine> lines)
        {
            Scope(actor, controller);
            if (revision < 1 || lines == null) throw new ArgumentException("Invalid persisted target scope.");
            var rows = lines.Take(MaxLines + 1).ToArray();
            if (rows.Length > MaxLines || rows.Any(l => l == null || l.Item.Key.ToArray().Length == 0) || rows.Select(l => l.Item).Distinct().Count() != rows.Length)
                throw new ArgumentException("Invalid persisted target lines.");
            _owners.TryGetValue(actor, out var scopes);
            int size = Encoding.UTF8.GetByteCount(actor) + 48 + rows.Sum(l => l.Item.Size);
            if ((scopes == null && _owners.Count >= MaxPlayers) || (scopes?.Count ?? 0) >= MaxPerPlayer || scopes?.ContainsKey(controller) == true
                || _sets >= MaxSets || rows.Length > MaxTargets - _lines || size > MaxBytes - _bytes)
                throw new InvalidOperationException("Target quota or scope identity conflict.");
            if (scopes == null) _owners.Add(actor, scopes = new Dictionary<Guid, State>());
            var state = new State { Revision = revision }; state.Lines.AddRange(rows); scopes.Add(controller, state);
            _sets++; _lines += rows.Length; _bytes += size;
        }
        public StockTargetSet Set(string actor, Guid controller, long revision, LoadoutItem item, int target)
        {
            Scope(actor, controller);
            if (item == null || item.Key.ToArray().Length == 0 || target < 0 || revision < 0) throw new ArgumentException("Invalid stock target.");
            _owners.TryGetValue(actor, out var scopes); State s = null; scopes?.TryGetValue(controller, out s);
            if ((s?.Revision ?? 0) != revision || revision == long.MaxValue) throw new InvalidOperationException("Stock targets changed; refresh first.");
            int index = s?.Lines.FindIndex(l => l.Item.Equals(item)) ?? -1;
            if (target == 0 && index < 0 || index >= 0 && s.Lines[index].Target == target) return Get(actor, controller);
            int lineDelta = target == 0 ? -1 : index < 0 ? 1 : 0;
            int byteDelta = lineDelta * item.Size + (s == null ? Encoding.UTF8.GetByteCount(actor) + 48 : 0);
            if (s == null && ((_owners.Count >= MaxPlayers && scopes == null) || (scopes?.Count ?? 0) >= MaxPerPlayer || _sets >= MaxSets)
                || (s?.Lines.Count ?? 0) + lineDelta > MaxLines || _lines + lineDelta > MaxTargets || byteDelta > MaxBytes - _bytes)
                throw new InvalidOperationException("Stock target quota exceeded; nothing was changed.");
            if (s == null)
            {
                if (scopes == null) _owners.Add(actor, scopes = new Dictionary<Guid, State>());
                scopes.Add(controller, s = new State()); _sets++;
            }
            if (target == 0) s.Lines.RemoveAt(index);
            else if (index >= 0) s.Lines[index] = new LoadoutLine(item, target);
            else s.Lines.Add(new LoadoutLine(item, target));
            s.Revision++; _lines += lineDelta; _bytes += byteDelta; Dirty = true;
            // Empty scopes retain their revision so an old revision-zero create can never replay.
            return Get(actor, controller);
        }
    }
}
