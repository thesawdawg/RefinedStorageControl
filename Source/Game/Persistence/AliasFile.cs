using System;
using HarmonyLib;
using RefinedStorageControl.Core;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Persistence
{
    internal static class AliasFile
    {
        private static string _loadedFrom;
        public static ContainerAliases Store { get; private set; } = new ContainerAliases();
        public static void Load()
        {
            Store = new ContainerAliases(); _loadedFrom = null;
            if (!ConnectionManager.Instance.IsServer) return;
            _loadedFrom = RscSaveFile.PathFor("aliases.dat");
            if (RscSaveFile.TryLoad(_loadedFrom, ContainerAliases.Read, "container aliases", out var store)) Store = store;
        }
        public static void SaveIfNeeded()
        {
            if (_loadedFrom == null || !Store.Dirty || !ConnectionManager.Instance.IsServer
                || !string.Equals(_loadedFrom, RscSaveFile.PathFor("aliases.dat"), StringComparison.OrdinalIgnoreCase)) return;
            if (RscSaveFile.Write(_loadedFrom, Store.Write, "container aliases")) Store.Dirty = false;
        }
        public static void Removed(Vector3i pos) => Store.Remove(PositionKey.Pack(pos.x, pos.y, pos.z));
    }

    // Native removal/addition, not unload, ends a container's alias identity.
    [HarmonyPatch(typeof(BlockCompositeTileEntity), nameof(BlockCompositeTileEntity.OnBlockRemoved))]
    internal static class ContainerAliasRemovedPatch
    {
        private static void Prefix(Vector3i _blockPos, BlockValue _blockValue)
        { if (ConnectionManager.Instance.IsServer && !_blockValue.ischild) AliasFile.Removed(_blockPos); }
    }
    [HarmonyPatch(typeof(BlockCompositeTileEntity), nameof(BlockCompositeTileEntity.OnBlockAdded))]
    internal static class ContainerAliasAddedPatch
    {
        private static void Prefix(Vector3i _blockPos, BlockValue _blockValue)
        { if (ConnectionManager.Instance.IsServer && !_blockValue.ischild) AliasFile.Removed(_blockPos); }
    }
}
