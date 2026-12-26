using System;

namespace RefinedStorageControl.Logistics
{
    // Host-issued approval for delivery into one destination buffer. The caller
    // must resolve a current approval and independently validate dock authority.
    public sealed class DockRouteApproval
    {
        public Guid WorldId { get; }
        public Guid ApprovalId { get; }
        public Guid SourceDockId { get; }
        public Guid DestinationDockId { get; }

        public DockRouteApproval(Guid worldId, Guid approvalId, Guid sourceDockId, Guid destinationDockId)
        {
            if (worldId == Guid.Empty || approvalId == Guid.Empty ||
                sourceDockId == Guid.Empty || destinationDockId == Guid.Empty)
                throw new ArgumentException("Route approval requires world, approval and placed dock identities.");
            if (sourceDockId == destinationDockId)
                throw new ArgumentException("A route requires two distinct docks.", nameof(destinationDockId));

            WorldId = worldId;
            ApprovalId = approvalId;
            SourceDockId = sourceDockId;
            DestinationDockId = destinationDockId;
        }

        public bool Matches(Guid worldId, Guid approvalId, Guid sourceDockId, Guid destinationDockId) =>
            WorldId == worldId && ApprovalId == approvalId &&
            SourceDockId == sourceDockId && DestinationDockId == destinationDockId;
    }
}
