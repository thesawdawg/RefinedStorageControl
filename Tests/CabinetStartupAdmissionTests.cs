using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class CabinetStartupAdmissionTests
{
    public static void Run()
    {
        foreach (string op in new[] { "CabinetInsert", "CabinetRemove" })
        {
            var valid = new Fixture(op);
            var admitted = new SavedReplyStartupAdmission.Attempt().Run(valid.Outbox, (u, e) => valid.Host,
                entry => entry.ProviderHash.SequenceEqual(valid.Hash));
            Check(admitted.SetEquals(new[] { SavedReplyStartupAdmission.Key("alice", valid.Epoch, 7) }), "Both cabinet actions admit only the exact checkpointed startup reply.");
            Check(valid.Outbox.ClaimSaved("alice", valid.Epoch, 7, op, valid.Hash, valid.Host, out var bytes)
                && bytes.SequenceEqual(new byte[] { 8, 9 }), "Admitted reply still requires original saved grant and returns immutable payload.");
            Check(!valid.Outbox.ClaimSaved("alice", valid.Epoch, 7, op, valid.Hash, valid.Host, out _), "Startup admission cannot authorize a second grant.");
            var compacted = new MemoryStream(); valid.Log.WriteCompacted(compacted, () => { });
            var reloaded = Open(compacted.ToArray(), valid.World);
            Check(SavedReplyStartupAdmission.Audit(reloaded, (u, e) => valid.Host, e => true).Count == 0,
                "Compaction and another startup preserve cabinet grant retirement.");

            var rollback = new Fixture(op); var startup = new SavedReplyStartupAdmission.Attempt();
            Check(startup.Run(rollback.Outbox, (u, e) => rollback.Host, e => false).Count == 0
                && rollback.Outbox.Find("alice", rollback.Epoch, 7).Claimed, "Rollback, missing primary or custody mismatch retires the original reply at startup.");
            Check(startup.Run(rollback.Outbox, (u, e) => rollback.Host, e => true).Count == 0
                && !rollback.Outbox.ClaimSaved("alice", rollback.Epoch, 7, op, rollback.Hash, rollback.Host, out _),
                "Matching later gameplay state cannot revive a startup-refused cabinet reply.");

            var unsealed = new Fixture(op, seal: false); int reads = 0;
            Check(SavedReplyStartupAdmission.Audit(unsealed.Outbox, (u, e) => unsealed.Host, e => { reads++; return true; }).Count == 0
                && reads == 0 && unsealed.Outbox.Find("alice", unsealed.Epoch, 7).Claimed,
                "Missing checkpoint retires before consulting current disk state.");

            var failed = new Fixture(op); var attempt = new SavedReplyStartupAdmission.Attempt();
            byte[] before = failed.Stream.ToArray(); failed.FailFlush = true;
            Reject<IOException>(() => attempt.Run(failed.Outbox, (u, e) => failed.Host, e => false),
                "Failed retirement flush cannot finish startup admission.");
            // Model a flush whose bytes did not persist; maintenance reopens the valid prior primary.
            var reopened = Open(before, failed.World); int retries = 0;
            Check(attempt.Run(reopened, (u, e) => failed.Host, e => { retries++; return true; }).Count == 0
                && retries == 0 && reopened.Find("alice", failed.Epoch, 7).Claimed,
                "Same-runtime maintenance after failed audit retries retirement, never later eligibility.");
            var unavailable = new Fixture(op); var missedStartup = new SavedReplyStartupAdmission.Attempt(); missedStartup.Invalidate();
            int lateProofs = 0;
            Check(missedStartup.Run(unavailable.Outbox, (u, e) => unavailable.Host, e => { lateProofs++; return true; }).Count == 0
                && lateProofs == 0 && unavailable.Outbox.Find("alice", unavailable.Epoch, 7).Claimed,
                "Unavailable primary or main journal at startup cannot create fresh eligibility during later maintenance.");
        }
        var identity = new Fixture("CabinetRemove");
        foreach (var host in new[] {
            new RecoveryRecord("bob", identity.Epoch, 7, true, "CabinetRemove", new byte[0]),
            new RecoveryRecord("alice", Guid.NewGuid(), 7, true, "CabinetRemove", new byte[0]),
            new RecoveryRecord("alice", identity.Epoch, 8, true, "CabinetRemove", new byte[0]),
            new RecoveryRecord("alice", identity.Epoch, 7, false, "CabinetRemove", new byte[0]),
            new RecoveryRecord("alice", identity.Epoch, 7, true, "CabinetInsert", new byte[0]), null })
        {
            int reads = 0;
            Check(SavedReplyStartupAdmission.Audit(identity.Outbox, (u, e) => host, e => { reads++; return true; }).Count == 0
                && reads == 0 && !identity.Outbox.Find("alice", identity.Epoch, 7).Claimed,
                "Foreign, superseded, missing or uncertain host outcomes cannot admit or retire an unrelated request.");
        }
        var brokenProof = new Fixture("CabinetRemove"); var proofAttempt = new SavedReplyStartupAdmission.Attempt();
        Reject<InvalidDataException>(() => proofAttempt.Run(brokenProof.Outbox, (u, e) => brokenProof.Host,
            e => throw new InvalidDataException("unsupported envelope")), "Invalid proof aborts startup without returning authority.");
        Check(proofAttempt.Run(brokenProof.Outbox, (u, e) => brokenProof.Host, e => true).Count == 0
            && brokenProof.Outbox.Find("alice", brokenProof.Epoch, 7).Claimed,
            "Maintenance cannot reassess eligibility after a proof exception.");
    }
    private static CabinetDeliveryOutbox Open(byte[] bytes, Guid world)
    {
        var stream = new MemoryStream(); stream.Write(bytes, 0, bytes.Length);
        return new CabinetDeliveryOutbox(new TransferRecoveryLog(stream, world, 8L << 20, () => { }));
    }
    private sealed class Fixture
    {
        public readonly Guid World = Guid.NewGuid(), Epoch = Guid.NewGuid();
        public readonly byte[] Hash = Enumerable.Repeat((byte)42, 32).ToArray();
        public readonly MemoryStream Stream = new MemoryStream();
        public readonly TransferRecoveryLog Log;
        public readonly CabinetDeliveryOutbox Outbox;
        public readonly RecoveryRecord Host;
        public bool FailFlush;
        public Fixture(string operation, bool seal = true)
        {
            Log = new TransferRecoveryLog(Stream, World, 8L << 20, () => { if (FailFlush) throw new IOException("injected flush failure"); });
            Outbox = new CabinetDeliveryOutbox(Log);
            Host = new RecoveryRecord("alice", Epoch, 7, true, operation, new byte[0]);
            if (!Outbox.Stage("alice", Epoch, 7, operation, new byte[] { 8, 9 }, Host)
                || (seal && !Outbox.Seal("alice", Epoch, 7, Hash))) throw new Exception("Invalid startup fixture.");
        }
    }
}
