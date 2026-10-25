using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.View
{
    // Session-only public device identities. Never cache names, stock or ACLs.
    public sealed class NetworkHistory
    {
        public const int Limit = 512;
        private readonly Dictionary<NodeId, NodeKind> _seen = new Dictionary<NodeId, NodeKind>();
        private readonly HashSet<NodeId> _missing = new HashSet<NodeId>();
        public bool Truncated { get; private set; }
        public int Count => _seen.Count;
        public IEnumerable<KeyValuePair<NodeId, NodeKind>> Missing =>
            _seen.Where(p => _missing.Contains(p.Key)).OrderBy(p => p.Key);

        public void Observe(IEnumerable<KeyValuePair<NodeId, NodeKind>> current, bool complete)
        {
            var present = new HashSet<NodeId>();
            foreach (var item in current)
            {
                present.Add(item.Key);
                _missing.Remove(item.Key);
                if (_seen.ContainsKey(item.Key) || _seen.Count < Limit) _seen[item.Key] = item.Value;
                else Truncated = true;
            }
            if (complete)
                foreach (var id in _seen.Keys)
                    if (!present.Contains(id)) _missing.Add(id);
        }
    }
}
