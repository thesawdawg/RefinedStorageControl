using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    // Historical digital readback only. Physical providers and delivery authority are excluded.
    public sealed class ProviderSaveCheckpoint
    {
        private const string Suffix = ".ProviderSave";
        private readonly TransferRecoveryLog _log;
        private readonly Guid _world;
        public ProviderSaveCheckpoint(TransferRecoveryLog log, Guid world)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            if (world == Guid.Empty) throw new ArgumentException("Missing checkpoint world.");
            _world = world;
            foreach (var row in _log.Cursors)
            {
                if (row.Operation != "Store" + Suffix && row.Operation != "Take" + Suffix) throw new InvalidDataException("Unknown provider checkpoint operation.");
                var intent = row.Outcome ? _log.FindIntent(row.User, row.Epoch) : row;
                if (intent == null || intent.Id != row.Id || intent.Operation != row.Operation || Digital(Read(intent.Evidence)).Length == 0
                    || (row.Outcome && row.Evidence.Length != 40)) throw new InvalidDataException("Malformed provider checkpoint history.");
            }
        }
        public bool Request(string user, Guid epoch, long id, string operation, RecoveryRecord host)
        {
            if (_log.Faulted || !Exact(host, user, epoch, id, operation)) return false;
            ProviderMutationEvidence providers;
            try { providers = ProviderMutationEvidence.FromOutcome(host); }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is FormatException) { return false; }
            if (providers == null || Digital(providers).Length == 0) return false;
            var evidence = Encode(providers); var prior = _log.Find(user, epoch);
            if (prior != null && prior.Id == id)
            {
                var intent = prior.Outcome ? _log.FindIntent(user, epoch) : prior;
                return prior.Operation == operation + Suffix && intent != null && intent.Evidence.SequenceEqual(evidence);
            }
            return _log.CanStart && _log.Append(new RecoveryRecord(user, epoch, id, false, operation + Suffix, evidence));
        }
        public bool Observe(string user, Guid epoch, long id, RecoveryRecord host, DiskStore primary, DiskStore live, byte[] fileHash)
        {
            var prior = _log.Find(user, epoch);
            if (prior == null || prior.Id != id || prior.Outcome || primary?.WorldId != _world || live?.WorldId != _world
                || fileHash?.Length != 32 || !Exact(host, user, epoch, id, prior.Operation.Substring(0, prior.Operation.Length - Suffix.Length))) return false;
            var providers = ProviderMutationEvidence.FromOutcome(host);
            if (providers == null || !Encode(providers).SequenceEqual(prior.Evidence)) return false;
            var disks = Digital(providers);
            if (disks.Length == 0 || disks.Any(c => !DigitalProviderFingerprint.Matches(primary, c) || !DigitalProviderFingerprint.Matches(live, c))) return false;
            return _log.Append(new RecoveryRecord(user, epoch, id, true, prior.Operation,
                fileHash.Concat(BitConverter.GetBytes(DateTime.UtcNow.Ticks)).ToArray()));
        }
        public string Describe(string user, Guid epoch, long id)
        {
            var row = _log.Find(user, epoch);
            if (row == null || row.Id != id) return "No exact digital provider readback. Physical providers remain unverified.";
            var intent = row.Outcome ? _log.FindIntent(user, epoch) : row; var p = Read(intent.Evidence);
            return row.Outcome ? Digital(p).Length + " captured digital provider(s) matched primary disks.dat and live state at a historical checkpoint ("
                + p.Changes.Length + "/" + p.Touched + " fingerprints retained). Physical/uncaptured providers, later saves and delivery remain unproven. No replay/refund authorized."
                : "Provider check requested; no matching digital readback recorded. Changed, absent or unsaved disks can prevent a match. Physical providers unverified; no replay/refund authorized.";
        }
        public bool Observed(string user, Guid epoch, long id)
        { var row = _log.Find(user, epoch); return row != null && row.Id == id && row.Outcome; }
        private static bool Exact(RecoveryRecord h, string user, Guid epoch, long id, string op) => h != null && h.Outcome
            && (op == "Store" || op == "Take") && h.User == user && h.Epoch == epoch && h.Id == id && h.Operation == op;
        private static ProviderMutationEvidence.Change[] Digital(ProviderMutationEvidence p) => p.Changes
            .Where(c => DigitalProviderFingerprint.TryIdentity(c.Identity, out _, out _, out _)).ToArray();
        private static byte[] Encode(ProviderMutationEvidence p)
        { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); p.Write(w); w.Flush(); return s.ToArray(); } }
        private static ProviderMutationEvidence Read(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            { var p = ProviderMutationEvidence.Read(r); if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing provider evidence."); return p; }
        }
    }
}
