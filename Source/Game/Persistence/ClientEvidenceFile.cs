using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class ClientEvidenceFile
    {
        private static FileStream _stream;
        private static ClientTransferEvidence _evidence;
        private static Guid _world;
        private static string _user;
        private static bool _attempted, _blocked;
        public static string Notice { get; private set; }
        public static Guid WorldId => _world;
        public static RecoveryRecord[] ComparisonRows => _evidence == null ? Array.Empty<RecoveryRecord>()
            : _evidence.Cursors.OrderBy(r => r.Outcome && (r.Id & 1) == 0 ? 1 : 0).Take(32).ToArray();
        public static string Error { get; private set; } = "Client recovery evidence is not ready.";
        public static bool CanBegin => _evidence != null && !_blocked && _evidence.CanBegin;
        public static TerminalResumeCandidate ResumeCandidate(Guid epoch) => _evidence != null && !_blocked
            ? _evidence.ResumeCandidate(epoch, Backpack()) : null;
        public static CabinetResumeCandidate CabinetCandidate(Guid epoch) => _evidence != null && !_blocked
            ? _evidence.CabinetCandidate(epoch, Backpack()) : null;
        public static byte[] CurrentBackpackDigest() => PlayerSaveCheckpoint.Digest(Backpack());

        public static void Open(Guid world)
        {
            string user = Platform.PlatformManager.InternalLocalUserIdentifier?.CombinedString;
            if (world == Guid.Empty || string.IsNullOrEmpty(user)) return;
            if (_attempted && _world == world && _user == user) return;
            Close(); _attempted = true; _world = world; _user = user;
            try
            {
                string userHash;
                using (var hash = SHA256.Create()) userHash = BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(user))).Replace("-", "");
                string path = Path.Combine(GameIO.GetUserGameDataDir(), "RefinedStorageControl", "recovery", world.ToString("N") + "-" + userHash + ".dat");
                Directory.CreateDirectory(Path.GetDirectoryName(path)); bool existed = File.Exists(path);
                _stream = RecoveryLogFiles.Open(path, world, (long)RscSettings.Current.ClientRecoveryFileMb * 1024 * 1024, RecoveryMaintenance.Force);
                if (existed && _stream.Length == 0) throw new InvalidDataException("Existing client evidence file is empty; preserve it for reconciliation.");
                var log = new TransferRecoveryLog(_stream, world, (long)RscSettings.Current.ClientRecoveryFileMb * 1024 * 1024, () => _stream.Flush(true));
                _evidence = new ClientTransferEvidence(log, user); Error = null;
                int unfinished = _evidence.Cursors.Count(r => !r.Outcome || (r.Id & 1) != 0);
                if (unfinished > 0) Notice = unfinished + " interrupted transfer session(s) recorded; no items restored. Inspect rscrecovery.";
                if (unfinished > 0) RscLog.Warning("Client evidence has " + unfinished + " interrupted session(s); no items were restored. Use rscrecovery locally.");
            }
            catch (Exception e) { Fail(e); DisposeStream(); }
        }

        public static bool Prepare(Guid epoch, long id, string operation, Vector3i pos, ItemKey? key, int count, int slot, string detail)
        {
            return Run(() => _evidence.Prepare(epoch, id, operation, Encode(w =>
            {
                w.Write(1); w.Write(pos.x); w.Write(pos.y); w.Write(pos.z); w.Write(count); w.Write(slot);
                var bytes = key?.ToArray() ?? Array.Empty<byte>(); w.Write(bytes.Length); w.Write(bytes); w.Write(detail ?? "");
            }), Backpack()));
        }
        public static bool SourceObserved(Guid epoch, long id, string operation) =>
            Run(() => _evidence.SourceObserved(epoch, id, operation, Backpack()));

        public static bool ReplyObserved(Guid epoch, long id, string operation, ItemValue item, int count, int requested, int moved, bool flag)
        {
            return Run(() => _evidence.ReplyObserved(epoch, id, operation, Encode(w =>
            {
                w.Write(1); w.Write(count); w.Write(requested); w.Write(moved); w.Write(flag);
                var bytes = RawItem(item); w.Write(bytes.Length); w.Write(bytes);
            }), Backpack()));
        }
        public static bool AppliedObserved(Guid epoch, long id, string operation) =>
            Run(() => _evidence.AppliedObserved(epoch, id, operation, Backpack()));

        private static bool Run(Func<bool> action)
        {
            if (_evidence == null || _blocked) return false;
            try
            {
                if (action()) return true;
                _blocked = true;
                Error = "Client evidence sequence or capacity is unavailable; preserve the file and inspect rscrecovery.";
            }
            catch (Exception e) { Fail(e); }
            return false;
        }
        private static byte[] Encode(Action<BinaryWriter> write)
        { using (var memory = new MemoryStream()) { var writer = new BinaryWriter(memory); write(writer); writer.Flush(); return memory.ToArray(); } }
        private static byte[] Backpack()
        {
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player == null) return Array.Empty<byte>(); // Reply evidence can arrive before the local player.
            using (var memory = new MemoryStream())
            {
                using (var writer = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                { writer.SetBaseStream(memory); player.bag.Write(writer, StreamModeWrite.Persistency); }
                return memory.ToArray();
            }
        }
        private static byte[] RawItem(ItemValue item)
        {
            if (item == null) return Array.Empty<byte>();
            using (var memory = new MemoryStream())
            {
                using (var writer = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                { writer.SetBaseStream(memory); item.Write(writer); }
                return memory.ToArray();
            }
        }
        private static void Fail(Exception e)
        { Error = "Client recovery evidence unavailable; transfers paused. Preserve the recovery folder. " + e.Message; _blocked = true; RscLog.Error(Error); }

        public static void Inspect()
        {
            SdtdConsole.Instance.Output("[RSC client recovery] " + (CanBegin ? "Ready; observations only, never automatic item recovery." : Error ?? "Client evidence near capacity; increase ClientRecoveryFileMb and reconnect."));
            if (_evidence == null) return;
            foreach (var row in _evidence.Cursors.OrderBy(r => r.Outcome && (r.Id & 1) == 0 ? 1 : 0).Take(32))
                SdtdConsole.Instance.Output("[RSC client recovery] " + row.Epoch.ToString("N") + "/" + ((row.Id + 1) / 2)
                    + " " + row.Operation + (row.Outcome ? " observed" : " prepared")
                    + "; native save not proven; evidenceBytes=" + row.Evidence.Length);
        }
        public static void Close()
        {
            _evidence = null; DisposeStream(); _attempted = _blocked = false; Notice = null; _world = Guid.Empty; _user = null;
            Error = "Client recovery evidence is not ready.";
        }
        private static void DisposeStream()
        { var stream = _stream; _stream = null; try { stream?.Dispose(); } catch (Exception e) { RscLog.Error("Client evidence close failed: " + e.Message); } }
    }
}
