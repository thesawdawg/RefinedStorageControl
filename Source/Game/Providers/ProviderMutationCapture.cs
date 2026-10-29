using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Providers
{
    internal sealed class ProviderMutationCapture
    {
        private readonly StorageProvider[] _providers;
        private readonly List<Tuple<StorageProvider, string, byte[]>> _before = new List<Tuple<StorageProvider, string, byte[]>>();
        public ProviderMutationCapture(IEnumerable<StorageProvider> providers)
        {
            _providers = providers.Distinct().ToArray();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in _providers.Take(ProviderMutationEvidence.MaxProviders))
                try
                {
                    string identity = Identity(p);
                    if (seen.Add(identity)) _before.Add(Tuple.Create(p, identity, Hash(p)));
                }
                catch (Exception e) { RscLog.Warning("Provider before fingerprint unavailable: " + e.Message); }
        }
        public ProviderMutationEvidence Finish()
        {
            var changes = new List<ProviderMutationEvidence.Change>();
            foreach (var entry in _before)
                try { changes.Add(new ProviderMutationEvidence.Change(entry.Item2, entry.Item3, Hash(entry.Item1))); }
                catch (Exception e) { RscLog.Warning("Provider after fingerprint unavailable: " + e.Message); }
            return new ProviderMutationEvidence(_providers.Length, changes);
        }
        private static string Identity(StorageProvider p)
        {
            if (p is ContainerStorage c) return "container:" + c.Container.SortKey;
            if (p is DiskStorage d) return DigitalProviderFingerprint.Identity(d.Record.Id, d.ConfigNode.Value.Value, d.Slot);
            throw new InvalidOperationException("Unknown provider type.");
        }
        internal static byte[] Hash(StorageProvider p)
        {
            if (p is DiskStorage disk) return DigitalProviderFingerprint.Compute(Identity(p), disk.Record);
            return SnapshotDigest.Compute(w =>
            {
                w.Write(1); w.Write(Identity(p));
                if (p is ContainerStorage c)
                {
                    var grid = c.Grid;
                    if (grid.Length > 4096) throw new InvalidOperationException("Container exceeds the provider fingerprint slot limit.");
                    w.Write(GameManager.Instance.World.GetBlock(c.Container.Position).type);
                    w.Write(grid.Length);
                    using (var native = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                    {
                        native.SetBaseStream(w.BaseStream);
                        for (int i = 0; i < grid.Length; i++)
                        {
                            w.Write(c.Container.SlotLocked(i));
                            var stack = grid[i]; bool empty = GridEndpoint.IsEmpty(stack); w.Write(empty);
                            if (!empty) { w.Write(stack.count); stack.itemValue.Write(native); }
                        }
                        native.Flush();
                    }
                }
                else throw new InvalidOperationException("Unknown provider type.");
            }, ProviderMutationEvidence.SnapshotLimit);
        }
    }
}
