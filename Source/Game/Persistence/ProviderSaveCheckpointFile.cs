using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class ProviderSaveCheckpointFile
    {
        private static FileStream _stream;
        private static ProviderSaveCheckpoint _checkpoints;
        private static Guid _world;
        private static readonly Dictionary<string, double> LastRequest = new Dictionary<string, double>();
        public static string Error { get; private set; }
        public static void Load()
        {
            Close(); _world = TransferRecoveryFile.WorldId;
            if (!ConnectionManager.Instance.IsServer || !TransferRecoveryFile.Ready || _world == Guid.Empty) return;
            try
            {
                string path = RscSaveFile.PathFor("provider-checkpoints.dat"); bool exists = File.Exists(path);
                _stream = RecoveryLogFiles.Open(path, _world, (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, RecoveryMaintenance.Force);
                if (exists && _stream.Length == 0) throw new InvalidDataException("Existing provider checkpoint file is empty.");
                _checkpoints = new ProviderSaveCheckpoint(new TransferRecoveryLog(_stream, _world,
                    (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, () => _stream.Flush(true)), _world);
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
            try
            {
                if (!_checkpoints.Request(user, epoch, id, operation, TransferRecoveryFile.Cursor(user, epoch))) return;
                if (_checkpoints.Observed(user, epoch, id)) return; // Historical success is immutable; do not reread/replace it.
            }
            catch (Exception e) { Fail(e); return; }
            // Manual, one-shot observation only. Never save/rewrite the primary or use a backup to obtain a match.
            try
            {
                using (var file = new FileStream(RscSaveFile.PathFor("disks.dat"), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (file.Length == 0 || file.Length > 64L * 1024 * 1024) return;
                    byte[] hash; using (var sha = SHA256.Create()) hash = sha.ComputeHash(file);
                    file.Position = 0; var saved = DiskStoreSerializer.Read(new BinaryReader(file));
                    if (file.Position != file.Length) throw new InvalidDataException("Trailing primary disk bytes.");
                    bool matched;
                    try { matched = _checkpoints.Observe(user, epoch, id, TransferRecoveryFile.Cursor(user, epoch), saved, DiskFile.Store, hash); }
                    catch (Exception e) { Fail(e); return; }
                    if (matched) RscLog.Out("Digital provider readback recorded " + epoch.ToString("N") + "/" + id
                        + "; physical providers and terminal restart delivery remain unproven.");
                }
            }
            catch (Exception e) { RscLog.Warning("Provider readback uncertain; primary disks.dat was not modified: " + e.Message); }
        }
        public static string Describe(string user, Guid epoch, long id) => _checkpoints == null
            ? Error ?? "Provider checkpoint storage unavailable; no save match proven." : _checkpoints.Describe(user, epoch, id);
        private static void Fail(Exception e)
        {
            _checkpoints = null; Error = "Provider checkpoint storage unavailable; preserve provider-checkpoints.dat. No recovery authorized.";
            RscLog.Warning(Error + " " + e.Message);
        }
        public static void Close()
        { _checkpoints = null; _world = Guid.Empty; Error = null; LastRequest.Clear(); DisposeStream(); }
        private static void DisposeStream()
        { var stream = _stream; _stream = null; try { stream?.Dispose(); } catch (Exception e) { RscLog.Warning("Provider checkpoint close failed: " + e.Message); } }
    }
}
