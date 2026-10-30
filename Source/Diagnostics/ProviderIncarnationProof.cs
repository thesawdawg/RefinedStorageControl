using System;
using System.Collections.Generic;

namespace RefinedStorageControl.Diagnostics
{
    public sealed class ProviderIncarnationProof<T> where T : class
    {
        private readonly Dictionary<string, WeakReference<T>> _instances = new Dictionary<string, WeakReference<T>>(StringComparer.Ordinal);
        public ProviderIncarnationProof(IReadOnlyDictionary<string, T> instances)
        {
            if (instances == null || instances.Count > ProviderMutationEvidence.MaxProviders) throw new ArgumentException("Invalid provider admission footprint.");
            foreach (var p in instances)
            { if (p.Value == null) throw new ArgumentException("Missing admitted provider."); _instances.Add(p.Key, new WeakReference<T>(p.Value)); }
        }
        public bool Matches(string identity, T current) => current != null && _instances.TryGetValue(identity, out var original)
            && original.TryGetTarget(out var value) && ReferenceEquals(value, current);
    }
}
