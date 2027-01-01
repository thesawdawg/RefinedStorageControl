using System;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Persistence
{
    /// <summary>Keeps the groups of the Power Panels, and what they hold off, in the host's save.</summary>
    internal static class PanelFile
    {
        private const string FileName = "power-panels.dat";
        private static string _path;

        /// <summary>The current world's board. It is empty in other players' games, which never switch anything themselves.</summary>
        public static PanelBoard Board { get; private set; } = new PanelBoard();

        /// <summary>Loads the current world's file.</summary>
        public static void Load()
        {
            Board = new PanelBoard();
            _path = null;
            if (!ConnectionManager.Instance.IsServer)
                return;
            _path = RscSaveFile.PathFor(FileName);
            if (RscSaveFile.TryLoad(_path, PanelBoard.Read, "power panels", out var board))
                Board = board;
        }

        /// <summary>Saves with the world.</summary>
        public static void SaveIfNeeded()
        {
            if (_path == null || !Board.Dirty || !ConnectionManager.Instance.IsServer
                || !string.Equals(_path, RscSaveFile.PathFor(FileName), StringComparison.OrdinalIgnoreCase))
                return;
            if (RscSaveFile.Write(_path, Board.Write, "power panels"))
                Board.Dirty = false;
        }
    }
}
