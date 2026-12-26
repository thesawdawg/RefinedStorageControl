using System;
using RefinedStorageControl.Logistics;
using static Harness;

internal static class DockRouteApprovalTests
{
    public static void Run()
    {
        var world = Guid.NewGuid();
        var approvalId = Guid.NewGuid();
        var source = Guid.NewGuid();
        var destination = Guid.NewGuid();
        var approval = new DockRouteApproval(world, approvalId, source, destination);

        Check(approval.Matches(world, approvalId, source, destination), "Matching route approval");
        Check(!approval.Matches(world, approvalId, destination, source), "Approval is directional");
        Check(!approval.Matches(Guid.NewGuid(), approvalId, source, destination), "Foreign world rejected");
        Check(!approval.Matches(world, Guid.NewGuid(), source, destination), "Old approval cannot match a new approval");
        Check(!approval.Matches(world, approvalId, Guid.NewGuid(), destination), "Replacement source rejected");
        Check(!approval.Matches(world, approvalId, source, Guid.NewGuid()), "Replacement destination rejected");

        Reject<ArgumentException>(() => new DockRouteApproval(Guid.Empty, approvalId, source, destination), "World required");
        Reject<ArgumentException>(() => new DockRouteApproval(world, Guid.Empty, source, destination), "Approval ID required");
        Reject<ArgumentException>(() => new DockRouteApproval(world, approvalId, Guid.Empty, destination), "Source required");
        Reject<ArgumentException>(() => new DockRouteApproval(world, approvalId, source, Guid.Empty), "Destination required");
        Reject<ArgumentException>(() => new DockRouteApproval(world, approvalId, source, source), "Self route rejected");
    }
}
