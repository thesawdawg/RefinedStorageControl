using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using static Harness;

internal static class TerminalResumeTests
{
    public static void Run()
    {
        Guid world = Guid.NewGuid(), epoch = Guid.NewGuid(), oldConnection = Guid.NewGuid(), newConnection = Guid.NewGuid();
        var before = new byte[] { 10, 10 }; var source = new byte[] { 0, 10 }; var key = new byte[] { 5, 8 };
        var memory = new MemoryStream(); var log = new TransferRecoveryLog(memory, world, 8L << 20, memory.Flush);
        var client = new ClientTransferEvidence(log, "alice");
        Check(client.Prepare(epoch, 1, "Store", Request(key, 10, 0), before), "Resume fixture prepares the exact original request.");
        Check(client.ResumeCandidate(epoch, before) == null, "Prepared-only evidence never qualifies, even with unchanged bag.");
        Check(client.SourceObserved(epoch, 1, "Store", source), "Source evidence is durable before normal upload.");
        var candidate = client.ResumeCandidate(epoch, source);
        Check(candidate != null && candidate.Count == 10 && candidate.Slot == 0 && candidate.Key.ToArray().SequenceEqual(key)
            && candidate.X == 1 && candidate.Y == 2 && candidate.Z == 3, "Recovery reconstructs only original request authority and coordinates.");
        Check(candidate.Matches(source) && !candidate.Matches(before), "The recorded source snapshot cannot be replaced with a rolled-back native bag.");
        Check(client.ResumeCandidate(epoch, before) == null, "A source restored by native save rollback blocks recovery instead of duplicating it.");
        Check(client.ResumeCandidate(epoch, new byte[] { 0, 9 }) == null, "Later legitimate backpack changes also block recovery conservatively.");
        Check(client.ResumeCandidate(epoch, Array.Empty<byte>()) == null, "A temporarily missing player is not an empty matching bag.");
        var reloadedMemory = new MemoryStream(); var bytes = memory.ToArray(); reloadedMemory.Write(bytes, 0, bytes.Length);
        var reloaded = new ClientTransferEvidence(new TransferRecoveryLog(reloadedMemory, world, 8L << 20, reloadedMemory.Flush), "alice");
        Check(reloaded.ResumeCandidate(epoch, source)?.Id == 1, "Client restart rebuilds the intent index without changing the RSCR format or replaying items.");
        Check(client.ReplyObserved(epoch, 1, "Store", new byte[] { 4 }, source), "First reply observation advances the durable phase.");
        Check(client.ResumeCandidate(epoch, source) == null, "A reply-observed but application-uncertain request cannot be resumed.");
        Check(client.AppliedObserved(epoch, 1, "Store", source), "Application fixture completes its observation.");
        Check(client.ResumeCandidate(epoch, source) == null, "Even unchanged bag bytes cannot replay an application-observed request.");

        var takeMemory = new MemoryStream(); var takeLog = new TransferRecoveryLog(takeMemory, world, 8L << 20, takeMemory.Flush);
        var take = new ClientTransferEvidence(takeLog, "alice");
        take.Prepare(epoch, 1, "Take", Request(key, 5, -1), before); take.SourceObserved(epoch, 1, "Take", before);
        Check(take.ResumeCandidate(epoch, before)?.Operation == "Take", "A Take expects an unchanged source bag.");
        Check(TerminalResumeCandidate.Read(takeLog.Find("alice", epoch), log.FindIntent("alice", epoch), before) == null,
            "Delivery metadata cannot substitute for the original source intent.");
        var cabinetMemory = new MemoryStream(); var cabinetLog = new TransferRecoveryLog(cabinetMemory, world, 8L << 20, cabinetMemory.Flush);
        var cabinet = new ClientTransferEvidence(cabinetLog, "alice");
        cabinet.Prepare(epoch, 1, "CabinetInsert", Request(key, 1, 0), before); cabinet.SourceObserved(epoch, 1, "CabinetInsert", source);
        Check(cabinet.ResumeCandidate(epoch, source) == null, "Cabinet recovery is explicitly outside this terminal slice.");
        var malformedMemory = new MemoryStream(); var malformedLog = new TransferRecoveryLog(malformedMemory, world, 8L << 20, malformedMemory.Flush);
        var malformed = new ClientTransferEvidence(malformedLog, "alice");
        malformed.Prepare(epoch, 1, "Store", new byte[] { 1 }, before); malformed.SourceObserved(epoch, 1, "Store", source);
        Check(malformed.ResumeCandidate(epoch, source) == null, "Truncated metadata never establishes a recovery candidate.");

        var cache = new LiveTerminalReplies(2); var payload = new byte[] { 7, 2, 9 };
        var host = new RecoveryRecord("alice", epoch, 1, true, "Store", Array.Empty<byte>());
        Check(cache.Remember("alice", epoch, 1, "Store", oldConnection, payload), "A completed original reply is retained during this host lifetime.");
        payload[0] = 99;
        Check(cache.Find("alice", epoch).Payload[0] == 7, "Retained payloads do not alias mutable caller buffers.");
        var returned = cache.Find("alice", epoch).Payload; returned[0] = 88;
        Check(cache.Find("alice", epoch).Payload[0] == 7, "Readers cannot replace the original reply.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", oldConnection, false, host, out _), "The original connection cannot use resume as a second delivery path.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", newConnection, true, host, out _), "An active original connection blocks recovery.");
        Check(!cache.TryClaim("bob", epoch, 1, "Store", newConnection, false, host, out _), "Other users cannot claim cached items.");
        Check(!cache.TryClaim("alice", epoch, 1, "Take", newConnection, false, host, out _), "A recovery operation cannot change Store into Take.");
        Check(!cache.TryClaim("alice", epoch, 2, "Store", newConnection, false, host, out _), "A future id cannot borrow a cached reply.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", newConnection, false, null, out _), "Unavailable host evidence blocks recovery.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", newConnection, false,
            new RecoveryRecord("alice", epoch, 1, false, "Store", Array.Empty<byte>()), out _), "An unresolved host intent does not own a reply.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", newConnection, false,
            new RecoveryRecord("alice", epoch, 2, true, "Store", Array.Empty<byte>()), out _), "A newer host cursor cannot stand in for the requested outcome.");
        Check(cache.TryClaim("alice", epoch, 1, "Store", newConnection, false, host, out var exact) && exact.SequenceEqual(new byte[] { 7, 2, 9 }),
            "Eligible reconnect receives exactly the retained payload, without executing routing.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", newConnection, false, host, out _), "Repeated clicks or a failed send never grant the same reply twice.");
        Check(!cache.Remember("alice", epoch, 1, "Store", oldConnection, new byte[] { 1 }), "Remember cannot reset an already consumed claim.");
        Check(!new LiveTerminalReplies().TryClaim("alice", epoch, 1, "Store", newConnection, false, host, out _), "A restarted host never reconstructs delivery authority from its evidence log.");
        Check(cache.Remember("bob", Guid.NewGuid(), 1, "Take", oldConnection, new byte[] { 1 }), "Cache can hold a second authenticated session.");
        Check(!cache.Remember("carol", Guid.NewGuid(), 1, "Take", oldConnection, new byte[] { 1 }), "A full cache refuses recovery rather than evicting a claim tombstone.");
        Check(cache.Remember("alice", epoch, 2, "Store", oldConnection, new byte[] { 3 }), "Later legitimate outcomes replace a session's old cache cursor.");
        Check(!cache.TryClaim("alice", epoch, 1, "Store", newConnection, false, host, out _), "Newer retained payloads cannot masquerade as an old reply.");
        Check(!cache.Remember("alice", Guid.NewGuid(), 1, "Take", oldConnection, new byte[16385]), "Oversized replies are ineligible without affecting the original transfer.");
        Check(!cache.Remember("alice", Guid.NewGuid(), 1, "CabinetRemove", oldConnection, new byte[] { 1 }), "Cabinet payloads cannot enter terminal recovery.");

        // Model the actual conservation boundary: host routing already accepted 6 of 10;
        // reconnect may deliver the retained 4 but cannot execute another deposit.
        int stored = 6, backpack = 0;
        var conserved = new LiveTerminalReplies();
        conserved.Remember("alice", epoch, 1, "Store", oldConnection, new byte[] { 4 });
        var guard = new TransferReplyGuard(epoch, 1, new ItemKey(key), 10, true);
        if (conserved.TryClaim("alice", epoch, 1, "Store", newConnection, false, host, out var remaining)
            && guard.TryConsume(epoch, 1, new ItemKey(key), remaining[0], 10, stored, false)) backpack += remaining[0];
        Check(stored == 6 && backpack == 4 && stored + backpack == 10, "Resume preserves accepted-plus-returned totals without another routing mutation.");
        Check(!guard.TryConsume(epoch, 1, new ItemKey(key), 4, 10, stored, false), "An original delayed duplicate cannot consume the resumed delivery guard twice.");
        Check(!conserved.TryClaim("alice", epoch, 1, "Store", Guid.NewGuid(), false, host, out _), "A second disconnect does not recreate the original grant.");
        Check(!new TransferReplyGuard(epoch, 1, new ItemKey(key), 10, true).Matches(epoch, 1, new ItemKey(key), 5, 10, 6, false),
            "A cached reply must still pass normal quantity-conservation checks.");
        Check(!conserved.Remember("alice", epoch, 1, "Store", oldConnection, new byte[] { 4 }), "Re-caching an old reply cannot erase the one-time grant.");
    }
    private static byte[] Request(byte[] key, int count, int slot)
    {
        using (var memory = new MemoryStream())
        {
            var w = new BinaryWriter(memory); w.Write(1); w.Write(1); w.Write(2); w.Write(3); w.Write(count); w.Write(slot);
            w.Write(key.Length); w.Write(key); w.Write(""); w.Flush(); return memory.ToArray();
        }
    }
}
