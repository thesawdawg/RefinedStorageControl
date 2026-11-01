using System;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.Game.Persistence
{
    // Contribution receipts are replay boundaries. No backup fallback or fresh reset on damage.
    internal static class SupplyBoardFile
    {
        private static string _path;
        public static SupplyBoardStore Store { get; private set; }
        public static string Error { get; private set; }
        public static void Load()
        {
            Close(); if (!ConnectionManager.Instance.IsServer || DiskFile.Store == null) return;
            _path = RscSaveFile.PathFor("supplyboards.dat");
            try { Store = SupplyBoardFiles.Read(_path, DiskFile.Store.WorldId); }
            catch (Exception e) { Fail(e); }
        }
        public static SupplyBoardStore Require()
        {
            if (Store == null || Error != null || !ConnectionManager.Instance.IsServer || Store.World != DiskFile.Store?.WorldId
                || _path != RscSaveFile.PathFor("supplyboards.dat"))
                throw new InvalidOperationException(Error ?? "Supply boards unavailable in this world.");
            return Store;
        }
        public static void Commit()
        {
            var store = Require();
            try { SupplyBoardFiles.Write(_path, store); }
            catch (Exception e) { Fail(e); throw new InvalidOperationException(Error, e); }
        }
        public static void SaveIfNeeded()
        { if (Store?.Dirty == true && Error == null) try { Commit(); } catch (Exception) { } }
        public static void Archive(Guid controller)
        {
            if (Store == null || Error != null) return;
            try { if (Require().Archive(controller)) Commit(); }
            catch (Exception e) { Fail(e); }
        }
        private static void Fail(Exception e)
        { Error = "Supply boards paused; preserve supplyboards.dat and all generations/candidates. No receipt rollback or automatic refund."; RscLog.Error(Error + " " + e.Message); }
        public static void Close() { Store = null; Error = null; _path = null; }
    }
}
