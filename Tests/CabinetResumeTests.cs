using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using static Harness;

internal static class CabinetResumeTests
{
    private static readonly byte[] Before = { 1, 8 }, Removed = { 0, 8 }, KeyBytes = { 4, 6 };
    public static void Run()
    {
        Guid world = Guid.NewGuid(), epoch = Guid.NewGuid(), disk = Guid.NewGuid(), connection = Guid.NewGuid(), reconnect = Guid.NewGuid();
        var stream = new MemoryStream(); var log = new TransferRecoveryLog(stream, world, 8L << 20, stream.Flush);
        var client = new ClientTransferEvidence(log, "alice");
        string insertDetail = "slot=2;disk=" + Guid.Empty.ToString("N") + ";";
        string removeDetail = "slot=2;disk=" + disk.ToString("N") + ";target=;perms=0";
        client.Prepare(epoch, 1, "CabinetInsert", Request(KeyBytes, 0, insertDetail), Before);
        Check(client.CabinetCandidate(epoch, Before) == null, "Prepared-only cabinet evidence never authorizes recovery.");
        client.SourceObserved(epoch, 1, "CabinetInsert", Removed);
        var insert = client.CabinetCandidate(epoch, Removed);
        Check(insert != null && insert.Action == CabinetMutation.Insert && insert.SourceSlot == 0 && insert.CabinetSlot == 2
            && insert.InsertKey.Value.ToArray().SequenceEqual(KeyBytes) && insert.Disk == Guid.Empty, "Insertion metadata reconstructs only its original disk exchange guard.");
        Check(insert.X == 1 && insert.Y == 2 && insert.Z == 3 && insert.Id == 1 && insert.Epoch == epoch, "Cabinet position and request identity remain exact.");
        Check(client.CabinetCandidate(epoch, Before) == null, "A native save that restored the uploaded disk blocks reply recovery.");
        Check(client.CabinetCandidate(epoch, new byte[] { 0, 7 }) == null, "Legitimate bag changes conservatively block recovery too.");
        Check(client.ResumeCandidate(epoch, Removed) == null, "Cabinet source evidence cannot construct a terminal delivery guard.");
        Check(insert.Guard().Matches(epoch, 1, CabinetMutation.Insert, false, new ItemKey(KeyBytes), null, true), "A rejected insertion can return the exact uploaded disk.");
        Check(!insert.Guard().Matches(epoch, 1, CabinetMutation.Insert, false, new ItemKey(new byte[] { 7 }), null, true), "A replacement disk cannot masquerade as the rejected upload.");
        Check(insert.Guard().TryConsume(epoch, 1, CabinetMutation.Insert, true, null, null, false), "Successful insertion resumes only its no-item acknowledgement.");
        var reload = new MemoryStream(); var bytes = stream.ToArray(); reload.Write(bytes, 0, bytes.Length);
        var reopened = new ClientTransferEvidence(new TransferRecoveryLog(reload, world, 8L << 20, reload.Flush), "alice");
        Check(reopened.CabinetCandidate(epoch, Removed)?.CabinetSlot == 2, "Client restart preserves the original cabinet prepare metadata without a format migration.");
        client.ReplyObserved(epoch, 1, "CabinetInsert", new byte[] { 1 }, Removed);
        Check(client.CabinetCandidate(epoch, Removed) == null, "Reply-observed but uncertain cabinet delivery cannot be resumed.");
        client.AppliedObserved(epoch, 1, "CabinetInsert", Removed);
        Check(client.CabinetCandidate(epoch, Removed) == null, "An application-observed acknowledgement cannot be delivered again.");

        var remove = Candidate("CabinetRemove", null, -1, removeDetail, Before, Before);
        Check(remove != null && remove.Action == CabinetMutation.Remove && remove.Disk == disk && !remove.InsertKey.HasValue,
            "Removal binds the selected disk id and unchanged original bag.");
        Check(!remove.Guard().Matches(remove.Epoch, 1, CabinetMutation.Remove, true, new ItemKey(KeyBytes), Guid.NewGuid(), true), "Removal cannot deliver another disk with the same tier.");
        Check(remove.Guard().Matches(remove.Epoch, 1, CabinetMutation.Remove, true, new ItemKey(KeyBytes), disk, true), "Removal accepts only the originally selected disk.");
        Check(Candidate("CabinetRemove", null, -1, removeDetail, Before, Removed) == null, "Remove must not claim it removed a backpack source.");
        Check(Candidate("CabinetInsert", KeyBytes, 0, insertDetail, Before, Before) == null, "Insert must observe a changed backpack source.");
        Check(Candidate("CabinetInsert", null, 0, insertDetail, Before, Removed) == null, "Insertion needs its original exact key.");
        Check(Candidate("CabinetRemove", KeyBytes, -1, removeDetail, Before, Before) == null, "Removal metadata cannot upload an unrelated item key.");
        Check(Candidate("CabinetRemove", null, 0, removeDetail, Before, Before) == null, "Removal cannot pretend it uploaded a backpack slot.");
        Check(Candidate("CabinetInsert", KeyBytes, -1, insertDetail, Before, Removed) == null, "Insertion source slot must be valid.");
        Check(Candidate("CabinetInsert", KeyBytes, 0, insertDetail, Before, Removed, 2) == null, "Disk recovery is exactly one item, never a stack of carriers.");
        Check(Candidate("CabinetRemove", null, -1, "slot=2;disk=bad;target=;perms=0", Before, Before) == null, "Malformed disk ids never grant recovery.");
        Check(Candidate("CabinetRemove", null, -1, "slot=2;disk=" + Guid.Empty.ToString("N") + ";target=;perms=0", Before, Before) == null, "Removal needs a nonempty selected disk id.");
        Check(Candidate("CabinetRemove", null, -1, removeDetail.Replace("slot=2", "slot=6"), Before, Before) == null, "Out-of-range cabinet slots are refused.");
        Check(Candidate("CabinetRemove", null, -1, removeDetail.Replace("target=;", "target=bob;"), Before, Before) == null, "Unexpected action metadata cannot masquerade as a removal.");
        Check(Candidate("CabinetRemove", null, -1, removeDetail.Replace("perms=0", "perms=15"), Before, Before) == null, "Permission mutations are never reconstructed as disk removal.");
        Check(Candidate("CabinetInsert", KeyBytes, 0, "slot=-1;disk=" + Guid.Empty.ToString("N") + ";", Before, Removed) != null, "Automatic cabinet slot selection retains its original insert semantics.");
        Check(Candidate("CabinetTransfer", null, -1, removeDetail, Before, Before) == null, "Ownership acknowledgement replay remains outside supported recovery.");
        Check(Candidate("CabinetSetPermissions", null, -1, removeDetail, Before, Before) == null, "Allowlist mutation replay remains unsupported.");

        Check(CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, true, true, true, disk, world, world, true, false), "A removed live local disk that remains uninstalled may be delivered.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, true, true, true, disk, world, world, false, false), "Destroyed/missing disk records cannot be resurrected.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, true, true, true, disk, world, world, true, true), "A reinstalled disk cannot be duplicated through old recovery.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, true, true, true, disk, Guid.NewGuid(), world, true, false), "A removed carrier must belong to the current world.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, true, true, true, null, world, world, true, false), "A successful removal cannot turn into a blank disk.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, true, false, false, null, null, world, true, false), "Successful removal requires a disk payload.");
        Check(CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, false, false, false, null, null, world, false, false), "Denied removal resumes only a no-item result.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Remove, false, true, true, disk, world, world, true, false), "A denied removal cannot smuggle a disk payload.");
        Check(CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, true, false, false, null, null, world, true, true), "Successful insertion needs no disk returned and never repeats installation.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, true, true, true, disk, world, world, true, true), "Successful insertion cannot also return its carrier.");
        Check(CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, false, true, true, null, null, world, false, false), "A rejected original blank disk may return unchanged.");
        Check(CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, false, true, true, disk, Guid.NewGuid(), world, false, false), "A rejected foreign-world carrier returns unchanged without importing its contents.");
        Check(CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, false, true, true, disk, world, world, false, false), "A rejected destroyed-record carrier returns unchanged without recreating its record.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, false, true, true, disk, world, world, true, true), "An already installed local carrier cannot be reissued.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Transfer, true, false, false, null, null, world, false, false), "Recovery policy never changes ownership.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, false, true, true, null, null, Guid.Empty, false, false), "Missing host-world authority cannot grant an original disk return.");
        Check(!CabinetRecoveryPolicy.MayDeliver(CabinetMutation.Insert, false, true, false, null, null, world, false, false), "Non-disk payloads cannot pass the server delivery policy.");

        var store = new DiskStore(world); var record = store.Create(DiskTier.K1, "alice");
        long createdVersion = store.CustodyVersion(record.Id).Value;
        store.Install(12, 0, record.Id);
        Check(store.CustodyVersion(record.Id) > createdVersion, "Installing a disk advances host-memory custody.");
        store.Uninstall(12, 0); long removedVersion = store.CustodyVersion(record.Id).Value;
        Check(CabinetRecoveryPolicy.SameCustody(removedVersion, store.CustodyVersion(record.Id)), "An unchanged removed record matches its captured custody stamp.");
        store.Install(12, 0, record.Id); store.Uninstall(12, 0);
        Check(!store.FindCabinet(record.Id).HasValue && !CabinetRecoveryPolicy.SameCustody(removedVersion, store.CustodyVersion(record.Id)),
            "Install-then-remove cycles cannot revive an old recovery entitlement merely by ending uninstalled.");
        long beforeRemoval = store.CustodyVersion(record.Id).Value;
        store.Install(13, 0, record.Id); long installedVersion = store.CustodyVersion(record.Id).Value;
        store.RemoveCabinet(13);
        Check(store.CustodyVersion(record.Id) > installedVersion && !CabinetRecoveryPolicy.SameCustody(beforeRemoval, store.CustodyVersion(record.Id)), "Cabinet destruction/removal changes every contained disk's custody.");
        var savedStore = new MemoryStream(); var writer = new BinaryWriter(savedStore);
        DiskStoreSerializer.Write(writer, store); writer.Flush(); var serialized = savedStore.ToArray(); savedStore.Position = 0;
        var restoredStore = DiskStoreSerializer.Read(new BinaryReader(savedStore));
        Check(restoredStore.WorldId == world && restoredStore.RuntimeId != store.RuntimeId && restoredStore.Get(record.Id) != null,
            "Reload preserves durable disk identity but creates a new runtime authority token.");
        var secondSave = new MemoryStream(); var secondWriter = new BinaryWriter(secondSave); DiskStoreSerializer.Write(secondWriter, restoredStore); secondWriter.Flush();
        Check(serialized.SequenceEqual(secondSave.ToArray()), "Custody stamps do not change the existing disk save format or serialized contents.");
        store.Destroy(record.Id);
        Check(!store.CustodyVersion(record.Id).HasValue, "Destroyed disk records have no valid custody stamp.");
        Check(!CabinetRecoveryPolicy.SameCustody(removedVersion, store.CustodyVersion(record.Id)), "Destruction permanently invalidates the old captured stamp.");
        Check(!CabinetRecoveryPolicy.SameCustody(-1, null) && !CabinetRecoveryPolicy.SameCustody(-1, -1), "Unknown/invalid stamps can never match each other into recovery authority.");
        Check(!CabinetRecoveryPolicy.CustodyAllows(removedVersion, false, null), "A record destroyed after a cached reply cannot become a newly missing-carrier refund.");
        Check(CabinetRecoveryPolicy.CustodyAllows(-1, false, null), "An originally missing carrier remains the exact rejected upload, without any disk record restoration.");
        Check(!CabinetRecoveryPolicy.CustodyAllows(-1, true, null), "An existing disk with unavailable/exhausted custody history fails closed.");

        var cache = new LiveReplyCache();
        var host = new RecoveryRecord("alice", epoch, 1, true, "CabinetRemove", Array.Empty<byte>());
        Check(cache.Remember("alice", epoch, 1, "CabinetRemove", connection, new byte[] { 1 }), "Cabinet exchanges share the bounded reply cache.");
        Check(!cache.TryClaim("alice", epoch, 1, "Take", reconnect, false, host, out _), "A cabinet payload cannot be claimed through a terminal operation.");
        Check(cache.TryClaim("alice", epoch, 1, "CabinetRemove", reconnect, false, host, out _), "An authenticated reconnect claims one original cabinet result.");
        Check(!cache.TryClaim("alice", epoch, 1, "CabinetRemove", Guid.NewGuid(), false, host, out _), "Further reconnects cannot grant another disk.");
        Check(!cache.Remember("alice", epoch, 1, "CabinetRemove", connection, new byte[] { 2 }), "Re-caching the same exchange cannot reset its consumed grant.");
        Check(cache.Remember("alice", epoch, 2, "Store", reconnect, new byte[] { 3 }), "Terminal and cabinet exchanges use one shared user/epoch high-water cursor.");
        Check(!cache.TryClaim("alice", epoch, 1, "CabinetRemove", Guid.NewGuid(), false, host, out _), "Newer terminal work cannot substitute for an old disk exchange.");
        Check(!new LiveReplyCache().TryClaim("alice", epoch, 1, "CabinetRemove", reconnect, false, host, out _), "Host restart grants no disk reconstruction from an outcome alone.");
        int inBag = 0, installed = 0;
        var one = remove.Guard();
        for (int i = 0; i < 3; i++) if (one.TryConsume(remove.Epoch, 1, CabinetMutation.Remove, true, new ItemKey(KeyBytes), disk, true)) inBag++;
        Check(inBag == 1 && installed == 0, "Repeated recovered acknowledgements conserve the one removed disk without another uninstall.");
    }
    private static CabinetResumeCandidate Candidate(string operation, byte[] key, int slot, string detail, byte[] before, byte[] after, int count = 1)
    {
        var memory = new MemoryStream(); var epoch = Guid.NewGuid();
        var client = new ClientTransferEvidence(new TransferRecoveryLog(memory, Guid.NewGuid(), 8L << 20, memory.Flush), "alice");
        client.Prepare(epoch, 1, operation, Request(key, slot, detail, count), before); client.SourceObserved(epoch, 1, operation, after);
        return client.CabinetCandidate(epoch, after);
    }
    private static byte[] Request(byte[] key, int slot, string detail, int count = 1)
    {
        using (var memory = new MemoryStream())
        {
            var w = new BinaryWriter(memory); w.Write(1); w.Write(1); w.Write(2); w.Write(3); w.Write(count); w.Write(slot);
            w.Write(key?.Length ?? 0); if (key != null) w.Write(key); w.Write(detail); w.Flush(); return memory.ToArray();
        }
    }
}
