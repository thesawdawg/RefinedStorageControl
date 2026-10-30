using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class PhysicalChunkCheckpointFile
    {
        private static FileStream _stream;
        private static PhysicalChunkCheckpoint _checkpoints;
        private static Guid _world;
        private static readonly Dictionary<string, double> LastRequest = new Dictionary<string, double>();
        public static void Load()
        {
            Close(); _world = TransferRecoveryFile.WorldId;
            if (!ConnectionManager.Instance.IsServer || !TransferRecoveryFile.Ready || _world == Guid.Empty) return;
            try
            {
                string path = RscSaveFile.PathFor("physical-chunks.dat"); bool exists = File.Exists(path);
                _stream = RecoveryLogFiles.Open(path, _world, (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, RecoveryMaintenance.Force);
                if (exists && _stream.Length == 0) throw new InvalidDataException("Existing physical checkpoint file is empty.");
                _checkpoints = new PhysicalChunkCheckpoint(new TransferRecoveryLog(_stream, _world,
                    (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, () => _stream.Flush(true)));
            }
            catch (Exception e) { Fail(e); DisposeStream(); }
        }
        public static void Request(ClientInfo sender, Guid world, Guid epoch, long id, string operation)
        {
            if (_checkpoints == null || sender?.InternalId == null || world != _world || !TransferRecoveryFile.Ready) return;
            string user = sender.InternalId.CombinedString; double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
            if (LastRequest.TryGetValue(user, out double last) && now - last < 2) return;
            if (!LastRequest.ContainsKey(user) && LastRequest.Count >= 128) return;
            LastRequest[user] = now;
            Tuple<int, int>[] chunks;
            try
            {
                if (!_checkpoints.Request(user, epoch, id, operation, TransferRecoveryFile.Cursor(user, epoch)) || _checkpoints.Observed(user, epoch, id)) return;
                chunks = _checkpoints.Pending(user, epoch, id);
            }
            catch (Exception e) { Fail(e); return; }
            var observations = new List<PrimaryRegionChunk>();
            var primaryContents = new Dictionary<string, byte[]>(); var liveContents = new Dictionary<string, byte[]>();
            var changes = ProviderMutationEvidence.FromOutcome(TransferRecoveryFile.Cursor(user, epoch)).Changes;
            try
            {
                // Direct primary save only. Never use native RegionFile.Get (can create files), world cache, or Chunk.load.
                string dir = Path.Combine(GameIO.GetSaveGameDir(), "Region");
                foreach (var c in chunks)
                {
                    string path = Path.Combine(dir, PrimaryRegionChunk.FileName(c.Item1, c.Item2));
                    var targets = new List<CompositeStorageReader.Target>();
                    foreach (var change in changes)
                    {
                        if (!PrimaryRegionChunk.TryProvider(change.Identity, out int x, out int z) || x != c.Item1 || z != c.Item2) continue;
                        long key = long.Parse(change.Identity.Substring(10), System.Globalization.CultureInfo.InvariantCulture);
                        PositionKey.Unpack(key, out int bx, out int by, out int bz);
                        try
                        {
                            if (!ContainerProvider.TryResolve(GameManager.Instance.World, new Vector3i(bx, by, bz), out var provider, out _)
                                || provider.SortKey != key || !provider.CanAccess(sender.InternalId) || provider.InUse) continue;
                            liveContents[change.Identity] = ProviderMutationCapture.Hash(new ContainerStorage(provider, new NodeId(0)));
                            targets.Add(new CompositeStorageReader.Target(change.Identity, provider.Storage.FeatureData.NameHash));
                        }
                        catch (Exception e) { RscLog.Warning("Live physical fingerprint uncertain: " + e.Message); }
                    }
                    using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                        observations.Add(PrimaryRegionChunk.Read(file, c.Item1, c.Item2, body =>
                        {
                            if (targets.Count == 0) return;
                            try
                            {
                                var decoded = CompositeStorageReader.Read(body, c.Item1, c.Item2, targets.ToArray(),
                                    r => CompositeStorageReader.SkipItem(r, type =>
                                    {
                                        if (type <= 0 || type >= ItemClass.list.Length || ItemClass.list[type] == null)
                                            throw new InvalidDataException("Unknown saved item type.");
                                        return ItemClass.list[type] is ItemClassModifier;
                                    }), r => SavedEntityRecord.Skip(r, ClassifyEntity, item => CompositeStorageReader.SkipItem(item, type =>
                                    {
                                        if (type <= 0 || type >= ItemClass.list.Length || ItemClass.list[type] == null)
                                            throw new InvalidDataException("Unknown saved entity item type.");
                                        return ItemClass.list[type] is ItemClassModifier;
                                    })));
                                foreach (var entry in decoded) primaryContents.Add(entry.Key, entry.Value);
                            }
                            catch (Exception e) { RscLog.Warning("Saved container decoder unavailable for this chunk; envelope only: " + e.Message); }
                        }));
                }
            }
            catch (Exception e) { RscLog.Warning("Physical primary chunk read uncertain; no provider changed: " + e.Message); return; }
            try
            {
                if (_checkpoints.Observe(user, epoch, id, TransferRecoveryFile.Cursor(user, epoch), observations, primaryContents, liveContents))
                    RscLog.Out("Primary chunk envelopes recorded " + epoch.ToString("N") + "/" + id + "; " + _checkpoints.Describe(user, epoch, id));
            }
            catch (Exception e) { Fail(e); }
        }
        internal static SavedEntityKind ClassifyEntity(int type)
        {
            if (type == EntityClass.playerMaleClass || type == EntityClass.playerFemaleClass || !EntityClass.list.ContainsKey(type)) return SavedEntityKind.Unknown;
            if (type == EntityClass.itemClass) return SavedEntityKind.Item;
            if (type == EntityClass.fallingBlockClass) return SavedEntityKind.FallingBlock;
            if (type == EntityClass.fallingBlocksClass) return SavedEntityKind.FallingBlocks;
            if (type == EntityClass.fallingTreeClass) return SavedEntityKind.FallingTree;
            if (type == EntityClass.junkDroneClass) return SavedEntityKind.Drone;
            return SavedEntityKind.Generic;
        }
        public static string Describe(string user, Guid epoch, long id) => _checkpoints == null
            ? "Physical chunk evidence unavailable; contents unverified." : _checkpoints.Describe(user, epoch, id);
        private static void Fail(Exception e)
        { _checkpoints = null; RscLog.Warning("Physical readback unavailable; preserve physical-chunks.dat. " + e.Message); }
        public static void Close()
        { _checkpoints = null; _world = Guid.Empty; LastRequest.Clear(); DisposeStream(); }
        private static void DisposeStream()
        { var stream = _stream; _stream = null; try { stream?.Dispose(); } catch (Exception e) { RscLog.Warning("Physical checkpoint close failed: " + e.Message); } }
    }
}
