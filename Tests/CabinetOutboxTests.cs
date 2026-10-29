using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using static Harness;

internal static class CabinetOutboxTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var provider = new byte[32]; provider[0] = 9;
        var payload = new byte[] { 4, 8, 15, 16 }; int flushes = 0;
        var memory = new MemoryStream(); var outbox = new CabinetDeliveryOutbox(new TransferRecoveryLog(memory, world, 8L << 20, () => flushes++));
        var host = new RecoveryRecord("alice", epoch, 7, true, "CabinetRemove", Array.Empty<byte>());
        Check(!outbox.Stage("bob", epoch, 7, "CabinetRemove", payload, host), "Another user's host outcome cannot retain a restart entitlement.");
        Check(!outbox.Stage("alice", epoch, 7, "CabinetInsert", payload, host), "Operation identity must match the host outcome.");
        Check(!outbox.Stage("alice", epoch, 8, "CabinetRemove", payload, host), "A future request cannot borrow the old provider outcome.");
        Check(!outbox.Stage("alice", epoch, 7, "CabinetRemove", payload, new RecoveryRecord("alice", epoch, 7, false, "CabinetRemove", Array.Empty<byte>())), "An uncertain host intent does not authorize restart recovery.");
        Check(!outbox.Stage("alice", epoch, 7, "CabinetRemove", new byte[16385], host), "Retained reply bodies stay bounded to 16 KiB.");
        Check(outbox.Stage("alice", epoch, 7, "CabinetRemove", payload, host) && flushes == 2, "Exact reply is durably retained before normal send.");
        payload[0] = 99;
        Check(outbox.Find("alice", epoch, 7).Payload[0] == 4, "Retained bytes are independent of caller mutation.");
        Check(outbox.Pending.Length == 1 && !outbox.Find("alice", epoch, 7).HasCheckpoint, "A captured reply alone is not a saved provider proof.");
        Check(!outbox.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "Unsealed requests cannot grant delivery after restart.");
        Check(outbox.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 4, 8, 15, 16 }, host) && flushes == 2, "Repeated staging is idempotent without replacing the original reply.");
        Check(!outbox.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 1 }, host), "A different reply cannot overwrite an existing outbox request.");
        var unsealed = Reload(memory.ToArray(), world);
        Check(unsealed.Pending.Length == 1 && !unsealed.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "Host restart retains uncertainty for staged-only history.");
        Check(!outbox.Seal("alice", epoch, 7, new byte[31]), "A partial provider hash is not a checkpoint.");
        Check(outbox.Seal("alice", epoch, 7, provider) && flushes == 3, "A saved provider fingerprint is durably sealed.");
        Check(!outbox.Seal("alice", epoch, 7, new byte[32]), "Sealed fingerprints cannot be silently replaced with a later state.");
        var saved = Reload(memory.ToArray(), world);
        Check(saved.Find("alice", epoch, 7).HasCheckpoint && saved.Pending.Length == 0, "Reload preserves original payload plus exact saved checkpoint.");
        Check(!saved.ClaimSaved("alice", epoch, 7, "CabinetRemove", new byte[32], host, out _), "A changed or rolled-back provider snapshot refuses redelivery.");
        Check(!saved.ClaimSaved("bob", epoch, 7, "CabinetRemove", provider, host, out _), "Other players cannot claim a saved reply.");
        Check(!saved.ClaimSaved("alice", epoch, 7, "CabinetInsert", provider, host, out _), "Saved remove cannot become an insertion acknowledgement.");
        Check(!saved.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider,
            new RecoveryRecord("alice", epoch, 8, true, "CabinetRemove", Array.Empty<byte>()), out _), "Newer host evidence cannot replace the exact original outcome.");
        Check(saved.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out var delivered)
            && delivered.SequenceEqual(new byte[] { 4, 8, 15, 16 }), "Eligible saved recovery yields only the exact original reply.");
        Check(saved.Find("alice", epoch, 7).Claimed, "The durable grant is retired before payload delivery.");
        Check(!saved.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "Repeated clicks cannot obtain a second saved grant.");

        // Claim from the original backing stream, then restart. Even if network delivery is lost,
        // the tombstone must remain authoritative across subsequent host loads.
        Check(outbox.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _) && flushes == 4, "Issuing a saved grant durably flushes its tombstone before returning bytes.");
        var issued = Reload(memory.ToArray(), world);
        Check(issued.Find("alice", epoch, 7).Claimed && !issued.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "Lost delivery and host restart cannot recreate a consumed grant.");
        Check(!issued.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 4 }, host), "Re-staging never clears a prior grant tombstone.");
        Check(issued.Describe("alice", epoch, 7).Contains("uncertain"), "Recovery explains a durable grant without claiming native application.");

        foreach (bool sealFirst in new[] { false, true })
        {
            var liveMemory = new MemoryStream();
            var live = new CabinetDeliveryOutbox(new TransferRecoveryLog(liveMemory, world, 8L << 20, liveMemory.Flush));
            live.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 1 }, host);
            if (sealFirst) live.Seal("alice", epoch, 7, provider);
            Check(live.ClaimLive("alice", epoch, 7, "CabinetRemove", host), "Live grants also retire any staged/sealed durable outbox entry.");
            var afterLive = Reload(liveMemory.ToArray(), world);
            Check(afterLive.Find("alice", epoch, 7).Claimed && !afterLive.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "A live grant cannot be issued again as saved recovery after restart.");
        }
        var unrelated = new CabinetDeliveryOutbox(new TransferRecoveryLog(new MemoryStream(), world, 8L << 20, () => { }));
        Check(unrelated.ClaimLive("alice", epoch, 7, "CabinetRemove", host) && unrelated.Find("alice", epoch, 7) == null,
            "A never-captured live reply creates no future saved authority.");
        Check(!unrelated.Stage("alice", epoch, 7, "Take", new byte[] { 1 }, new RecoveryRecord("alice", epoch, 7, true, "Take", Array.Empty<byte>())), "Physical/mixed terminal transfers cannot acquire cabinet snapshot authority.");

        // Fail each of the four flush boundaries: header, stage, seal, and grant.
        // No failed API call may return an item. Written-but-unconfirmed grant frames
        // may appear on reload and must still retire the request.
        for (int boundary = 2; boundary <= 4; boundary++)
        {
            var failedMemory = new MemoryStream(); int calls = 0;
            var failed = new CabinetDeliveryOutbox(new TransferRecoveryLog(failedMemory, world, 8L << 20, () => { if (++calls == boundary) throw new IOException("simulated flush failure"); }));
            Reject<IOException>(() =>
            {
                failed.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 1 }, host);
                failed.Seal("alice", epoch, 7, provider);
                failed.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _);
            }, "A failed stage/seal/grant durable flush cannot return a successful delivery grant.");
            Check(failed.Faulted && !failed.ClaimLive("alice", epoch, 7, "CabinetRemove", host), "A faulted outbox disables live grants that could bypass saved tombstones.");
            var recovered = Reload(failedMemory.ToArray(), world);
            Check(recovered.Find("alice", epoch, 7) != null, "Flush-failure history is retained without deleting evidence.");
            if (boundary == 4) Check(!recovered.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "A written-but-unconfirmed grant cannot be retried after reload.");
        }
        var corrupted = memory.ToArray(); corrupted[corrupted.Length - 1] ^= 1;
        Reject<InvalidDataException>(() => Reload(corrupted, world), "Corrupt outbox grants fail closed without fallback to older history.");
        Reject<InvalidDataException>(() => Reload(memory.ToArray().Take(memory.ToArray().Length - 1).ToArray(), world), "Incomplete grant frames remain unreadable and cannot grant a duplicate.");
        Reject<InvalidDataException>(() => Reload(memory.ToArray(), Guid.NewGuid()), "Saved outbox data is bound to its original world.");
        var tiny = new CabinetDeliveryOutbox(new TransferRecoveryLog(new MemoryStream(), world, 1024, () => { }));
        Check(!tiny.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 1 }, host), "Capacity refuses new saved authority instead of trimming tombstones.");

        var store = new DiskStore(world); var record = store.Create(DiskTier.K1, "alice");
        store.Install(12, 0, record.Id); store.Uninstall(12, 0); long oldVersion = store.CustodyVersion(record.Id).Value;
        var storeStream = new MemoryStream(); DiskStoreSerializer.Write(new BinaryWriter(storeStream), store); storeStream.Position = 0;
        var restored = DiskStoreSerializer.Read(new BinaryReader(storeStream));
        Check(restored.RuntimeId != store.RuntimeId && CabinetRecoveryPolicy.SavedCustodyAllows(oldVersion, true, restored.CustodyVersion(record.Id)), "A fresh loaded store uses baseline custody, not a serialized live token.");
        restored.Install(12, 0, record.Id); restored.Uninstall(12, 0);
        Check(!CabinetRecoveryPolicy.SavedCustodyAllows(oldVersion, true, restored.CustodyVersion(record.Id)), "A post-load install/remove cycle blocks saved recovery even if provider bytes return to their old value.");
        Check(!CabinetRecoveryPolicy.SavedCustodyAllows(oldVersion, false, null), "Missing formerly live records cannot be restored from an outbox item.");
        Check(!CabinetRecoveryPolicy.SavedCustodyAllows(-1, true, 0), "An originally missing carrier cannot attach to a newly existing record.");

        var serialized = storeStream.ToArray(); byte[] expected; using (var sha = SHA256.Create()) expected = sha.ComputeHash(serialized);
        Check(SnapshotDigest.Compute(w => DiskStoreSerializer.Write(w, store), serialized.Length).SequenceEqual(expected), "Streaming provider fingerprints match exact serialized primary bytes.");
        Reject<IOException>(() => SnapshotDigest.Compute(w => DiskStoreSerializer.Write(w, store), serialized.Length - 1), "Provider hashing enforces a byte cap without allocating a whole extra snapshot.");
        Reject<IOException>(() => SnapshotDigest.Compute(w => { w.Write(1); throw new IOException("serializer failed"); }, 10), "A failed serializer cannot create a provider checkpoint.");
        Reject<ArgumentException>(() => SnapshotDigest.Compute(null, 100), "Missing snapshot serialization cannot establish proof.");
        var admittedSource = new byte[] { 0, 8 }; var restoredUpload = new byte[] { 1, 8 };
        var proof = new JoinBackpackProof(admittedSource); var sourceDigest = PlayerSaveCheckpoint.Digest(admittedSource);
        Check(proof.Matches(sourceDigest), "The actual first admitted native bag may match the recorded absent-source snapshot.");
        admittedSource[0] = 2;
        Check(proof.Matches(sourceDigest), "Later changes cannot mutate the first-admission proof.");
        var rolledBack = new JoinBackpackProof(restoredUpload);
        Check(!rolledBack.Matches(sourceDigest), "A native-restored upload fails admission even after moving the carrier elsewhere to wash the live bag.");
        Check(!new JoinBackpackProof(null).Matches(sourceDigest) && !new JoinBackpackProof(Array.Empty<byte>()).Matches(sourceDigest), "Missing admission state never becomes an empty-bag entitlement.");
        Check(!proof.Matches(new byte[31]) && !proof.Matches(null), "Malformed/missing source digests cannot pass admission.");
        var cappedMemory = new MemoryStream(); var capped = new CabinetDeliveryOutbox(new TransferRecoveryLog(cappedMemory, world, 8L << 20, cappedMemory.Flush));
        bool allCaptured = true;
        for (int id = 1; id <= 256; id++) allCaptured &= capped.Stage("alice", epoch, id, "CabinetRemove", new byte[] { 1 },
            new RecoveryRecord("alice", epoch, id, true, "CabinetRemove", Array.Empty<byte>()));
        Check(allCaptured && capped.Pending.Length == 256, "Each retained request has an independent bounded cursor instead of overwriting older grant history.");
        Check(!capped.Stage("alice", epoch, 257, "CabinetRemove", new byte[] { 1 }, new RecoveryRecord("alice", epoch, 257, true, "CabinetRemove", Array.Empty<byte>())),
            "The 257th outbox request is refused without evicting any previous grant history.");
        var fourMb = new CabinetDeliveryOutbox(new TransferRecoveryLog(new MemoryStream(), world, 4L << 20, () => { }));
        Check(fourMb.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 1 }, host), "The minimum existing RecoveryFileMb setting can retain a bounded cabinet exchange.");
        int liveFlush = 0; var liveFailureMemory = new MemoryStream();
        var liveFailure = new CabinetDeliveryOutbox(new TransferRecoveryLog(liveFailureMemory, world, 8L << 20, () => { if (++liveFlush == 3) throw new IOException("live close failed"); }));
        liveFailure.Stage("alice", epoch, 7, "CabinetRemove", new byte[] { 1 }, host);
        Reject<IOException>(() => liveFailure.ClaimLive("alice", epoch, 7, "CabinetRemove", host), "An unsealed live claim cannot skip its durable retirement transition on IO failure.");
        var closed = Reload(liveFailureMemory.ToArray(), world);
        Check(!closed.Find("alice", epoch, 7).PendingCheckpoint && !closed.Find("alice", epoch, 7).HasCheckpoint
            && !closed.ClaimSaved("alice", epoch, 7, "CabinetRemove", provider, host, out _), "A written non-checkpoint close cannot be promoted to saved recovery later.");
        Reject<ArgumentException>(() => new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, epoch, 7, cabinetRestart: new string('x', 513)), "Saved-reply comparison descriptions remain bounded on the wire.");
    }
    private static CabinetDeliveryOutbox Reload(byte[] bytes, Guid world)
    {
        var memory = new MemoryStream(); memory.Write(bytes, 0, bytes.Length);
        return new CabinetDeliveryOutbox(new TransferRecoveryLog(memory, world, 8L << 20, memory.Flush));
    }
}
