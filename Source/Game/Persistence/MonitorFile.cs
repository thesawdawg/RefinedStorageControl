using System;
using RefinedStorageControl.Core;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Persistence
{
    /// <summary>Keeps what players chose for each monitor in the host's save. The page is in the block itself.</summary>
    internal static class MonitorFile
    {
        private const string FileName = "monitors.dat";
        private static string _path;
        private static MonitorSetups _setups = new MonitorSetups();

        /// <summary>Loads the current world's file. Other players' games have none.</summary>
        public static void Load()
        {
            _setups = new MonitorSetups();
            _path = null;
            if (!ConnectionManager.Instance.IsServer)
                return;
            _path = RscSaveFile.PathFor(FileName);
            if (RscSaveFile.TryLoad(_path, MonitorSetups.Read, "monitor setups", out var setups))
                _setups = setups;
        }

        /// <summary>Saves with the world.</summary>
        public static void SaveIfNeeded()
        {
            if (_path == null || !_setups.Dirty || !ConnectionManager.Instance.IsServer
                || !string.Equals(_path, RscSaveFile.PathFor(FileName), StringComparison.OrdinalIgnoreCase))
                return;
            if (RscSaveFile.Write(_path, _setups.Write, "monitor setups"))
                _setups.Dirty = false;
        }

        /// <summary>Returns the setup of one monitor block.</summary>
        public static MonitorSetup Get(Vector3i pos) => _setups.Get(Key(pos));

        /// <summary>Replaces the setup of one monitor block. The default one forgets it.</summary>
        public static void Set(Vector3i pos, MonitorSetup setup) => _setups.Set(Key(pos), setup);

        private static long Key(Vector3i pos) => PositionKey.Pack(pos.x, pos.y, pos.z);
    }
}
