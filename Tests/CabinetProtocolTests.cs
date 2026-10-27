using System;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using static Harness;

internal static class CabinetProtocolTests
{
    public static void Run()
    {
        var epoch = Guid.NewGuid(); var disk = Guid.NewGuid(); var other = Guid.NewGuid();
        var key = new ItemKey(new byte[] { 1, 4, 9 });
        var changed = new ItemKey(new byte[] { 2, 4, 9 });
        var insert = new CabinetReplyGuard(epoch, 1, CabinetMutation.Insert, key, Guid.Empty);
        Check(!insert.TryConsume(other, 1, CabinetMutation.Insert, false, key, disk, true), "Prior-session cabinet returns cannot add a disk.");
        Check(!insert.TryConsume(epoch, 2, CabinetMutation.Insert, false, key, disk, true), "A cabinet result must acknowledge the pending request.");
        Check(!insert.TryConsume(epoch, 1, CabinetMutation.Remove, false, key, disk, true), "A remove reply cannot complete an insert.");
        Check(!insert.TryConsume(epoch, 1, CabinetMutation.Insert, false, changed, disk, true), "Refused insertion returns the exact original disk item state.");
        Check(!insert.TryConsume(epoch, 1, CabinetMutation.Insert, false, null, null, false), "Rejected inserts must return their disk, not merely clear pending state.");
        Check(!insert.TryConsume(epoch, 1, CabinetMutation.Insert, true, key, disk, true), "Successful insertion cannot return a second copy of the disk.");
        Check(insert.Matches(epoch, 1, CabinetMutation.Insert, false, key, disk, true) && !insert.Consumed,
            "A validated cabinet return may wait for the local player without consuming delivery.");
        Check(insert.TryConsume(epoch, 1, CabinetMutation.Insert, false, key, disk, true), "A refused insertion returns one disk.");
        Check(!insert.TryConsume(epoch, 1, CabinetMutation.Insert, false, key, disk, true), "Replayed cabinet replies cannot deliver another disk.");
        var accepted = new CabinetReplyGuard(epoch, 2, CabinetMutation.Insert, key, Guid.Empty);
        Check(accepted.TryConsume(epoch, 2, CabinetMutation.Insert, true, null, null, false), "Successful insertion is acknowledged without a returned item.");
        var remove = new CabinetReplyGuard(epoch, 3, CabinetMutation.Remove, null, disk);
        Check(!remove.TryConsume(epoch, 3, CabinetMutation.Remove, true, key, other, true), "Removal cannot deliver a replacement disk from the same slot.");
        Check(!remove.TryConsume(epoch, 3, CabinetMutation.Remove, true, key, disk, false), "A non-disk payload cannot satisfy a removal.");
        Check(!remove.TryConsume(epoch, 3, CabinetMutation.Remove, true, null, disk, true), "Empty item payloads cannot acknowledge a successful removal.");
        Check(remove.TryConsume(epoch, 3, CabinetMutation.Remove, true, key, disk, true), "Successful removal delivers the selected disk once.");
        Check(!remove.TryConsume(epoch, 3, CabinetMutation.Remove, true, key, disk, true), "Delayed duplicate removals cannot duplicate inventory.");
        var denied = new CabinetReplyGuard(epoch, 4, CabinetMutation.Remove, null, disk);
        Check(!denied.TryConsume(epoch, 4, CabinetMutation.Remove, false, key, disk, true), "Denied removal cannot carry a disk.");
        Check(denied.TryConsume(epoch, 4, CabinetMutation.Remove, false, null, null, false), "Permission/stale-selection rejection releases a pending removal without inventory change.");
        foreach (var action in new[] { CabinetMutation.SetPermissions, CabinetMutation.Transfer })
        {
            var edit = new CabinetReplyGuard(epoch, 5, action, null, disk);
            Check(!edit.TryConsume(epoch, 5, action, true, key, disk, true), "ACL and owner edits never authorize item delivery.");
            Check(edit.TryConsume(epoch, 5, action, true, null, null, false), "Metadata-only mutations receive a correlated acknowledgement.");
            Check(!edit.TryConsume(epoch, 5, action, true, null, null, false), "Replayed metadata acknowledgements cannot apply twice.");
        }
        Reject<ArgumentException>(() => new CabinetReplyGuard(epoch, 1, CabinetMutation.Insert, null, Guid.Empty), "Insertion requires its original item key.");
        Reject<ArgumentException>(() => new CabinetReplyGuard(epoch, 1, CabinetMutation.Remove, null, Guid.Empty), "Removal requires a current disk identity.");
        Reject<ArgumentException>(() => new CabinetReplyGuard(Guid.Empty, 1, CabinetMutation.Remove, null, disk), "Cabinet mutations need a session epoch.");
        Reject<ArgumentException>(() => new CabinetReplyGuard(epoch, 0, CabinetMutation.Remove, null, disk), "Queries cannot masquerade as mutation acknowledgements.");
        Reject<ArgumentException>(() => new CabinetReplyGuard(epoch, 1, (CabinetMutation)99, null, disk), "Unknown cabinet mutations cannot allocate delivery authority.");

        var host = new TransferRequestSequence();
        int backpackDisks = 1, installedDisks = 0;
        backpackDisks--;
        for (int i = 0; i < 3; i++) if (host.TryAccept(epoch, 1)) installedDisks++;
        Check(installedDisks == 1 && backpackDisks == 0, "Repeated blank-disk insertion requests create/install once.");
        var give = new CabinetReplyGuard(epoch, 2, CabinetMutation.Remove, null, disk);
        for (int i = 0; i < 3; i++) if (host.TryAccept(epoch, 2)) installedDisks--;
        for (int i = 0; i < 3; i++) if (give.TryConsume(epoch, 2, CabinetMutation.Remove, true, key, disk, true)) backpackDisks++;
        Check(installedDisks == 0 && backpackDisks == 1, "Repeated removal and return packets conserve the single disk.");
        Check(host.TryAccept(epoch, 3) && !host.TryAccept(epoch, 1), "Terminal and cabinet operations can share one increasing replay boundary.");
    }
}
