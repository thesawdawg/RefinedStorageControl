using System;
using RefinedStorageControl.Access;
using static Harness;

internal static class DeviceConfigurationAccessTests
{
    public static void Run()
    {
        var empty = Array.Empty<DigitalAcl>();
        Check(DeviceConfigurationAccess.Allows("alice", true, empty), "Native builders can configure interfaces and empty cabinets.");
        Check(!DeviceConfigurationAccess.Allows("alice", false, empty), "An empty cabinet does not bypass native claim permission.");
        Check(!DeviceConfigurationAccess.Allows(null, true, empty), "An unknown actor cannot configure a device.");
        Check(!DeviceConfigurationAccess.Allows("alice", true, null), "Unavailable disk authority fails closed.");
        var owned = new DigitalAcl("alice");
        var shared = new DigitalAcl("bob");
        var disks = new[] { owned, shared };
        Check(!DeviceConfigurationAccess.Allows("alice", true, disks), "Ownership of one disk grants no cabinet-wide edit authority.");
        shared.Set("bob", "alice", DigitalPermission.Deposit | DigitalPermission.Withdraw | DigitalPermission.Craft);
        Check(!DeviceConfigurationAccess.Allows("alice", true, disks), "Storage and crafting grants do not grant routing configuration.");
        shared.Set("bob", "alice", DigitalPermission.Configure);
        Check(DeviceConfigurationAccess.Allows("alice", true, disks), "Configure on every installed disk allows shared settings edits.");
        Check(!DeviceConfigurationAccess.Allows("alice", false, disks), "Digital Configure cannot bypass a native claim denial.");
        shared.Set("bob", "alice", DigitalPermission.None);
        Check(!DeviceConfigurationAccess.Allows("alice", true, disks), "Revoking a grant denies the next edit using current ACLs.");
        Check(!DeviceConfigurationAccess.Allows("alice", true, new[] { owned, null }), "A missing installed disk record fails closed.");
        Check(!DeviceConfigurationAccess.Allows("alice", true, new[] { new DigitalAcl(null) }), "An ownerless installed disk grants no configuration authority.");
        var six = new[] { owned, owned, owned, owned, owned, new DigitalAcl("other") };
        Check(!DeviceConfigurationAccess.Allows("alice", true, six), "The final cabinet slot must also authorize the actor.");
    }
}
