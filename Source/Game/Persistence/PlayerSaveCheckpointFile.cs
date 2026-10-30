using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HarmonyLib;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class PlayerSaveCheckpointFile
    {
        private static FileStream _stream;
        private static PlayerSaveCheckpoint _checkpoints;
        private static Guid _world;
        // Only a manual request arms a readback. Native periodic saves otherwise do no extra work.
        private static readonly Dictionary<string, Tuple<Guid, long>> Pending = new Dictionary<string, Tuple<Guid, long>>();
        private static readonly Dictionary<string, double> LastRequest = new Dictionary<string, double>();
        public static string Error { get; private set; }
        public static void Load()
        {
            Close(); _world = TransferRecoveryFile.WorldId;
            if (!ConnectionManager.Instance.IsServer || !TransferRecoveryFile.Ready || _world == Guid.Empty) return;
            try
            {
                var path = RscSaveFile.PathFor("player-checkpoints.dat");
                bool exists = File.Exists(path);
                _stream = RecoveryLogFiles.Open(path, _world, (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, RecoveryMaintenance.Force);
                if (exists && _stream.Length == 0) throw new InvalidDataException("Existing player checkpoint file is empty.");
                _checkpoints = new PlayerSaveCheckpoint(new TransferRecoveryLog(_stream, _world,
                    (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, () => _stream.Flush(true)));
            }
            catch (Exception e) { Fail(e); }
        }
        public static void Request(ClientInfo sender, Guid world, Guid epoch, long id, string operation, byte[] digest)
        {
            if (sender?.InternalId == null || world != _world || _checkpoints == null || !TransferRecoveryFile.Ready) return;
            string user = sender.InternalId.CombinedString;
            try
            {
                double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
                if (LastRequest.TryGetValue(user, out var last) && now - last < 2) return;
                // Bound the manually armed set independently of the persistent log's byte cap.
                if (!LastRequest.ContainsKey(user) && LastRequest.Count >= 128) return;
                LastRequest[user] = now;
                // Authenticate identity from the transport, never a user field supplied by the caller.
                if (!_checkpoints.Request(user, epoch, id, operation, digest, TransferRecoveryFile.Cursor(user, epoch))) return;
                var record = _checkpoints.Find(user, epoch);
                if (record.Outcome) return;
                Pending[user] = Tuple.Create(epoch, id);
                Observe(sender, null); // A prior periodic save might already contain this snapshot.
            }
            catch (Exception e) { Fail(e); }
        }
        public static void Observe(ClientInfo sender, PlayerDataFile submitted)
        {
            if (_checkpoints == null || sender?.InternalId == null || !ConnectionManager.Instance.IsServer) return;
            string user = sender.InternalId.CombinedString;
            if (!Pending.TryGetValue(user, out var pending)) return;
            // Failed readbacks remain uncertain. Do not use PlayerDataFile.Load: it silently falls back to .bak.
            try
            {
                string path = Path.Combine(GameIO.GetPlayerDataDir(), user + ".ttp");
                var info = new FileInfo(path);
                if (!info.Exists || info.Length == 0 || info.Length > 64L * 1024 * 1024) return;
                byte[] file = File.ReadAllBytes(path);
                var saved = new PlayerDataFile();
                using (var memory = new MemoryStream(file))
                using (var reader = MemoryPools.poolBinaryReader.AllocSync(_bReset: false))
                {
                    reader.SetBaseStream(memory);
                    if (reader.ReadByte() != (byte)'t' || reader.ReadByte() != (byte)'t' || reader.ReadByte() != (byte)'p' || reader.ReadByte() != 0) return;
                    byte version = reader.ReadByte();
                    if (version != 62) return; // Exact inspected native format; no guessed compatibility.
                    saved.Read(reader, version, StreamModeRead.Persistency);
                }
                var bag = saved.bagData.ToArray();
                if (submitted != null && (submitted.id != sender.entityId || !bag.SequenceEqual(submitted.bagData.ToArray()))) return;
                byte[] fileHash; using (var hash = SHA256.Create()) fileHash = hash.ComputeHash(file);
                bool matched;
                try { matched = _checkpoints.Observe(user, pending.Item1, pending.Item2, bag, fileHash); }
                catch (Exception e) { Fail(e); return; }
                if (matched)
                {
                    Pending.Remove(user);
                    RscLog.Out("Player-save readback matched " + pending.Item1.ToString("N") + "/" + pending.Item2
                        + "; provider/drop persistence and item ownership remain unproven.");
                }
            }
            catch (Exception e) { RscLog.Warning("Player-save readback uncertain; no inventory changed: " + e.Message); }
        }
        public static string Describe(string user, Guid epoch, long id) => _checkpoints == null
            ? Error ?? "Player-save checkpoint storage is unavailable. No save match is proven."
            : _checkpoints.Describe(user, epoch, id);
        private static void Fail(Exception e)
        {
            _checkpoints = null; Pending.Clear();
            Error = "Player-save checkpoint storage unavailable; preserve player-checkpoints.dat. No recovery authorized.";
            RscLog.Warning(Error + " " + e.Message);
        }
        public static void Close()
        {
            _checkpoints = null; Pending.Clear(); LastRequest.Clear(); _world = Guid.Empty; Error = null;
            var stream = _stream; _stream = null;
            try { stream?.Dispose(); } catch (Exception e) { RscLog.Warning("Checkpoint close failed: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(GameManager), nameof(GameManager.SavePlayerData))]
    internal static class PlayerSaveCheckpointPatch
    {
        private static void Postfix(ClientInfo _cInfo, PlayerDataFile _playerDataFile)
        {
            // SavePlayerData invokes its event even when there was no active entity.
            if (_cInfo != null && GameManager.Instance.World?.GetEntity(_cInfo.entityId) is EntityPlayer)
                PlayerSaveCheckpointFile.Observe(_cInfo, _playerDataFile);
        }
    }
}
