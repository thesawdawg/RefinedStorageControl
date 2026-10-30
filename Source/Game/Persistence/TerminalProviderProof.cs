using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class TerminalProviderProof
    {
        public static bool TryRead(string user, ProviderMutationEvidence footprint, Func<byte[]> diskSnapshot,
            ProviderIncarnationProof<TileEntityComposite> requiredInstances, out byte[] digest, out Dictionary<string, TileEntityComposite> instances)
        {
            digest = null; instances = new Dictionary<string, TileEntityComposite>(StringComparer.Ordinal);
            if (!footprint.Complete || !PlatformUserIdentifierAbs.TryFromCombinedString(user, out var actor)) return false;
            try
            {
                var physical = footprint.Changes.Where(c => PrimaryRegionChunk.TryProvider(c.Identity, out _, out _)).ToArray();
                var resolved = new Dictionary<string, ContainerProvider>();
                foreach (var c in footprint.Changes)
                {
                    if (DigitalProviderFingerprint.TryIdentity(c.Identity, out _, out _, out _))
                    { if (!DigitalProviderFingerprint.Matches(DiskFile.Store, c)) return false; continue; }
                    long key = long.Parse(c.Identity.Substring(10), System.Globalization.CultureInfo.InvariantCulture);
                    PositionKey.Unpack(key, out int x, out int y, out int z);
                    if (!ContainerProvider.TryResolve(GameManager.Instance.World, new Vector3i(x, y, z), out var provider, out _)
                        || provider.SortKey != key || provider.InUse || !provider.CanAccess(actor)
                        || (requiredInstances != null && !requiredInstances.Matches(c.Identity, provider.Te))
                        || !ProviderMutationCapture.Hash(new ContainerStorage(provider, new NodeId(0))).SequenceEqual(c.After)) return false;
                    instances[c.Identity] = provider.Te; resolved[c.Identity] = provider;
                }
                var chunks = PhysicalChunkCheckpoint.Chunks(footprint); var hashes = new List<PrimaryRegionChunk>();
                foreach (var chunk in chunks)
                {
                    var selected = physical.Where(c => { PrimaryRegionChunk.TryProvider(c.Identity, out int x, out int z); return x == chunk.Item1 && z == chunk.Item2; }).ToArray();
                    var targets = selected.Select(c => new CompositeStorageReader.Target(c.Identity, resolved[c.Identity].Storage.FeatureData.NameHash)).ToArray();
                    Dictionary<string, byte[]> saved = null;
                    string path = Path.Combine(GameIO.GetSaveGameDir(), "Region", PrimaryRegionChunk.FileName(chunk.Item1, chunk.Item2));
                    using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                        hashes.Add(PrimaryRegionChunk.Read(file, chunk.Item1, chunk.Item2, body => saved = CompositeStorageReader.Read(body,
                            chunk.Item1, chunk.Item2, targets, SkipItem, r => SavedEntityRecord.Skip(r, PhysicalChunkCheckpointFile.ClassifyEntity, SkipItem))));
                    if (saved == null || selected.Any(c => !saved.TryGetValue(c.Identity, out var hash) || !hash.SequenceEqual(c.After))) return false;
                }
                byte[] digital = null;
                if (footprint.Changes.Any(c => DigitalProviderFingerprint.TryIdentity(c.Identity, out _, out _, out _)))
                { digital = diskSnapshot(); if (digital == null) return false; }
                digest = SnapshotDigest.Compute(w =>
                {
                    w.Write(1); w.Write(DiskFile.Store.WorldId.ToByteArray()); w.Write(digital != null); if (digital != null) w.Write(digital);
                    w.Write(hashes.Count); foreach (var h in hashes.OrderBy(h => h.X).ThenBy(h => h.Z)) { w.Write(h.X); w.Write(h.Z); w.Write(h.Hash); }
                }, 4096);
                return true;
            }
            catch (Exception e) { RscLog.Warning("Terminal provider persistence remains unproven: " + e.Message); return false; }
        }
        private static void SkipItem(BinaryReader r) => CompositeStorageReader.SkipItem(r, type =>
        {
            if (type <= 0 || type >= ItemClass.list.Length || ItemClass.list[type] == null) throw new InvalidDataException("Unknown item in terminal footprint.");
            return ItemClass.list[type] is ItemClassModifier;
        });
    }
}
