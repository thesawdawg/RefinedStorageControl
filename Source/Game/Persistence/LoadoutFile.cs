using System;
using RefinedStorageControl.Config;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class LoadoutFile
    {
        private static string _loadedFrom;
        private static bool _loadedBackup;
        public static LoadoutStore Store { get; private set; }
        public static string Error { get; private set; }
        public static void Load()
        {
            Store = null; _loadedFrom = null; Error = null; _loadedBackup = false;
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            _loadedFrom = RscSaveFile.PathFor("loadouts.dat");
            var settings = RscSettings.Current;
            try
            {
                Store = LoadoutFiles.Read(_loadedFrom, DiskFile.Store.WorldId, settings.MaxLoadoutsPerPlayer,
                    settings.MaxLoadoutLines, out _loadedBackup, RscLog.Warning);
                if (_loadedBackup) RscLog.Warning("Loadout profiles loaded from backup; primary retained until an explicit edit/save.");
            }
            catch (Exception e)
            { Error = "Loadout profiles unavailable; preserve primary, backup and temporary files. Normal storage is unaffected."; RscLog.Error(Error + " " + e.Message); }
        }

        public static void SaveIfNeeded()
        {
            if (_loadedFrom == null || Store == null || !Store.Dirty || !ConnectionManager.Instance.IsServer
                || DiskFile.Store == null || Store.WorldId != DiskFile.Store.WorldId
                || !string.Equals(_loadedFrom, RscSaveFile.PathFor("loadouts.dat"), StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                LoadoutFiles.Write(_loadedFrom, Store, _loadedBackup);
                Store.Dirty = false; _loadedBackup = false; Error = null;
            }
            catch (Exception e)
            { Error = "Loadout save failed; preserve primary, backup and temporary files."; RscLog.Error(Error + " " + e.Message); }
        }

        public static void Close() { Store = null; _loadedFrom = null; Error = null; _loadedBackup = false; }
    }
}
