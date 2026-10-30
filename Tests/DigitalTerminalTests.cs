using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Storage;
using static Harness;

internal static class DigitalTerminalTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid(); var store = new DiskStore(world);
        var disk = store.Create(DiskTier.K1, "alice"); store.Install(12, 0, disk.Id);
        var key = new ItemKey(new byte[] { 1, 2 }); disk.Insert(key, 5);
        string identity = DigitalProviderFingerprint.Identity(disk.Id, 12, 0);
        var hash = DigitalProviderFingerprint.Compute(identity, disk);
        var providers = new ProviderMutationEvidence(1, new[] { new ProviderMutationEvidence.Change(identity, new byte[32], hash) });
        var envelope = new TerminalReplyEnvelope(store.RuntimeId, providers, new byte[] { 4, 5 });
        var decoded = TerminalReplyEnvelope.Read(envelope.Encode());
        Check(decoded.Matches(store, false) && !decoded.Matches(store, true), "Same runtime can seal but cannot claim saved terminal reply.");
        var saved = Reload(store);
        Check(decoded.Matches(saved, true), "Fresh loaded disk baseline matches original post-state.");
        saved.Get(disk.Id).Insert(key, 1);
        Check(!decoded.Matches(saved, true), "Changed live disk contents refuse saved grant.");
        saved.Get(disk.Id).Extract(key, 1); saved.Uninstall(12, 0); saved.Install(12, 0, disk.Id);
        Check(!decoded.Matches(saved, true), "Intervening cabinet custody cycle refuses saved terminal grant.");
        Reject<ArgumentException>(() => new TerminalReplyEnvelope(store.RuntimeId, new ProviderMutationEvidence(2, providers.Changes), new byte[] { 1 }), "Incomplete footprint cannot authorize restart.");
        Reject<ArgumentException>(() => new TerminalReplyEnvelope(store.RuntimeId, new ProviderMutationEvidence(1,
            new[] { new ProviderMutationEvidence.Change("unknown:1", new byte[32], new byte[32]) }), new byte[] { 1 }), "Unknown provider identities are excluded from restart authority.");
        var mixed = new TerminalReplyEnvelope(store.RuntimeId, new ProviderMutationEvidence(2, new[] {
            providers.Changes[0], new ProviderMutationEvidence.Change("container:1", new byte[32], new byte[32]) }), new byte[] { 1 });
        var mixedLoaded = Reload(store);
        Check(!mixed.Matches(mixedLoaded, true) && mixed.Matches(mixedLoaded, true, _ => true), "Mixed envelopes require both exact digital state and explicit physical proof.");
        mixedLoaded.Get(disk.Id).Extract(key, 1);
        Check(!mixed.Matches(mixedLoaded, true, _ => true), "Physical proof cannot bypass a changed digital half of a mixed transfer.");
        var host = new RecoveryRecord("alice", epoch, 7, true, "Take", new byte[0]); var snapshot = new byte[32]; snapshot[0] = 42;
        var memory = new MemoryStream(); var ledger = new TransferRecoveryLog(memory, world, 8L << 20, () => { });
        var outbox = new CabinetDeliveryOutbox(ledger, terminal: true);
        Check(outbox.Stage("alice", epoch, 7, "Take", envelope.Encode(), host) && outbox.Seal("alice", epoch, 7, snapshot), "Terminal outcome reply and provider checkpoint are durably separate.");
        var admitted = TerminalStartupAdmission.Audit(outbox, Reload(store), snapshot, (u, e) => host);
        Check(admitted.Contains(TerminalStartupAdmission.Key("alice", epoch, 7)), "Startup admission requires exact primary snapshot plus loaded post-state.");
        Check(outbox.ClaimSaved("alice", epoch, 7, "Take", snapshot, host, out var bytes)
            && TerminalReplyEnvelope.Read(bytes).Reply.SequenceEqual(new byte[] { 4, 5 }), "Eligible terminal replay returns exact original packet bytes without provider mutation.");
        Check(!outbox.ClaimSaved("alice", epoch, 7, "Take", snapshot, host, out _), "Saved terminal grant is durably one-time.");
        var rollbackEpoch = Guid.NewGuid(); var rollbackHost = new RecoveryRecord("alice", rollbackEpoch, 8, true, "Take", new byte[0]);
        outbox.Stage("alice", rollbackEpoch, 8, "Take", envelope.Encode(), rollbackHost); outbox.Seal("alice", rollbackEpoch, 8, snapshot);
        var rolledBack = Reload(store); rolledBack.Get(disk.Id).Insert(key, 5);
        Check(TerminalStartupAdmission.Audit(outbox, rolledBack, snapshot, (u, e) => rollbackHost).Count == 0
            && outbox.Find("alice", rollbackEpoch, 8).Claimed, "Startup rollback is durably retired before any later gameplay can wash it into matching counts.");
        rolledBack.Get(disk.Id).Extract(key, 5);
        Check(TerminalStartupAdmission.Audit(outbox, Reload(rolledBack), snapshot, (u, e) => rollbackHost).Count == 0, "A later matching save/restart cannot resurrect the retired rollback reply.");
        var liveEpoch = Guid.NewGuid(); var liveHost = new RecoveryRecord("alice", liveEpoch, 9, true, "Store", new byte[0]);
        outbox.Stage("alice", liveEpoch, 9, "Store", envelope.Encode(), liveHost);
        Check(outbox.ClaimLive("alice", liveEpoch, 9, "Store", liveHost), "Same-host delivery retires any future persisted terminal grant.");
        var compact = new MemoryStream(); ledger.WriteCompacted(compact, () => { });
        var loaded = new CabinetDeliveryOutbox(new TransferRecoveryLog(new MemoryStream(compact.ToArray()), world, 8L << 20, () => { }), terminal: true);
        Check(loaded.Find("alice", liveEpoch, 9).Claimed && loaded.Find("alice", rollbackEpoch, 8).Claimed, "Compaction preserves terminal live-grant and rollback tombstones.");
        var partial = new MemoryStream(); bool fail = false;
        var faulty = new CabinetDeliveryOutbox(new TransferRecoveryLog(partial, world, 8L << 20, () => { if (fail) throw new IOException("retirement flush fault"); }), terminal: true);
        faulty.Stage("alice", rollbackEpoch, 8, "Take", envelope.Encode(), rollbackHost); faulty.Seal("alice", rollbackEpoch, 8, snapshot); fail = true;
        Reject<IOException>(() => TerminalStartupAdmission.Audit(faulty, new DiskStore(world), snapshot, (u, e) => rollbackHost), "Startup retirement failure cannot report successful admission.");
        FailedStartupMaintenance(store, envelope, snapshot);
    }
    private static void FailedStartupMaintenance(DiskStore original, TerminalReplyEnvelope envelope, byte[] snapshot)
    {
        var epoch = Guid.NewGuid(); var host = new RecoveryRecord("alice", epoch, 9, true, "Take", new byte[0]);
        var stream = new MemoryStream(); bool fail = false;
        var log = new TransferRecoveryLog(stream, original.WorldId, 8L << 20, () => { if (fail) throw new IOException("injected"); });
        var outbox = new CabinetDeliveryOutbox(log, terminal: true);
        outbox.Stage("alice", epoch, 9, "Take", envelope.Encode(), host); outbox.Seal("alice", epoch, 9, snapshot);
        byte[] prior = stream.ToArray(); var attempt = new SavedReplyStartupAdmission.Attempt(); fail = true;
        Reject<IOException>(() => TerminalStartupAdmission.Audit(outbox, Reload(original), snapshot, (u, e) => host,
            e => false, attempt), "Terminal startup retirement failure cannot return admission.");
        var copy = new MemoryStream(); copy.Write(prior, 0, prior.Length);
        var reopened = new CabinetDeliveryOutbox(new TransferRecoveryLog(copy, original.WorldId, 8L << 20, () => { }), terminal: true);
        int proofs = 0;
        Check(TerminalStartupAdmission.Audit(reopened, Reload(original), snapshot, (u, e) => host,
            e => { proofs++; return true; }, attempt).Count == 0 && proofs == 0 && reopened.Find("alice", epoch, 9).Claimed,
            "Terminal maintenance reuses failed startup attempt and cannot admit matching later state.");
    }
    private static DiskStore Reload(DiskStore store)
    {
        using (var s = new MemoryStream())
        { var w = new BinaryWriter(s); DiskStoreSerializer.Write(w, store); w.Flush(); s.Position = 0; return DiskStoreSerializer.Read(new BinaryReader(s)); }
    }
}
