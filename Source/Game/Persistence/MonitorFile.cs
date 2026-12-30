using System;
using RefinedStorageControl.Core;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Persistence
{
    /// <summary>Keeps the items that players pinned to monitors in the host's save. The page is in the block itself.</summary>
    internal static class MonitorFile
    {
        private const string FileName = "monitors.dat";
        private static string _path;
        private static MonitorPins _pins = new MonitorPins();

        /// <summary>Loads the current world's file. Other players' games have none.</summary>
        public static void Load()
        {
            _pins = new MonitorPins();
            _path = null;
            if (!ConnectionManager.Instance.IsServer)
                return;
            _path = RscSaveFile.PathFor(FileName);
            if (RscSaveFile.TryLoad(_path, MonitorPins.Read, "pinned items", out var pins))
                _pins = pins;
        }

        /// <summary>Saves with the world.</summary>
        public static void SaveIfNeeded()
        {
            if (_path == null || !_pins.Dirty || !ConnectionManager.Instance.IsServer
                || !string.Equals(_path, RscSaveFile.PathFor(FileName), StringComparison.OrdinalIgnoreCase))
                return;
            if (RscSaveFile.Write(_path, _pins.Write, "pinned items"))
                _pins.Dirty = false;
        }

        /// <summary>Returns the items pinned to one monitor block.</summary>
        public static string[] Get(Vector3i pos) => _pins.Get(Key(pos));

        /// <summary>Replaces the items pinned to one monitor block. No items forget it.</summary>
        public static void Set(Vector3i pos, string[] names) => _pins.Set(Key(pos), names);

        private static long Key(Vector3i pos) => PositionKey.Pack(pos.x, pos.y, pos.z);
    }
}
