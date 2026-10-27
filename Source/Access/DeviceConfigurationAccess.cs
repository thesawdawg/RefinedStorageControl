using System.Collections.Generic;

namespace RefinedStorageControl.Access
{
    // Device-wide edits affect every installed disk, so every ACL must agree.
    // A missing ACL list represents unavailable authority data, not an empty cabinet.
    public static class DeviceConfigurationAccess
    {
        public static bool Allows(string user, bool canBuild, IEnumerable<DigitalAcl> disks)
        {
            if (string.IsNullOrEmpty(user) || !canBuild || disks == null) return false;
            foreach (var acl in disks)
                if (acl == null || !acl.Has(user, DigitalPermission.Configure)) return false;
            return true;
        }
    }
}
