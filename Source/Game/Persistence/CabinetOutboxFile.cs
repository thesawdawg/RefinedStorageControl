using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class CabinetOutboxFile
    {
        private static FileStream _stream;
        private static CabinetDeliveryOutbox _outbox;
        private static Guid _world, _auditedRuntime, _attemptedRuntime;
        private static SavedReplyStartupAdmission.Attempt _startupAttempt;
        private static readonly HashSet<string> Admitted = new HashSet<string>(StringComparer.Ordinal);
        public static string Error { get; private set; }
        public static bool Ready => _outbox != null && !_outbox.Faulted && DiskFile.Store != null
            && _auditedRuntime == DiskFile.Store.RuntimeId;
        private const long SnapshotLimit = 64L * 1024 * 1024;
        public static void Load()
        {
            Close(); _world = TransferRecoveryFile.WorldId;
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            if (_attemptedRuntime != DiskFile.Store.RuntimeId)
            { _attemptedRuntime = DiskFile.Store.RuntimeId; _startupAttempt = new SavedReplyStartupAdmission.Attempt(); }
            if (!TransferRecoveryFile.Ready || _world == Guid.Empty) { _startupAttempt.Invalidate(); return; }
            try
            {
                var path = RscSaveFile.PathFor("cabinet-outbox.dat"); bool existed = File.Exists(path);
                _stream = RecoveryLogFiles.Open(path, _world, (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, RecoveryMaintenance.Force,
                    log => CabinetDeliveryOutbox.Superseded(log, TransferRecoveryFile.Cursor));
                if (existed && _stream.Length == 0) throw new InvalidDataException("Existing cabinet outbox is empty.");
                _outbox = new CabinetDeliveryOutbox(new TransferRecoveryLog(_stream, _world,
                    (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, () => _stream.Flush(true)));
                if (DiskFile.Store == null) throw new InvalidOperationException("Disk store is unavailable for startup admission.");
                if (_auditedRuntime != DiskFile.Store.RuntimeId)
                {
                    Admitted.Clear();
                    bool readSnapshot = false; byte[] snapshot = null;
                    foreach (string key in _startupAttempt.Run(_outbox, TransferRecoveryFile.Cursor, entry =>
                    {
                        var reply = new NetPackageRscCabinetState(); reply.ReadRecoveryPayload(entry.Payload);
                        if (!reply.CanRecoverSavedDisk(DiskFile.Store)) return false;
                        if (!readSnapshot) { readSnapshot = true; TryProviderSnapshot(out snapshot); }
                        return snapshot != null && entry.ProviderHash.SequenceEqual(snapshot);
                    })) Admitted.Add(key);
                    _auditedRuntime = DiskFile.Store.RuntimeId;
                }
            }
            catch (Exception e) { _startupAttempt.Invalidate(); Fail(e); DisposeStream(); }
        }
        public static void Stage(ClientInfo sender, Guid epoch, long id, string operation, byte[] payload)
        {
            if (!Ready || sender?.InternalId == null) return;
            try
            {
                if (_outbox.Full)
                {
                    Load(); // Reopening clears outdated entries; startup admissions are kept.
                    if (!Ready) return;
                }
                string user = sender.InternalId.CombinedString;
                if (!_outbox.Stage(user, epoch, id, operation, payload, TransferRecoveryFile.Cursor(user, epoch)))
                    RscLog.Warning("Cabinet restart reply not retained (capacity/identity); normal delivery still proceeds: " + epoch.ToString("N") + "/" + id);
            }
            catch (Exception e) { Fail(e); }
        }
        public static bool ClaimLive(ClientInfo sender, Guid epoch, long id, string operation)
        {
            if (!Ready || sender?.InternalId == null) return false;
            try
            {
                var user = sender.InternalId.CombinedString;
                return _outbox.ClaimLive(user, epoch, id, operation, TransferRecoveryFile.Cursor(user, epoch));
            }
            catch (Exception e) { Fail(e); return false; }
        }
        public static void CheckpointAfterDiskSave()
        {
            if (!Ready || DiskFile.Store == null || DiskFile.Store.WorldId != _world) return;
            try
            {
                var eligible = _outbox.Pending.Where(entry =>
                {
                    var host = TransferRecoveryFile.Cursor(entry.User, entry.Epoch);
                    if (host == null || !host.Outcome || host.Id != entry.Id || host.Operation != entry.Operation) return false;
                    var reply = new NetPackageRscCabinetState(); reply.ReadRecoveryPayload(entry.Payload);
                    // Only the ORIGINAL live store/custody can seal a pending reply. Never promote old unsealed history on reload.
                    return reply.CanRecoverDisk(DiskFile.Store);
                }).ToArray();
                if (eligible.Length == 0 || !TryProviderSnapshot(out var digest)) return;
                foreach (var entry in eligible)
                    if (_outbox.Seal(entry.User, entry.Epoch, entry.Id, digest))
                        RscLog.Out("Saved cabinet reply checkpoint " + entry.Epoch.ToString("N") + "/" + entry.Id + "; grant still unused.");
            }
            catch (Exception e) { Fail(e); }
        }
        public static byte[] ClaimSaved(ClientInfo sender, Guid world, Guid epoch, long id, string operation)
        {
            if (!Ready || world != _world || !TransferRecoveryFile.Ready || sender?.InternalId == null || !CabinetDeliveryOutbox.Supports(operation)) return null;
            try
            {
                string user = sender.InternalId.CombinedString;
                if (!Admitted.Contains(SavedReplyStartupAdmission.Key(user, epoch, id))) return null;
                var entry = _outbox.Find(user, epoch, id);
                if (entry == null || entry.Claimed || !entry.HasCheckpoint || entry.Operation != operation) return null;
                var reply = new NetPackageRscCabinetState(); reply.ReadRecoveryPayload(entry.Payload);
                // Restart grants require a different disk-store instance, baseline custody, and exact persisted/live state.
                if (!reply.CanRecoverSavedDisk(DiskFile.Store) || !TryProviderSnapshot(out var digest)) return null;
                if (!_outbox.ClaimSaved(user, epoch, id, operation, digest, TransferRecoveryFile.Cursor(user, epoch), out var payload)) return null;
                RscLog.Out("Durably issued one saved cabinet reply " + epoch.ToString("N") + "/" + id + "; original cabinet action not repeated.");
                return payload;
            }
            catch (Exception e) { Fail(e); return null; }
        }
        private static bool TryProviderSnapshot(out byte[] digest)
        {
            digest = null; var store = DiskFile.Store;
            if (store == null || store.WorldId != _world) return false;
            try
            {
                // Primary only. Flush the existing file; never rewrite live disk state to manufacture a checkpoint.
                using (var file = new FileStream(RscSaveFile.PathFor("disks.dat"), FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                {
                    if (file.Length == 0 || file.Length > SnapshotLimit) return false;
                    file.Flush(true);
                    byte[] primary; using (var hash = SHA256.Create()) primary = hash.ComputeHash(file);
                    var live = SnapshotDigest.Compute(w => DiskStoreSerializer.Write(w, store), SnapshotLimit);
                    if (!primary.SequenceEqual(live)) return false;
                    digest = primary; return true;
                }
            }
            catch (Exception e) { RscLog.Warning("Cabinet provider checkpoint uncertain; no saved grant: " + e.Message); return false; }
        }
        public static string Describe(string user, Guid epoch, long id) => Ready
            ? _outbox.Describe(user, epoch, id) : Error ?? "Saved cabinet delivery storage is unavailable.";
        private static void Fail(Exception e)
        {
            _outbox = null; Error = "Cabinet recovery unavailable; preserve cabinet-outbox.dat. Remote mutations paused; no saved/live disk grant authorized.";
            RscLog.Warning(Error + " " + e.Message);
        }
        public static void Close()
        { _outbox = null; _world = Guid.Empty; Error = null; DisposeStream(); }
        private static void DisposeStream()
        { var stream = _stream; _stream = null; try { stream?.Dispose(); } catch (Exception e) { RscLog.Warning("Cabinet outbox close failed: " + e.Message); } }
    }
}
