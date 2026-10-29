using System;
using System.IO;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class RecoveryComparisonTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var epoch = Guid.NewGuid();
        RecoveryRecord Client(long step, bool outcome, string op) => new RecoveryRecord("alice", epoch, step, outcome, op, new byte[] { 1 });
        var prepared = Client(1, false, "Store.Send");
        var source = Client(1, true, "Store.Send");
        var reply = Client(2, false, "Store.Deliver");
        var applied = Client(2, true, "Store.Deliver");
        var hostIntent = new RecoveryRecord("alice", epoch, 1, false, "Store", Array.Empty<byte>());
        var hostOutcome = new RecoveryRecord("alice", epoch, 1, true, "Store", Evidence(60, 40));
        HostRecoveryObservation Project(RecoveryRecord row, string user = "alice", Guid? target = null, bool ready = true) =>
            RecoveryComparison.Project(target ?? world, world, ready, user, epoch, 1, row);
        Check(RecoveryComparison.RequestId(prepared) == 1 && RecoveryComparison.RequestId(applied) == 1,
            "Both client evidence pairs map to the same network request.");
        Check(RecoveryComparison.ClientPhase(prepared).Contains("source change uncertain")
            && RecoveryComparison.ClientPhase(source).Contains("upload/delivery not proven"), "Source observations do not assert a send or native save.");
        Check(RecoveryComparison.ClientPhase(reply).Contains("application uncertain")
            && RecoveryComparison.ClientPhase(applied).Contains("native save not proven"), "Application observations never assert native persistence.");
        Check(Project(null).State == HostRecoveryState.Missing, "A missing own cursor is a missing observation.");
        var foreign = Project(hostOutcome, "bob");
        Check(foreign.State == HostRecoveryState.Missing && foreign.Operation == "" && foreign.Moved == 0
            && foreign.Returned == 0 && foreign.HostRequest == 0, "Another user's operation, quantities and request id are redacted.");
        var otherEpoch = new RecoveryRecord("alice", Guid.NewGuid(), 1, true, "Store", Evidence(60, 40));
        Check(Project(otherEpoch).State == HostRecoveryState.Missing, "An unrelated epoch cannot be matched by request number alone.");
        Check(Project(hostOutcome, target: Guid.NewGuid()).State == HostRecoveryState.WrongWorld, "Other-world observations never combine.");
        Check(Project(hostOutcome, ready: false).State == HostRecoveryState.Unavailable, "Unavailable history is not treated as an absent request.");
        Check(RecoveryComparison.Project(world, Guid.Empty, false, "alice", epoch, 1, null).State == HostRecoveryState.Unavailable,
            "Unloaded host world identity does not falsely claim a world mismatch.");
        var intent = Project(hostIntent); var outcome = Project(hostOutcome);
        Check(intent.State == HostRecoveryState.IntentOnly && intent.Operation == "Store", "Matching intent remains explicitly uncertain.");
        Check(outcome.State == HostRecoveryState.OutcomeRecorded && outcome.Moved == 60 && outcome.Returned == 40,
            "An authorized exact outcome exposes only its own observed quantities.");
        var ahead = Project(new RecoveryRecord("alice", epoch, 2, true, "Take", Evidence(20, 20)));
        Check(ahead.State == HostRecoveryState.HostAhead && ahead.Operation == "" && ahead.Moved == 0 && ahead.Returned == 0,
            "A later host cursor is not substituted for the requested outcome.");
        var older = RecoveryComparison.Project(world, world, true, "alice", epoch, 2, hostOutcome);
        Check(older.State == HostRecoveryState.Missing && older.Operation == "" && older.Moved == 0,
            "An older cursor cannot establish whether a later request committed.");
        Check(Project(new RecoveryRecord("alice", epoch, 1, true, "Store", new byte[] { 1 })).State == HostRecoveryState.Unavailable,
            "Malformed outcome evidence fails closed rather than showing invented counts.");
        Check(Project(new RecoveryRecord("alice", epoch, 1, true, "Store", Evidence(-1, 0))).State == HostRecoveryState.Unavailable,
            "Negative recovery quantities cannot authorize a reassuring report.");

        Check(RecoveryComparison.Describe(prepared, null).Contains("Waiting for the host"), "Pending comparisons remain visibly pending.");
        Check(RecoveryComparison.Describe(source, Project(null)).Contains("not proof of rejection"), "Missing host evidence never recommends a refund.");
        Check(RecoveryComparison.Describe(source, intent).Contains("outcome is uncertain"), "Source/intent comparison does not replay unknown work.");
        Check(RecoveryComparison.Describe(reply, intent).Contains("Evidence conflicts"), "A client reply without host outcome is a conflict, not a recovery success.");
        Check(RecoveryComparison.Describe(source, outcome).Contains("application not observed"), "Committed host observation is distinguished from client delivery.");
        Check(RecoveryComparison.Describe(reply, outcome).Contains("application is uncertain"), "Reply observation does not imply inventory insertion.");
        Check(RecoveryComparison.Describe(applied, outcome).Contains("does not prove native save"), "Matching completion observations still retain the native save caveat.");
        Check(RecoveryComparison.Describe(applied, ahead).Contains("cursor is newer"), "A newer cursor explicitly requires inspecting preserved history.");
        var mismatch = new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, epoch, 1, 1, "Take", 1, 1);
        Check(RecoveryComparison.Describe(applied, mismatch).Contains("Operation or request mismatch"), "Different operations are never reconciled by id alone.");
        var wrongId = new HostRecoveryObservation(HostRecoveryState.OutcomeRecorded, Guid.NewGuid(), 1, 1, "Store", 60, 40);
        Check(RecoveryComparison.Describe(applied, wrongId).Contains("identity mismatch"), "Late/mismatched response identities cannot become a matching report.");
        foreach (var cursor in new[] { prepared, source, reply, applied })
            Check(RecoveryComparison.Describe(cursor, outcome).Contains(RecoveryComparison.Caveat), "Every phase retains an explicit no-mutation/native-save caveat.");
        Reject<ArgumentException>(() => new HostRecoveryObservation((HostRecoveryState)99, epoch, 1), "Unknown host states are rejected.");
        Reject<ArgumentException>(() => new HostRecoveryObservation(HostRecoveryState.Missing, Guid.Empty, 1), "Empty response epochs are rejected.");
        var huge = Client(long.MaxValue - 1, true, "Store.Deliver");
        Check(RecoveryComparison.RequestId(huge) == long.MaxValue / 2, "Client-to-network identity mapping cannot overflow.");
    }
    private static byte[] Evidence(int moved, int returned)
    {
        using (var memory = new MemoryStream())
        {
            var writer = new BinaryWriter(memory); writer.Write(1); writer.Write(0); writer.Write(0); writer.Write(0);
            writer.Write(moved); writer.Write(returned); writer.Flush(); return memory.ToArray();
        }
    }
}
