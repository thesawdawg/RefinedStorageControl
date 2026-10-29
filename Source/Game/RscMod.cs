using System;
using HarmonyLib;

namespace RefinedStorageControl.Game
{
    public sealed class RscMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            SettingsFile.Load(mod?.Path);
            ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
            try
            {
                new Harmony("refinedstoragecontrol").PatchAll(typeof(RscMod).Assembly);
                RscLog.Out("Harmony patches applied");
            }
            catch (Exception e)
            {
                RscLog.Error("Harmony patching failed: " + e);
            }
            RscLog.Out("Refined Storage Control "
                + typeof(RscMod).Assembly.GetName().Version
                + " initialized");
        }

        private static void OnGameStartDone(ref ModEvents.SGameStartDoneData data)
        {
            Net.TerminalReplyRecovery.Reset();
            Topology.ConnectionMode.Load();
            Persistence.NodeConfigFile.Load();
            Persistence.AliasFile.Load();
            Persistence.DiskFile.Load();
            Persistence.TransferRecoveryFile.Load();
            Persistence.PlayerSaveCheckpointFile.Load();
            Persistence.CraftFile.Load();
            RscJournal.Open();
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData data)
        {
            Prototypes.ProtoCommands.OnWorldShuttingDown();
            Providers.TransferService.Reset();
            Providers.TransferQueue.Reset();
            Crafting.CraftService.Reset();
            RscJournal.Close();
            Providers.NetCommands.Reset();
            Net.ClientSession.Reset();
            Net.TerminalRequestGuard.Reset();
            Net.TerminalReplyRecovery.Reset();
            Persistence.TransferRecoveryFile.Close();
            Persistence.PlayerSaveCheckpointFile.Close();
            Net.ConduitActions.Reset();
            Persistence.RemovalHooks.Reset();
            Topology.ConduitTopology.Reset();
            Topology.ConduitVisuals.Reset();
            Topology.ConnectionMode.Reset();
        }
    }
}
