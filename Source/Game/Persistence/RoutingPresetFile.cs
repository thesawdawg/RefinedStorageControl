using System;
using RefinedStorageControl.Routing;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class RoutingPresetFile
    {
        private static string _path;
        private static bool _backup;
        public static RoutingPresetStore Store { get; private set; }
        public static string Error { get; private set; }
        public static void Load()
        {
            Close();
            if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            _path = RscSaveFile.PathFor("presets.dat");
            try
            {
                Store = RoutingPresetFiles.Read(_path, DiskFile.Store.WorldId, out _backup, RscLog.Warning);
                if (_backup) RscLog.Warning("Routing presets loaded from backup; original primary retained until explicit edit/save.");
            }
            catch (Exception e)
            { Error = "Routing presets unavailable; preserve primary, backup and candidate files. Normal storage remains available."; RscLog.Error(Error + " " + e.Message); }
        }
        public static void SaveIfNeeded()
        {
            if (!ConnectionManager.Instance.IsServer || Store == null || !Store.Dirty || _path == null
                || DiskFile.Store?.WorldId != Store.World || !string.Equals(_path, RscSaveFile.PathFor("presets.dat"), StringComparison.OrdinalIgnoreCase)) return;
            try { RoutingPresetFiles.Write(_path, Store, _backup); Store.Dirty = false; _backup = false; Error = null; }
            catch (Exception e) { Error = "Routing preset save failed; preserve primary, backup and candidate files."; RscLog.Error(Error + " " + e.Message); }
        }
        public static void Close() { Store = null; _path = null; _backup = false; Error = null; }
    }
}
