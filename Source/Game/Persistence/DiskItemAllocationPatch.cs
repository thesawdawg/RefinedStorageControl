using System.Collections.Generic;
using HarmonyLib;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Game.Persistence
{
    [HarmonyPatch(typeof(ItemClass), nameof(ItemClass.assignLeftOverItems))]
    internal static class DiskItemAllocationPatch
    {
        private static void Prefix(List<ItemClass> _unassignedItems)
        {
            int deferred = DiskItemAllocation.Defer(_unassignedItems, item => item.GetItemName());
            RscLog.Out("Item ID compatibility: deferred " + deferred
                + " unmapped RSC disks after native items/modifiers; recorded IDs unchanged.");
        }
    }
}
