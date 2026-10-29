using System;
using System.Collections.Generic;
using System.IO;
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
                _stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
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
            try
            {
                // Direct primary save only. Never use native RegionFile.Get (can create files), world cache, or Chunk.load.
                string dir = Path.Combine(GameIO.GetSaveGameDir(), "Region");
                foreach (var c in chunks)
                {
                    string path = Path.Combine(dir, PrimaryRegionChunk.FileName(c.Item1, c.Item2));
                    using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                        observations.Add(PrimaryRegionChunk.Read(file, c.Item1, c.Item2));
                }
            }
            catch (Exception e) { RscLog.Warning("Physical primary chunk read uncertain; no provider changed: " + e.Message); return; }
            try
            {
                if (_checkpoints.Observe(user, epoch, id, TransferRecoveryFile.Cursor(user, epoch), observations))
                    RscLog.Out("Primary chunk envelopes recorded " + epoch.ToString("N") + "/" + id + "; container contents not decoded or verified.");
            }
            catch (Exception e) { Fail(e); }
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
