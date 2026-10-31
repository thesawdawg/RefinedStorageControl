using System;
using RefinedStorageControl.Stock;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class StockTargetFile
    {
        private static string _path;
        private static bool _backup;
        public static StockTargetStore Store { get; private set; }
        public static string Error { get; private set; }
        public static void Load()
        {
            Close();
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            _path = RscSaveFile.PathFor("stocktargets.dat");
            try
            {
                Store = StockTargetFiles.Read(_path, DiskFile.Store.WorldId, out _backup, RscLog.Warning);
                if (_backup) RscLog.Warning("Keep-stock plans loaded from metadata backup; primary preserved until explicit edit/save.");
            }
            catch (Exception e) { Error = "Keep-stock plans unavailable; preserve primary, backup and candidate files. Normal storage remains available."; RscLog.Error(Error + " " + e.Message); }
        }
        public static void SaveIfNeeded()
        {
            if (!ConnectionManager.Instance.IsServer || Store == null || !Store.Dirty || _path == null
                || DiskFile.Store?.WorldId != Store.World || !string.Equals(_path, RscSaveFile.PathFor("stocktargets.dat"), StringComparison.OrdinalIgnoreCase)) return;
            try { StockTargetFiles.Write(_path, Store, _backup); Store.Dirty = false; _backup = false; Error = null; }
            catch (Exception e) { Error = "Keep-stock save failed; preserve primary, backup and candidate files."; RscLog.Error(Error + " " + e.Message); }
        }
        public static void Close() { Store = null; _path = null; _backup = false; Error = null; }
    }
}
