using System;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Persistence
{
    /// <summary>Keeps what players chose for stations at a terminal in the host's save.</summary>
    internal static class StationFile
    {
        private const string FileName = "stations.dat";
        private static string _path;

        /// <summary>The current world's choices. Empty in other players' games, which never change a station themselves.</summary>
        public static StationMarks Marks { get; private set; } = new StationMarks();

        /// <summary>Loads the current world's file.</summary>
        public static void Load()
        {
            Marks = new StationMarks();
            _path = null;
            if (!ConnectionManager.Instance.IsServer)
                return;
            _path = RscSaveFile.PathFor(FileName);
            if (RscSaveFile.TryLoad(_path, StationMarks.Read, "stations", out var marks))
                Marks = marks;
        }

        /// <summary>Saves with the world.</summary>
        public static void SaveIfNeeded()
        {
            if (_path == null || !Marks.Dirty || !ConnectionManager.Instance.IsServer
                || !string.Equals(_path, RscSaveFile.PathFor(FileName), StringComparison.OrdinalIgnoreCase))
                return;
            if (RscSaveFile.Write(_path, Marks.Write, "stations"))
                Marks.Dirty = false;
        }
    }
}
