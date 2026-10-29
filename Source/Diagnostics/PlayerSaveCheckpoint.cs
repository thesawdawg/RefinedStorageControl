using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace RefinedStorageControl.Diagnostics
{
    // A hash match is a historical readback observation, never an inventory entitlement.
    // Reuse RSCR framing in a separate file so checkpoint failures cannot alter transfer tombstones.
    public sealed class PlayerSaveCheckpoint
    {
        private const string Suffix = ".PlayerSave";
        private readonly TransferRecoveryLog _log;
        public PlayerSaveCheckpoint(TransferRecoveryLog log)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            if (_log.Cursors.Any(r => !r.Operation.EndsWith(Suffix, StringComparison.Ordinal)
                || !Known(r.Operation.Substring(0, r.Operation.Length - Suffix.Length))
                || r.Evidence.Length != (r.Outcome ? 72 : 32)))
                throw new InvalidDataException("Invalid player-save checkpoint history.");
        }
        public static byte[] Digest(byte[] bytes)
        { if (bytes == null || bytes.Length == 0) throw new ArgumentException("Empty backpack snapshot."); using (var sha = SHA256.Create()) return sha.ComputeHash(bytes); }

        public bool Request(string user, Guid epoch, long id, string operation, byte[] digest, RecoveryRecord host)
        {
            if (_log.Faulted || digest == null || digest.Length != 32 || !Known(operation) || string.IsNullOrEmpty(user) || epoch == Guid.Empty || id <= 0) return false;
            var prior = _log.Find(user, epoch);
            if (prior != null && prior.Id == id)
                return prior.Operation == operation + Suffix && prior.Evidence.Take(32).SequenceEqual(digest);
            if (host == null || !host.Outcome || host.User != user || host.Epoch != epoch || host.Id != id || host.Operation != operation
                || !_log.CanStart) return false;
            return _log.Append(new RecoveryRecord(user, epoch, id, false, operation + Suffix, digest));
        }
        public bool Observe(string user, Guid epoch, long id, byte[] savedBag, byte[] fileHash)
        {
            var prior = _log.Find(user, epoch);
            if (prior == null || prior.Id != id || prior.Outcome || savedBag == null || savedBag.Length == 0 || fileHash == null || fileHash.Length != 32
                || !prior.Evidence.SequenceEqual(Digest(savedBag))) return false;
            var evidence = prior.Evidence.Concat(fileHash).Concat(BitConverter.GetBytes(DateTime.UtcNow.Ticks)).ToArray();
            return _log.Append(new RecoveryRecord(user, epoch, id, true, prior.Operation, evidence));
        }
        public RecoveryRecord Find(string user, Guid epoch) => _log.Find(user, epoch);
        public string Describe(string user, Guid epoch, long id)
        {
            var record = Find(user, epoch);
            if (record == null || record.Id != id) return "No exact player-save checkpoint recorded for this request.";
            return record.Outcome
                ? "Exact post-application backpack snapshot read from the native player save at a checkpoint. This is historical evidence; later saves may differ. Provider saves and overflow drops are not covered. No refund or replay is authorized."
                : "Player-save check requested; no matching native backpack readback recorded. A mismatch does not prove item loss. Do not refund or replay.";
        }
        private static bool Known(string op) => op == "Take" || op == "Store" || op == "CabinetInsert" || op == "CabinetRemove"
            || op == "CabinetSetPermissions" || op == "CabinetTransfer";
    }
}
