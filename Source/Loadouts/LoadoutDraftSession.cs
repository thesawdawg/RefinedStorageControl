using System;
using System.Collections.Generic;

namespace RefinedStorageControl.Loadouts
{
    // One volatile, private draft per editor session; quantities are targets, never items in custody.
    public sealed class LoadoutDraftSession
    {
        private Guid _world, _window;
        private string _actor;
        private Guid _id;
        private long _revision;
        private List<LoadoutLine> _lines;
        public Guid ReturnProfile { get; private set; }
        public LoadoutProfile Draft => _lines == null ? null : new LoadoutProfile(_id, "Backpack draft", _revision, _lines);
        public void Bind(Guid world, string actor, Guid window)
        {
            LoadoutStore.Actor(actor);
            if (world == Guid.Empty || window == Guid.Empty) throw new ArgumentException("Invalid capture session.");
            if (_world != world || _actor != actor || _window != window)
            { _lines = null; _id = Guid.Empty; _revision = 0; ReturnProfile = Guid.Empty; }
            _world = world; _actor = actor; _window = window;
        }
        public void AssertBound(Guid world, string actor)
        {
            if (_world != world || _actor != actor || _window == Guid.Empty) throw new InvalidOperationException("Capture session changed; reopen the editor.");
        }
        public void Begin(IEnumerable<LoadoutCount> backpack, Guid returnProfile)
        {
            if (_window == Guid.Empty || _lines != null) throw new InvalidOperationException("Save or discard the current draft first.");
            if (backpack == null) throw new InvalidOperationException("Backpack snapshot unavailable. Refresh and capture again.");
            var totals = new Dictionary<LoadoutItem, int>(); var order = new List<LoadoutItem>(); int slots = 0;
            foreach (var count in backpack)
            {
                if (++slots > 4096 || count == null) throw new InvalidOperationException("Unsupported backpack capture size.");
                if (count.Count == 0) continue;
                totals.TryGetValue(count.Item, out int prior);
                if (count.Count > int.MaxValue || prior > int.MaxValue - count.Count) throw new InvalidOperationException("Captured count exceeds the supported target range.");
                if (!totals.ContainsKey(count.Item))
                {
                    if (order.Count >= LoadoutStore.HardLinesPerProfile) throw new InvalidOperationException("Too many supply variants to capture. Select supplies individually.");
                    order.Add(count.Item);
                }
                totals[count.Item] = prior + (int)count.Count;
            }
            if (order.Count == 0) throw new InvalidOperationException("No supported stackable supplies are in the backpack.");
            var lines = new List<LoadoutLine>(); foreach (var item in order) lines.Add(new LoadoutLine(item, totals[item]));
            _lines = lines; _id = Guid.NewGuid(); _revision = 1; ReturnProfile = returnProfile;
        }
        private void Check(Guid id, long revision)
        { if (_lines == null || id != _id || revision != _revision) throw new InvalidOperationException("Capture draft changed; refresh before editing."); }
        public void SetTarget(Guid id, long revision, int index, int target)
        {
            Check(id, revision);
            if (index < 0 || index >= _lines.Count || target < 0) throw new ArgumentException("Invalid captured target.");
            if (target == _lines[index].Target) return;
            if (_revision == long.MaxValue) throw new InvalidOperationException("Capture revision exhausted.");
            if (target == 0) _lines.RemoveAt(index);
            else _lines[index] = new LoadoutLine(_lines[index].Item, target);
            _revision++;
        }
        public LoadoutProfile Confirm(LoadoutStore store, string actor, Guid id, long revision, string name)
        {
            AssertBound(store.WorldId, actor); Check(id, revision);
            var saved = store.CreateFromLines(actor, name, _lines); // Validate all limits before publishing anything.
            _lines = null; _id = Guid.Empty; _revision = 0; ReturnProfile = saved.Id; return saved;
        }
        public void Discard(Guid id, long revision)
        { Check(id, revision); _lines = null; _id = Guid.Empty; _revision = 0; }
    }
}
