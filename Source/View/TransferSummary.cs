using System;
using System.Collections.Generic;
using System.Linq;

namespace RefinedStorageControl.View
{
    public sealed class TransferDestination
    {
        public string Label { get; }
        public long Count { get; }
        public TransferDestination(string label, long count) { Label = label; Count = count; }
    }

    // Receipt aggregation only; it owns no inventory and cannot retry a transfer.
    public sealed class TransferSummary
    {
        private readonly Dictionary<int, int> _requests = new Dictionary<int, int>();
        private readonly HashSet<int> _complete = new HashSet<int>();
        private readonly Dictionary<string, long> _routes = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _reasons = new Dictionary<string, int>(StringComparer.Ordinal);
        private long _otherRoutes;
        private int _otherReasons;
        public long Requested { get; private set; }
        public long Moved { get; private set; }
        public long Remaining => Requested - Moved;
        public bool Complete => _requests.Count == _complete.Count;
        public void Add(int id, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            _requests.Add(id, count); Requested += count;
        }
        public bool Finish(int id, int moved, string reason, IEnumerable<TransferDestination> routes = null)
        {
            if (!_requests.TryGetValue(id, out int requested) || _complete.Contains(id)) return false;
            if (moved < 0 || moved > requested) throw new ArgumentOutOfRangeException(nameof(moved));
            var destinations = (routes ?? Enumerable.Empty<TransferDestination>()).ToList();
            if (destinations.Any(r => r == null || string.IsNullOrEmpty(r.Label) || r.Count < 0) || destinations.Sum(r => r.Count) > moved)
                throw new ArgumentException("Destination totals exceed accepted items.", nameof(routes));
            _complete.Add(id); Moved += moved;
            if (!string.IsNullOrEmpty(reason))
            {
                if (_reasons.ContainsKey(reason) || _reasons.Count < 8)
                    _reasons[reason] = (_reasons.TryGetValue(reason, out int n) ? n : 0) + 1;
                else _otherReasons++;
            }
            foreach (var route in destinations)
            {
                if (route.Count <= 0) continue;
                if (_routes.ContainsKey(route.Label) || _routes.Count < 8)
                    _routes[route.Label] = (_routes.TryGetValue(route.Label, out long n) ? n : 0) + route.Count;
                else _otherRoutes += route.Count;
            }
            return true;
        }
        public string Caption(string verb) => verb + " " + Moved + "; unmoved " + Remaining + (Complete ? "" : " (in progress)");
        public string Details(string verb, string routeDirection)
        {
            var lines = new List<string> { verb + " " + Moved + " of " + Requested + " requested items; " + Remaining + " unmoved." };
            foreach (var route in _routes) lines.Add(routeDirection + " " + route.Key + ": " + route.Value);
            if (_otherRoutes > 0) lines.Add(routeDirection + " other destinations: " + _otherRoutes);
            foreach (var reason in _reasons) lines.Add(reason.Key + (reason.Value > 1 ? " (" + reason.Value + " lines)" : ""));
            if (_otherReasons > 0) lines.Add(_otherReasons + " other rejected lines");
            return string.Join("\n", lines);
        }
    }
}
