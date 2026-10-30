using System;
using System.IO;
using RefinedStorageControl.Config;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class TransferRecoveryFile
    {
        private static FileStream _stream;
        private static TransferRecoveryLog _log;
        public static bool Ready => _log != null && !_log.Faulted && _stream != null;
        public static bool CanAccept => Ready && CabinetOutboxFile.Ready && TerminalOutboxFile.MutationReady && _log.CanStart;
        public static string AvailabilityError => Error ?? (!CabinetOutboxFile.Ready ? CabinetOutboxFile.Error ?? "Cabinet delivery journal is unavailable; remote mutations paused. Preserve cabinet-outbox.dat."
            : !TerminalOutboxFile.MutationReady ? "Terminal delivery journal is unavailable; remote mutations paused. Preserve terminal-outbox.dat."
            : CanAccept ? null : "Recovery log near its size limit; preserve it, raise RecoveryFileMb or use Maintain logs.");
        public static string Error { get; private set; } = "Recovery storage is not ready.";
        public static Guid WorldId { get; private set; }

        public static void Load()
        {
            Close();
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            WorldId = DiskFile.Store.WorldId;
            try
            {
                string path = RscSaveFile.PathFor("transfers.dat");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                bool existed = File.Exists(path);
                _stream = RecoveryLogFiles.Open(path, WorldId, (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, RecoveryMaintenance.Force);
                if (existed && _stream.Length == 0) throw new InvalidDataException("Existing recovery log is empty; preserve it and restore the whole save backup.");
                _log = new TransferRecoveryLog(_stream, WorldId, (long)RscSettings.Current.RecoveryFileMb * 1024 * 1024, () => _stream.Flush(true));
                Error = null;
                RscLog.Out("Transfer recovery log loaded: " + _log.RecordCount + " records (evidence only; no inventory replay).");
            }
            catch (Exception e) { Fail(e); DisposeStream(); }
        }

        public static bool Begin(ClientInfo sender, Guid epoch, long id, string operation, Vector3i pos, int count, ItemKey? key, string detail)
        {
            if (!CanAccept) return false;
            return Append(sender, epoch, id, false, operation, Evidence(pos, count, 0, key, detail));
        }

        public static bool Complete(ClientInfo sender, Guid epoch, long id, string operation, Vector3i pos,
            int moved, int returned, ItemValue item, string detail, ProviderMutationEvidence providers = null)
        {
            ItemKey? key = item == null || item.IsEmpty() ? (ItemKey?)null : ItemKeys.FromItemValue(item);
            return Append(sender, epoch, id, true, operation, Evidence(pos, moved, returned, key, detail, providers));
        }

        private static bool Append(ClientInfo sender, Guid epoch, long id, bool outcome, string op, byte[] evidence)
        {
            if (!Ready || sender?.InternalId == null) return false;
            try { return _log.Append(new RecoveryRecord(sender.InternalId.CombinedString, epoch, id, outcome, op, evidence)); }
            catch (Exception e) { Fail(e); return false; }
        }

        private static byte[] Evidence(Vector3i pos, int first, int second, ItemKey? key, string detail, ProviderMutationEvidence providers = null)
        {
            using (var memory = new MemoryStream())
            {
                var writer = new BinaryWriter(memory); writer.Write(1); writer.Write(pos.x); writer.Write(pos.y); writer.Write(pos.z);
                writer.Write(first); writer.Write(second); var bytes = key?.ToArray() ?? Array.Empty<byte>();
                writer.Write(bytes.Length); writer.Write(bytes); writer.Write(detail ?? ""); providers?.Write(writer); writer.Flush(); return memory.ToArray();
            }
        }

        private static void Fail(Exception e)
        {
            Error = "Recovery storage unavailable; remote mutations paused. Preserve transfers.dat and inspect host logs.";
            RscLog.Error(Error + " " + e.Message);
            _log = null;
        }

        public static RecoveryRecord Cursor(string user, Guid epoch) => Ready ? _log.Find(user, epoch) : null;
        public static HostRecoveryObservation Compare(PlatformUserIdentifierAbs user, Guid world, Guid epoch, long request)
        {
            var result = RecoveryComparison.Project(world, WorldId, Ready, user?.CombinedString, epoch, request,
                Ready && user != null ? _log.Find(user.CombinedString, epoch) : null);
            return new HostRecoveryObservation(result.State, epoch, request, result.HostRequest, result.Operation, result.Moved, result.Returned,
                user != null && world == WorldId && Ready ? PlayerSaveCheckpointFile.Describe(user.CombinedString, epoch, request)
                    : "Player-save checkpoint unavailable for this world/player.",
                user != null && world == WorldId && Ready && CabinetDeliveryOutbox.Supports(result.Operation)
                    ? CabinetOutboxFile.Describe(user.CombinedString, epoch, request) : "", result.ProviderState,
                user != null && world == WorldId && Ready && result.State == HostRecoveryState.OutcomeRecorded
                    && (result.Operation == "Store" || result.Operation == "Take")
                    ? ShortProviderStatus(user.CombinedString, epoch, request) : "");
        }

        private static string ShortProviderStatus(string user, Guid epoch, long request)
        {
            string status = TerminalOutboxFile.Describe(user, epoch, request) + " "
                        + ProviderSaveCheckpointFile.Describe(user, epoch, request) + " "
                        + PhysicalChunkCheckpointFile.Describe(user, epoch, request);
            return status.Length <= 512 ? status : status.Substring(0, 440) + "... Historical evidence only; delivery is unproven.";
        }

        public static void Inspect()
        {
            SdtdConsole.Instance.Output("[RSC recovery] " + (CanAccept ? "Ready; evidence only, no automatic item recovery." : AvailabilityError));
            if (_log == null) return;
            foreach (var row in _log.Recent)
                SdtdConsole.Instance.Output("[RSC recovery] " + row.Epoch.ToString("N") + "/" + row.Id + " " + row.Operation
                    + (row.Outcome ? " outcome recorded" : " intent recorded") + " player=" + row.User
                    + " " + Describe(row) + " " + ProviderMutationEvidence.DescribeOutcome(row));
        }

        private static string Describe(RecoveryRecord row)
        {
            using (var memory = new MemoryStream(row.Evidence))
            {
                var reader = new BinaryReader(memory);
                if (reader.ReadInt32() != 1) return "unknown evidence version";
                var pos = new Vector3i(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                int first = reader.ReadInt32(), returned = reader.ReadInt32(), length = reader.ReadInt32();
                if (length < 0 || length > memory.Length - memory.Position) return "invalid evidence";
                var bytes = reader.ReadBytes(length); string detail = reader.ReadString();
                return "at=" + pos + (row.Outcome ? " moved/success=" : " requested=") + first + " returned=" + returned
                    + (bytes.Length == 0 ? "" : " key=" + ItemKeys.HexPrefix(new ItemKey(bytes))) + " " + detail;
            }
        }

        public static void Close()
        {
            _log = null; DisposeStream(); WorldId = Guid.Empty;
            Error = "Recovery storage is not ready.";
        }

        private static void DisposeStream()
        {
            var stream = _stream; _stream = null;
            try { stream?.Dispose(); }
            catch (Exception e) { RscLog.Error("Recovery stream close failed; preserve the file: " + e.Message); }
        }
    }
}
