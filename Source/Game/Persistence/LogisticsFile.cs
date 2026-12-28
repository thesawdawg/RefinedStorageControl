using System;
using RefinedStorageControl.Logistics;

namespace RefinedStorageControl.Game.Persistence
{
    // Owns the host's docks and shipments: <save>/RefinedStorageControl/logistics.dat (+ .bak).
    // Written with the world like disks.dat, not after every change: after a crash, boxes, disks
    // and cargo then all go back to about the same moment. SAVE-02 still applies between files.
    internal static class LogisticsFile
    {
        private const string FileName = "logistics.dat";
        private static string _loadedFrom;

        /// <summary>Null on clients, before a game has started, or if the file could not be read.</summary>
        public static LogisticsStore Store { get; private set; }

        public static void Load()
        {
            Close();
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null)
                return;
            var world = DiskFile.Store.WorldId;
            _loadedFrom = RscSaveFile.PathFor(FileName);
            Store = RscSaveFile.TryLoad(_loadedFrom, r => LogisticsSerializer.Read(r, world), "logistics", out var store)
                ? store : new LogisticsStore(world);
        }

        public static LogisticsStore Require() =>
            Store ?? throw new InvalidOperationException("Drone docks are not ready in this world.");

        public static void SaveIfNeeded()
        {
            if (Store == null || !Store.Dirty || !string.Equals(_loadedFrom, RscSaveFile.PathFor(FileName), StringComparison.OrdinalIgnoreCase))
                return;
            if (RscSaveFile.Write(_loadedFrom, w => LogisticsSerializer.Write(w, Store), "logistics"))
                Store.Dirty = false;
        }

        // The dock's block left the world. Its cargo stays in the store until someone recovers it.
        public static void DockRemoved(Guid id) => Store?.SetPresent(id, false);

        // A drone on its way to a lost pad turns back. Items in the pad's box drop like any other box's.
        public static void BeaconRemoved(Guid id) => Store?.SetBeaconPresent(id, false);

        public static void Close()
        {
            Store = null;
            _loadedFrom = null;
        }
    }
}
