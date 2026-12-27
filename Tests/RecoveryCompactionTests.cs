using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class RecoveryCompactionTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var source = new MemoryStream();
        var log = new TransferRecoveryLog(source, world, 8L << 20, () => { });
        for (long id = 1; id <= 300; id++)
        {
            log.Append(new RecoveryRecord("alice", epoch, id, false, "Store", BitConverter.GetBytes(id)));
            log.Append(new RecoveryRecord("alice", epoch, id, true, "Store", BitConverter.GetBytes(-id)));
        }
        var interrupted = Guid.NewGuid();
        log.Append(new RecoveryRecord("bob", interrupted, 23, false, "Take", new byte[] { 8, 9 }));
        var projected = new MemoryStream(); int flushes = 0; log.WriteCompacted(projected, () => flushes++);
        Check(flushes == 1 && projected.Length < source.Length / 10, "Compaction flushes a smaller complete replacement once.");
        var writableCopy = new MemoryStream(); writableCopy.Write(projected.ToArray(), 0, (int)projected.Length);
        var loaded = new TransferRecoveryLog(writableCopy, world, 8L << 20, () => { });
        Check(loaded.Find("alice", epoch).Id == 300 && loaded.Find("alice", epoch).Outcome, "Latest host replay boundary survives compaction.");
        Check(loaded.FindIntent("alice", epoch).Evidence.SequenceEqual(BitConverter.GetBytes(300L)), "Original current intent bytes survive.");
        Check(loaded.Find("bob", interrupted).Id == 23 && !loaded.Find("bob", interrupted).Outcome, "Interrupted intent survives independently.");
        Check(!loaded.Append(new RecoveryRecord("alice", epoch, 299, false, "Store", new byte[0])), "Compaction cannot reopen an older mutation.");
        Check(loaded.Append(new RecoveryRecord("bob", interrupted, 23, true, "Take", new byte[] { 10 })), "A retained uncertain intent can still receive its exact outcome.");
        Check(loaded.Append(new RecoveryRecord("alice", epoch, 301, false, "Store", new byte[] { 11 })), "Normal monotonic progress continues.");
        var repeated = new MemoryStream(); loaded.WriteCompacted(repeated, () => { });
        var again = new TransferRecoveryLog(new MemoryStream(repeated.ToArray()), world, 8L << 20, () => { });
        Check(again.Find("alice", epoch).Id == 301 && !again.Find("alice", epoch).Outcome, "Repeated compaction preserves pending latest mutation.");
        var clientEpoch = Guid.NewGuid(); var client = new TransferRecoveryLog(new MemoryStream(), world, 8L << 20, () => { });
        foreach (long id in Enumerable.Range(1, 20).Select(i => (long)i))
        {
            string op = (id & 1) != 0 ? "Store.Send" : "Store.Deliver";
            client.Append(new RecoveryRecord("alice", clientEpoch, id, false, op, BitConverter.GetBytes(id)));
            client.Append(new RecoveryRecord("alice", clientEpoch, id, true, op, BitConverter.GetBytes(-id)));
        }
        var clientCopy = new MemoryStream(); client.WriteCompacted(clientCopy, () => { });
        var clientLoaded = new TransferRecoveryLog(new MemoryStream(clientCopy.ToArray()), world, 8L << 20, () => { });
        Check(clientLoaded.RecordCount == 8 && clientLoaded.Recent.Any(r => r.Id == 19 && !r.Outcome), "Client latest source prepare/reply/application phases survive together.");
        Check(clientLoaded.FindIntent("alice", clientEpoch).Id == 20, "Client current reply-before-bag intent survives.");
        var cabinetMemory = new MemoryStream(); var cabinetLog = new TransferRecoveryLog(cabinetMemory, world, 8L << 20, () => { });
        var cabinet = new CabinetDeliveryOutbox(cabinetLog);
        var host = new RecoveryRecord("alice", epoch, 8, true, "CabinetRemove", new byte[0]);
        Check(cabinet.Stage("alice", epoch, 8, "CabinetRemove", new byte[] { 1, 2 }, host)
            && cabinet.Seal("alice", epoch, 8, new byte[32]) && cabinet.ClaimLive("alice", epoch, 8, "CabinetRemove", host), "Outbox fixture contains original reply, checkpoint and final claim.");
        var cabinetCopy = new MemoryStream(); cabinetLog.WriteCompacted(cabinetCopy, () => { });
        var outbox = new CabinetDeliveryOutbox(new TransferRecoveryLog(new MemoryStream(cabinetCopy.ToArray()), world, 8L << 20, () => { }));
        Check(outbox.Find("alice", epoch, 8).Claimed && !outbox.ClaimSaved("alice", epoch, 8, "CabinetRemove", new byte[32], host, out _), "Compaction never revives a claimed delivery.");
        Check(new TransferRecoveryLog(new MemoryStream(cabinetCopy.ToArray()), world, 8L << 20, () => { }).RecordCount == 3, "Outbox original-stage evidence remains in the compacted history.");
        Reject<IOException>(() => log.WriteCompacted(new MemoryStream(), () => { throw new IOException("flush fault"); }), "Replacement flush failure cannot publish success.");
        Reject<InvalidOperationException>(() => log.WriteCompacted(source, () => { }), "Source is never rewritten in place.");
        FilePublication(world, epoch);
        OutdatedEntriesFreeCapacity(world, epoch);
    }
    private static void OutdatedEntriesFreeCapacity(Guid world, Guid epoch)
    {
        string path = Path.Combine(Path.GetTempPath(), "rsc-outbox-" + Guid.NewGuid().ToString("N") + ".dat");
        const long limit = 8L << 20; const int last = CabinetDeliveryOutbox.Capacity; var otherEpoch = Guid.NewGuid();
        Func<Guid, long, RecoveryRecord> host = (session, id) => new RecoveryRecord("alice", session, id, true, "Take", new byte[0]);
        Func<string, Guid, RecoveryRecord> cursor = (user, session) => host(session, session == epoch ? last - 1 : 1);
        Func<TransferRecoveryLog, Func<RecoveryRecord, bool>> retire = log => CabinetDeliveryOutbox.Superseded(log, cursor, terminal: true);
        try
        {
            using (var file = RecoveryLogFiles.Open(path, world, limit))
            {
                var outbox = new CabinetDeliveryOutbox(new TransferRecoveryLog(file, world, limit, () => file.Flush(true)), terminal: true);
                for (long id = 1; id < last; id++) outbox.Stage("alice", epoch, id, "Take", new byte[] { 1 }, host(epoch, id));
                outbox.ClaimLive("alice", epoch, last - 1, "Take", host(epoch, last - 1));
                outbox.Stage("alice", otherEpoch, 1, "Take", new byte[] { 7 }, host(otherEpoch, 1));
                Check(outbox.Full && !outbox.Stage("alice", epoch, last, "Take", new byte[] { 1 }, host(epoch, last)), "A full outbox refuses new replies.");
            }
            using (var file = RecoveryLogFiles.Open(path, world, limit, false, retire))
            {
                var outbox = new CabinetDeliveryOutbox(new TransferRecoveryLog(file, world, limit, () => file.Flush(true)), terminal: true);
                Check(outbox.Entries.Length == 2, "Only outdated entries are cleared.");
                Check(outbox.Find("alice", otherEpoch, 1).Payload.SequenceEqual(new byte[] { 7 }), "Another session's current reply is kept intact.");
                Check(outbox.Find("alice", epoch, last - 1).Claimed && !outbox.ClaimLive("alice", epoch, last - 1, "Take", host(epoch, last - 1)), "A used current grant cannot be issued again.");
                Check(!outbox.ClaimLive("alice", epoch, 5, "Take", cursor("alice", epoch)), "A cleared entry has no authority.");
                Check(outbox.Stage("alice", epoch, last, "Take", new byte[] { 1 }, host(epoch, last)), "New replies are recorded again.");
            }
        }
        finally
        {
            foreach (string suffix in new[] { "", ".compact.tmp", ".precompact" })
                if (File.Exists(path + suffix)) File.Delete(path + suffix);
        }
    }
    private static void FilePublication(Guid world, Guid epoch)
    {
        string path = Path.Combine(Path.GetTempPath(), "rsc-compaction-" + Guid.NewGuid().ToString("N") + ".dat");
        try
        {
            using (var file = RecoveryLogFiles.Open(path, world, 8L << 20))
            {
                var log = new TransferRecoveryLog(file, world, 8L << 20, () => file.Flush(true));
                for (long i = 1; i <= 30; i++)
                { log.Append(new RecoveryRecord("alice", epoch, i, false, "Take", new byte[256])); log.Append(new RecoveryRecord("alice", epoch, i, true, "Take", new byte[256])); }
            }
            long original = new FileInfo(path).Length;
            using (var file = RecoveryLogFiles.Open(path, world, 8L << 20, true))
            { Check(file.Length < original, "Atomic primary publication reduces redundant history."); }
            Check(File.Exists(path + ".precompact") && !File.Exists(path + ".compact.tmp"), "Previous generation is kept for forensics; completed candidate is gone.");
            using (var file = RecoveryLogFiles.Open(path, world, 8L << 20, true))
            { Check(new TransferRecoveryLog(file, world, 8L << 20, () => { }).Find("alice", epoch).Id == 30, "Repeated maintenance preserves exact primary boundary."); }
            byte[] before = File.ReadAllBytes(path); File.WriteAllBytes(path + ".compact.tmp", new byte[] { 1 });
            Reject<IOException>(() => { using (RecoveryLogFiles.Open(path, world, 8L << 20, true)) { } }, "Interrupted candidate is preserved instead of overwritten.");
            Reject<IOException>(() => { using (RecoveryLogFiles.Open(path, world, 8L << 20)) { } }, "A small primary cannot bypass interrupted-candidate preservation on automatic open.");
            Check(File.ReadAllBytes(path).SequenceEqual(before), "Publication refusal leaves primary intact.");
            File.Delete(path + ".compact.tmp");
            File.WriteAllBytes(path, new byte[] { 0, 1, 2, 3 });
            Reject<InvalidDataException>(() => { using (RecoveryLogFiles.Open(path, world, 8L << 20, true)) { } }, "Corrupt primary cannot be replaced by a valid older previous generation.");
        }
        finally
        {
            foreach (string suffix in new[] { "", ".compact.tmp", ".precompact" })
                if (File.Exists(path + suffix)) File.Delete(path + suffix);
        }
    }
}
