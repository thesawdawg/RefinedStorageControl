using System;
using System.Collections.Generic;
using System.IO;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;
using static Harness;

internal static class PhysicalTerminalAdmissionTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var original = new DiskStore(world); var loaded = new DiskStore(world);
        var footprint = new ProviderMutationEvidence(1, new[] { new ProviderMutationEvidence.Change("container:1", new byte[32], new byte[32]) });
        var envelope = new TerminalReplyEnvelope(original.RuntimeId, footprint, new byte[] { 1 });
        Check(!envelope.Matches(loaded, true), "Physical footprint without explicit native startup proof is never admitted.");
        Check(envelope.Matches(loaded, true, _ => true), "Verified physical proof can accompany the different world runtime.");
        var first = new object(); var map = new Dictionary<string, object> { ["container:1"] = first };
        var proof = new ProviderIncarnationProof<object>(map);
        Check(proof.Matches("container:1", first), "Same loaded provider instance matches immutable startup admission.");
        map["container:1"] = new object();
        Check(!proof.Matches("container:1", map["container:1"]) && !proof.Matches("container:2", first), "Replacement or unadmitted provider cannot wash a startup identity.");
        var log = new TransferRecoveryLog(new MemoryStream(), world, 8L << 20, () => { });
        var outbox = new CabinetDeliveryOutbox(log, terminal: true); var host = new RecoveryRecord("alice", epoch, 1, true, "Take", new byte[0]);
        outbox.Stage("alice", epoch, 1, "Take", envelope.Encode(), host); outbox.Seal("alice", epoch, 1, new byte[32]);
        Check(TerminalStartupAdmission.Audit(outbox, loaded, null, (u, e) => host, e => proof.Matches("container:1", first)).Count == 1,
            "Physical startup admission uses a verified saved/live native footprint, not a disk-only shortcut.");
        var secondEpoch = Guid.NewGuid(); var second = new RecoveryRecord("alice", secondEpoch, 2, true, "Take", new byte[0]);
        outbox.Stage("alice", secondEpoch, 2, "Take", envelope.Encode(), second); outbox.Seal("alice", secondEpoch, 2, new byte[32]);
        Check(TerminalStartupAdmission.Audit(outbox, loaded, null, (u, e) => second, e => false).Count == 0
            && outbox.Find("alice", secondEpoch, 2).Claimed, "Unloaded/unsupported physical startup proof is retired before subsequent gameplay.");
        Check(TerminalStartupAdmission.Audit(outbox, loaded, null, (u, e) => second, e => true).Count == 0,
            "Later loading/replacement cannot upgrade a startup-refused reply.");
    }
}
