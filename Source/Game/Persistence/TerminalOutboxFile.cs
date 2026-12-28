using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class TerminalOutboxFile
    {
        private static FileStream _stream;
        private static CabinetDeliveryOutbox _outbox;
        private static Guid _world, _auditedRuntime, _attemptedRuntime;
        private static SavedReplyStartupAdmission.Attempt _startupAttempt;
        private static readonly Dictionary<string, ProviderIncarnationProof<TileEntityComposite>> PhysicalAtStartup = new Dictionary<string, ProviderIncarnationProof<TileEntityComposite>>();
        private static readonly HashSet<string> Admitted = new HashSet<string>(StringComparer.Ordinal);
        public static bool MutationReady { get; private set; }
        private static string Identity(string user, Guid epoch, long id) => TerminalStartupAdmission.Key(user, epoch, id);
        public static void Load()
        {
            Close(); _world = TransferRecoveryFile.WorldId;
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            if (_attemptedRuntime != DiskFile.Store.RuntimeId)
            { _attemptedRuntime = DiskFile.Store.RuntimeId; _startupAttempt = new SavedReplyStartupAdmission.Attempt(); }
            if (!TransferRecoveryFile.Ready) { _startupAttempt.Invalidate(); return; }
            try
            {
                string path = RscSaveFile.PathFor("terminal-outbox.dat"); long limit = (long)RscSettings.Current.RecoveryFileMb << 20;
                _stream = RecoveryLogFiles.Open(path, _world, limit, RecoveryMaintenance.Force,
                    log => CabinetDeliveryOutbox.Superseded(log, TransferRecoveryFile.Cursor, terminal: true));
                _outbox = new CabinetDeliveryOutbox(new TransferRecoveryLog(_stream, _world, limit, () => _stream.Flush(true)), terminal: true);
                if (_auditedRuntime != DiskFile.Store.RuntimeId)
                {
                    Admitted.Clear(); PhysicalAtStartup.Clear();
                    bool readDisk = false; byte[] diskHash = null;
                    Func<byte[]> snapshot = () => { if (!readDisk) { readDisk = true; Snapshot(out diskHash); } return diskHash; };
                    foreach (string key in TerminalStartupAdmission.Audit(_outbox, DiskFile.Store, null, TransferRecoveryFile.Cursor, entry =>
                    {
                        var envelope = TerminalReplyEnvelope.Read(entry.Payload);
                        if (!TerminalProviderProof.TryRead(entry.User, envelope.Providers, snapshot, null, out var proof, out var physical)
                            || !proof.SequenceEqual(entry.ProviderHash)) return false;
                        PhysicalAtStartup[Identity(entry.User, entry.Epoch, entry.Id)] = new ProviderIncarnationProof<TileEntityComposite>(physical);
                        return true;
                    }, _startupAttempt)) Admitted.Add(key);
                    _auditedRuntime = DiskFile.Store.RuntimeId;
                }
                MutationReady = true;
            }
            catch (Exception e) { _startupAttempt.Invalidate(); Fail(e); }
        }
        public static void Stage(ClientInfo sender, Guid epoch, long id, string op, byte[] reply)
        {
            if (_outbox == null || sender?.InternalId == null) return;
            try
            {
                var host = TransferRecoveryFile.Cursor(sender.InternalId.CombinedString, epoch);
                var providers = ProviderMutationEvidence.FromOutcome(host);
                if (providers == null)
                {
                    // The original host outcome itself proves zero routing mutation; do not infer it from a missing trailer.
                    using (var r = new BinaryReader(new MemoryStream(host.Evidence)))
                    {
                        if (r.ReadInt32() != 1) return; r.ReadInt32(); r.ReadInt32(); r.ReadInt32();
                        if (r.ReadInt32() != 0) return;
                    }
                    providers = new ProviderMutationEvidence(0, Array.Empty<ProviderMutationEvidence.Change>());
                }
                if (!providers.Complete) return;
                if (_outbox.Full)
                {
                    Load(); // Reopening clears outdated entries; startup admissions are kept.
                    if (_outbox == null) return;
                }
                var envelope = new TerminalReplyEnvelope(DiskFile.Store.RuntimeId, providers, reply);
                if (!_outbox.Stage(sender.InternalId.CombinedString, epoch, id, op, envelope.Encode(), host))
                    RscLog.Warning("Terminal restart reply not captured (capacity/identity); ordinary delivery proceeds.");
            }
            catch (Exception e) { if (_outbox != null && _outbox.Faulted) Fail(e); else RscLog.Warning("Terminal reply capture unavailable: " + e.Message); }
        }
        public static void CheckpointAfterDiskSave()
        {
            if (_outbox == null || !MutationReady) return;
            try
            {
                bool readDisk = false; byte[] diskHash = null;
                Func<byte[]> snapshot = () => { if (!readDisk) { readDisk = true; Snapshot(out diskHash); } return diskHash; };
                foreach (var e in _outbox.Pending)
                {
                    var host = TransferRecoveryFile.Cursor(e.User, e.Epoch);
                    if (host == null || !host.Outcome || host.Id != e.Id || host.Operation != e.Operation) continue;
                    var envelope = TerminalReplyEnvelope.Read(e.Payload);
                    if (!envelope.Matches(DiskFile.Store, restart: false, physical: c => true)) continue;
                    if (TerminalProviderProof.TryRead(e.User, envelope.Providers, snapshot, null, out var proof, out _))
                        _outbox.Seal(e.User, e.Epoch, e.Id, proof);
                }
            }
            catch (Exception e) { Fail(e); }
        }
        public static bool ClaimLive(string user, Guid epoch, long id, string op)
        {
            try { return MutationReady && _outbox != null && _outbox.ClaimLive(user, epoch, id, op, TransferRecoveryFile.Cursor(user, epoch)); }
            catch (Exception e) { Fail(e); return false; }
        }
        public static byte[] ClaimSaved(string user, Guid epoch, long id, string op)
        {
            if (!MutationReady || _outbox == null || !Admitted.Contains(Identity(user, epoch, id))) return null;
            try
            {
                var e = _outbox.Find(user, epoch, id);
                if (e == null || e.Claimed || !e.HasCheckpoint || e.Operation != op) return null;
                var envelope = TerminalReplyEnvelope.Read(e.Payload);
                if (!envelope.Matches(DiskFile.Store, restart: true, physical: c => true)) return null;
                if (!PhysicalAtStartup.TryGetValue(Identity(user, epoch, id), out var physical)) return null;
                if (!TerminalProviderProof.TryRead(user, envelope.Providers, () => { Snapshot(out var d); return d; }, physical, out var digest, out _)) return null;
                return _outbox.ClaimSaved(user, epoch, id, op, digest, TransferRecoveryFile.Cursor(user, epoch), out _) ? envelope.Reply : null;
            }
            catch (Exception e) { Fail(e); return null; }
        }
        private static bool Snapshot(out byte[] digest)
        {
            digest = null;
            try
            {
                using (var file = new FileStream(RscSaveFile.PathFor("disks.dat"), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (file.Length < 1 || file.Length > 64L << 20) return false;
                    byte[] primary; using (var sha = SHA256.Create()) primary = sha.ComputeHash(file);
                    var live = SnapshotDigest.Compute(w => DiskStoreSerializer.Write(w, DiskFile.Store), 64L << 20);
                    if (!primary.SequenceEqual(live)) return false; digest = primary; return true;
                }
            }
            catch (Exception e) { RscLog.Warning("Terminal disk snapshot unavailable: " + e.Message); return false; }
        }
        public static string Describe(string user, Guid epoch, long id)
        {
            if (_outbox == null) return "Terminal delivery journal unavailable; remote mutations paused.";
            var e = _outbox.Find(user, epoch, id);
            return e == null ? "No eligible durable terminal reply; incomplete or unsupported provider state stays unproven."
                : e.Claimed ? "Terminal reply retired/issued once; no second recovery grant."
                : e.HasCheckpoint ? "Terminal reply checkpoint retained; startup admission, source proof and current provider state must match."
                : "Terminal reply retained without provider persistence proof.";
        }
        private static void Fail(Exception e)
        { MutationReady = false; _outbox = null; RscLog.Error("Terminal recovery unavailable; preserve terminal-outbox.dat. Remote mutations paused. " + e.Message); }
        public static void Close()
        {
            MutationReady = false; _outbox = null; _world = Guid.Empty;
            var stream = _stream; _stream = null; try { stream?.Dispose(); } catch (Exception e) { RscLog.Warning(e.Message); }
        }
    }
}
