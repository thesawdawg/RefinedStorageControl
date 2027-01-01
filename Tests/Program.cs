using System;

internal static class Program
{
    private static int Main()
    {
        try
        {
            StorageTests.Run();
            AccessTests.Run();
            DeviceConfigurationAccessTests.Run();
            TransferProtocolTests.Run();
            RetainedDeliveryTests.Run();
            CabinetProtocolTests.Run();
            TransferRecoveryTests.Run();
            ClientEvidenceTests.Run();
            RecoveryComparisonTests.Run();
            PlayerSaveCheckpointTests.Run();
            TerminalResumeTests.Run();
            CabinetResumeTests.Run();
            CabinetOutboxTests.Run();
            CabinetStartupAdmissionTests.Run();
            ProviderMutationTests.Run();
            ProviderSaveTests.Run();
            RegionReadbackTests.Run();
            CompositeStorageTests.Run();
            SavedPreferenceTests.Run();
            PoweredReadbackTests.Run();
            AuxiliaryTileReadbackTests.Run();
            RecoveryCompactionTests.Run();
            ResumeDispatchTests.Run();
            ResumeReplyInboxTests.Run();
            SavedEntityTests.Run();
            SavedWorkstationTests.Run();
            DigitalTerminalTests.Run();
            PhysicalTerminalAdmissionTests.Run();
            DiskItemAllocationTests.Run();
            RoutingTests.Run();
            RoutingPresetTests.Run();
            RoutingPresetFileTests.Run();
            PresetProtocolTests.Run();
            StockPlanningTests.Run();
            StockPersistenceTests.Run();
            StockAttributionTests.Run();
            StockEditorTests.Run();
            SupplyBoardTests.Run();
            SupplyProtocolTests.Run();
            SupplyTransferTests.Run();
            DockRouteApprovalTests.Run();
            LogisticsTests.Run();
            StackPlacementTests.Run();
            CoreTests.Run();
            WirePlanTests.Run();
            ConduitTests.Run();
            NodeConfigTests.Run();
            ViewTests.Run();
            NetworkHistoryTests.Run();
            MonitorTests.Run();
            PanelTests.Run();
            StationTests.Run();
            M1CompletionTests.Run();
            DiskStoreTests.Run();
            CraftingTests.Run();
            SettingsTests.Run();
            LoadoutTests.Run();
            LoadoutFileTests.Run();
            LoadoutEditorTests.Run();
            LoadoutCaptureTests.Run();
            RestockRunTests.Run();
            RestockProtocolTests.Run();
            Console.WriteLine("PASS: " + Harness.Count + " checks passed.");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
