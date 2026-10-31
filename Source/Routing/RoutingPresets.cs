using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Routing
{
    // Only the existing deposit routing fields; no label, ACL, ownership or inventory.
    public sealed class RoutingRule : IEquatable<RoutingRule>
    {
        public const int MaxNames = 4096, MaxBytes = 48 * 1024;
        private readonly string[] _names;
        public int Priority { get; }
        public FilterMode Mode { get; }
        public IReadOnlyList<string> Names { get; }
        internal int Bytes { get; }
        public RoutingRule(int priority, FilterMode mode, IEnumerable<string> names)
        {
            if (priority < ProviderRouting.MinPriority || priority > ProviderRouting.MaxPriority || !Enum.IsDefined(typeof(FilterMode), mode))
                throw new ArgumentException("Invalid routing rule.");
            _names = (names ?? Array.Empty<string>()).Take(MaxNames + 1).ToArray();
            if (_names.Length > MaxNames || _names.Any(n => string.IsNullOrEmpty(n) || n.Length > 256 || n.Trim() != n
                || n.Any(c => char.IsControl(c) || char.IsSurrogate(c) || "<>[]{}".IndexOf(c) >= 0))
                || _names.Distinct(StringComparer.Ordinal).Count() != _names.Length)
                throw new ArgumentException("Invalid explicit filter selections.");
            Bytes = 16 + _names.Sum(n => Encoding.UTF8.GetByteCount(n) + 5);
            if (Bytes > MaxBytes) throw new ArgumentException("Routing rule exceeds the snapshot byte limit; nothing was truncated.");
            Array.Sort(_names, StringComparer.Ordinal); Names = Array.AsReadOnly(_names); Priority = priority; Mode = mode;
        }
        public static RoutingRule Capture(NodeConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            return new RoutingRule(config.Priority, config.Filter.Mode, config.Filter.Names);
        }
        public static RoutingRule Overflow => new RoutingRule(100, FilterMode.None, null);
        public NodeConfig WithLabel(string label) => new NodeConfig(Priority, new ItemFilter(Mode, _names), label);
        public bool Equals(RoutingRule other) => other != null && Priority == other.Priority && Mode == other.Mode && _names.SequenceEqual(other._names);
        public override bool Equals(object obj) => Equals(obj as RoutingRule);
        public override int GetHashCode()
        { unchecked { int h = Priority * 397 ^ (int)Mode; foreach (var n in _names) h = h * 397 ^ StringComparer.Ordinal.GetHashCode(n); return h; } }
    }
    public sealed class RoutingPreset
    {
        public Guid Id { get; }
        public string Name { get; }
        public long Revision { get; }
        public RoutingRule Rule { get; }
        internal RoutingPreset(Guid id, string name, long revision, RoutingRule rule)
        { Id = id; Name = name; Revision = revision; Rule = rule; }
    }
    public sealed class RoutingPresetStore
    {
        public const int MaxPerPlayer = 20, MaxPlayers = 1024, MaxPresets = 4096, MaxBytes = 8 << 20;
        private readonly Dictionary<string, Dictionary<Guid, RoutingPreset>> _owners = new Dictionary<string, Dictionary<Guid, RoutingPreset>>(StringComparer.Ordinal);
        public Guid World { get; }
        public bool Dirty { get; set; }
        private int _count, _bytes;
        public RoutingPresetStore(Guid world)
        { if (world == Guid.Empty) throw new ArgumentException("Missing preset world."); World = world; }
        internal static void Actor(string actor)
        {
            if (string.IsNullOrEmpty(actor) || actor.Length > 256 || actor.Trim() != actor || actor.Any(c => char.IsControl(c) || char.IsSurrogate(c)))
                throw new ArgumentException("Invalid preset owner.");
        }
        private static string Name(string name)
        { if (!DeviceNames.TryNormalize(name, out var normalized)) throw new ArgumentException("Preset names must be 1-40 characters without markup."); return normalized; }
        public RoutingPreset[] List(string actor)
        {
            Actor(actor); return _owners.TryGetValue(actor, out var rows) ? rows.Values.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.Id).ToArray() : Array.Empty<RoutingPreset>();
        }
        public RoutingPreset Get(string actor, Guid id)
        { Actor(actor); return _owners.TryGetValue(actor, out var rows) && rows.TryGetValue(id, out var p) ? p : null; }
        private static int Size(string actor, RoutingPreset p) => p.Rule.Bytes + Encoding.UTF8.GetByteCount(actor) + Encoding.UTF8.GetByteCount(p.Name) + 40;
        internal IEnumerable<KeyValuePair<string, RoutingPreset>> Entries => _owners.OrderBy(p => p.Key, StringComparer.Ordinal)
            .SelectMany(owner => owner.Value.Values.OrderBy(p => p.Id).Select(p => new KeyValuePair<string, RoutingPreset>(owner.Key, p)));
        internal void AddLoaded(string actor, Guid id, long revision, string name, RoutingRule rule)
        {
            Actor(actor);
            if (id == Guid.Empty || revision < 1 || rule == null || Name(name) != name) throw new ArgumentException("Invalid preset record.");
            var p = new RoutingPreset(id, name, revision, rule); int size = Size(actor, p);
            bool exists = _owners.TryGetValue(actor, out var rows);
            if ((!exists && _owners.Count >= MaxPlayers) || (exists && (rows.Count >= MaxPerPlayer || rows.ContainsKey(id)))
                || _count >= MaxPresets || size > MaxBytes - _bytes) throw new InvalidOperationException("Preset quota or identity conflict.");
            if (!exists) _owners.Add(actor, rows = new Dictionary<Guid, RoutingPreset>());
            rows.Add(id, p); _count++; _bytes += size;
        }
        public RoutingPreset Create(string actor, string name, RoutingRule rule)
        {
            name = Name(name); var id = Guid.NewGuid(); AddLoaded(actor, id, 1, name, rule); Dirty = true; return Get(actor, id);
        }
        public RoutingPreset Replace(string actor, Guid id, long revision, string name, RoutingRule rule)
        {
            var old = Get(actor, id);
            if (old == null || old.Revision != revision || revision == long.MaxValue) throw new InvalidOperationException("Preset changed; refresh before editing.");
            if (rule == null) throw new ArgumentNullException(nameof(rule));
            var p = new RoutingPreset(id, Name(name), revision + 1, rule); int delta = Size(actor, p) - Size(actor, old);
            if (delta > MaxBytes - _bytes) throw new InvalidOperationException("Preset byte quota exceeded.");
            _owners[actor][id] = p; _bytes += delta; Dirty = true; return p;
        }
        public void Delete(string actor, Guid id, long revision)
        {
            var p = Get(actor, id);
            if (p == null || p.Revision != revision) throw new InvalidOperationException("Preset changed; refresh before deleting.");
            _owners[actor].Remove(id); if (_owners[actor].Count == 0) _owners.Remove(actor);
            _count--; _bytes -= Size(actor, p); Dirty = true;
        }
    }
    public sealed class RoutingChangePreview
    {
        public Guid World { get; }
        public string Actor { get; }
        public long Target { get; }
        public RoutingRule Before { get; }
        public RoutingRule After { get; }
        public bool Consumed { get; private set; }
        public RoutingChangePreview(Guid world, string actor, long target, NodeConfig current, RoutingRule desired)
        {
            RoutingPresetStore.Actor(actor); if (world == Guid.Empty || desired == null) throw new ArgumentException("Invalid routing preview.");
            World = world; Actor = actor; Target = target; Before = RoutingRule.Capture(current); After = desired;
        }
        // Trusted adapters supply fresh reads and Configure/native authority for this exact target.
        public void Apply(Guid world, string actor, long target, Func<bool> authorized, Func<NodeConfig> readCurrent, Action<NodeConfig> publish)
        {
            if (Consumed || world != World || actor != Actor || target != Target) throw new InvalidOperationException("Routing preview expired; review again.");
            if (authorized == null || readCurrent == null || publish == null) throw new ArgumentNullException();
            if (!authorized()) throw new InvalidOperationException("Configure/native authority denied; target unchanged.");
            var current = readCurrent();
            if (!Before.Equals(RoutingRule.Capture(current))) throw new InvalidOperationException("Target settings changed; review the new before/after values.");
            var result = After.WithLabel(current.Label);
            Consumed = true; // A failed publisher must not permit blind replay.
            publish(result);
        }
    }
}
