using System;

namespace RefinedStorageControl.Routing
{
    public static class CabinetRecoveryPolicy
    {
        public static bool MayDeliver(CabinetMutation action, bool success, bool hasItem, bool isDisk,
            Guid? disk, Guid? itemWorld, Guid hostWorld, bool recordExists, bool installed)
        {
            if (hostWorld == Guid.Empty || hasItem != isDisk) return false;
            if (action == CabinetMutation.Insert)
            {
                if (success) return !hasItem;
                if (!hasItem || !isDisk) return false;
                // Return an original rejected blank/foreign/missing carrier, but never another installed local disk.
                return !(disk.HasValue && itemWorld == hostWorld && installed);
            }
            if (action != CabinetMutation.Remove) return false;
            if (!success) return !hasItem;
            return hasItem && isDisk && disk.HasValue && disk.Value != Guid.Empty && hostWorld != Guid.Empty
                && itemWorld == hostWorld && recordExists && !installed;
        }
        public static bool SameCustody(long recorded, long? current) => recorded >= 0 && current.HasValue && current.Value == recorded;
        public static bool CustodyAllows(long recorded, bool recordExists, long? current) => recordExists
            ? SameCustody(recorded, current) : recorded == -1;
        public static bool SavedCustodyAllows(long recorded, bool recordExists, long? current) => recordExists
            ? recorded >= 0 && current.HasValue && current.Value == 0 : recorded == -1;
    }
}
