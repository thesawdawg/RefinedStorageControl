using System;
using RefinedStorageControl.Game.Net;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class RecoveryMaintenance
    {
        public static bool Force { get; private set; }
        public static string Run()
        {
            if (Force || ClientSession.Pending > 0) return "Wait until pending transfers finish before maintaining evidence.";
            try
            {
                Force = true;
                if (ConnectionManager.Instance.IsServer)
                {
                    // Main-thread maintenance: no inventory/routing work occurs during publication.
                    // Preserve live caches/admission proofs; only evidence owners reopen their streams.
                    TransferRecoveryFile.Load();
                    CabinetOutboxFile.Load();
                    TerminalOutboxFile.Load();
                    PlayerSaveCheckpointFile.Load();
                    ProviderSaveCheckpointFile.Load();
                    PhysicalChunkCheckpointFile.Load();
                    return TransferRecoveryFile.CanAccept
                        ? "Recovery files reopened with verified compaction where useful. Refresh status; individual diagnostics can remain unavailable. Pending manual save checks may need requesting again."
                        : "Recovery maintenance unavailable. Preserve primary, .compact.tmp and .precompact files; inspect host logs.";
                }
                Guid world = ClientEvidenceFile.WorldId;
                if (world == Guid.Empty) return "No client recovery world is loaded.";
                ClientEvidenceFile.Close(); ClientEvidenceFile.Open(world);
                return ClientEvidenceFile.CanBegin ? "Local evidence maintenance complete. Replay boundaries and recent transfer evidence were preserved."
                    : ClientEvidenceFile.Error ?? "Local recovery evidence remains unavailable; preserve its files.";
            }
            catch (Exception e)
            { RscLog.Error("Recovery maintenance failed; preserve evidence files. " + e.Message); return "Maintenance failed. Preserve the evidence files and check the log."; }
            finally { Force = false; }
        }
    }
}
