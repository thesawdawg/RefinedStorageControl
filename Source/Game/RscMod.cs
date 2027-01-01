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
            Net.LiveReplyRecovery.Reset();
            Topology.BlockIdentity.Controllers.Reset();
            Topology.BlockIdentity.Docks.Reset();
            Topology.BlockIdentity.Beacons.Reset();
            Providers.DockService.Reset();
            Net.NetPackageRscDockEdit.Reset();
            Net.NetPackageRscLoadoutEdit.Reset();
            Net.NetPackageRscPresetEdit.Reset();
            Net.NetPackageRscStockEdit.Reset();
            Net.NetPackageRscSupplyEdit.Reset();
            Providers.SupplyContributions.Reset();
            Net.NetPackageRscRestockCommand.Reset();
            Net.RemoteRestockClient.Reset();
            UI.XUiC_RscLoadouts.ResetSession();
            Providers.HostRestockService.Reset();
            Net.NetPackageRscResumeReply.ResetDispatches();
            Net.RecoveryAdmission.Reset();
            Topology.ConnectionMode.Load();
            Persistence.NodeConfigFile.Load();
            Persistence.AliasFile.Load();
            Persistence.MonitorFile.Load();
            Persistence.PanelFile.Load();
            Net.NetPackageRscPanelEdit.Reset();
            Persistence.StationFile.Load();
            Net.NetPackageRscStationEdit.Reset();
            Persistence.DiskFile.Load();
            Persistence.LoadoutFile.Load();
            Persistence.RoutingPresetFile.Load();
            Persistence.StockTargetFile.Load();
            Persistence.SupplyBoardFile.Load();
            Persistence.LogisticsFile.Load();
            Topology.BlockIdentity.Controllers.StartWorld();
            Topology.BlockIdentity.Docks.StartWorld();
            Topology.BlockIdentity.Beacons.StartWorld();
            Persistence.TransferRecoveryFile.Load();
            Persistence.CabinetOutboxFile.Load();
            Persistence.TerminalOutboxFile.Load();
            Persistence.PlayerSaveCheckpointFile.Load();
            Persistence.ProviderSaveCheckpointFile.Load();
            Persistence.PhysicalChunkCheckpointFile.Load();
            Persistence.CraftFile.Load();
            RscJournal.Open();
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData data)
        {
            // This event precedes vanilla's final World.Save. Seal digital state before closing its outbox.
            Persistence.DiskFile.SaveIfNeeded();
            Persistence.LogisticsFile.SaveIfNeeded();
            Persistence.LoadoutFile.SaveIfNeeded();
            Persistence.RoutingPresetFile.SaveIfNeeded();
            Persistence.StockTargetFile.SaveIfNeeded();
            Providers.SupplyContributions.Shutdown();
            Persistence.SupplyBoardFile.SaveIfNeeded();
            Persistence.CabinetOutboxFile.CheckpointAfterDiskSave();
            Persistence.TerminalOutboxFile.CheckpointAfterDiskSave();
            Persistence.CabinetOutboxFile.Close();
            Persistence.TerminalOutboxFile.Close();
            Prototypes.ProtoCommands.OnWorldShuttingDown();
            Providers.TransferService.Reset();
            Providers.HostRestockService.Reset();
            Providers.TransferQueue.Reset();
            Net.NetPackageRscRestockCommand.Reset();
            Crafting.CraftService.Reset();
            RscJournal.Close();
            Providers.NetCommands.Reset();
            Net.ClientSession.Reset();
            Persistence.LoadoutFile.Close();
            Persistence.RoutingPresetFile.Close();
            Persistence.StockTargetFile.Close();
            Persistence.SupplyBoardFile.Close();
            Net.NetPackageRscSupplyEdit.Reset();
            Providers.SupplyContributions.Reset();
            Net.NetPackageRscStockEdit.Reset();
            Net.NetPackageRscPresetEdit.Reset();
            Net.TerminalRequestGuard.Reset();
            Net.LiveReplyRecovery.Reset();
            Net.NetPackageRscLoadoutEdit.Reset();
            UI.XUiC_RscLoadouts.ResetSession();
            Net.NetPackageRscResumeReply.ResetDispatches();
            Net.RecoveryAdmission.Reset();
            Persistence.TransferRecoveryFile.Close();
            Persistence.PlayerSaveCheckpointFile.Close();
            Persistence.ProviderSaveCheckpointFile.Close();
            Persistence.PhysicalChunkCheckpointFile.Close();
            Persistence.RemovalHooks.Reset();
            Topology.ConduitTopology.Reset();
            Topology.ConduitVisuals.Reset();
            Topology.ConnectionMode.Reset();
            Topology.BlockIdentity.Controllers.Reset();
            Topology.BlockIdentity.Docks.Reset();
            Topology.BlockIdentity.Beacons.Reset();
            Providers.DockService.Reset();
            Net.NetPackageRscDockEdit.Reset();
            UI.DockWaypoints.Reset();
            Providers.MonitorService.Reset();
            UI.MonitorFeed.Reset();
            Providers.PowerWatch.Reset();
            UI.PowerFeed.Reset();
            Net.NetPackageRscPanelEdit.Reset();
            Net.NetPackageRscStationEdit.Reset();
            UI.CameraFeeds.Reset();
            UI.ScreenPainter.Reset();
            Persistence.LogisticsFile.Close();
        }
    }
}
