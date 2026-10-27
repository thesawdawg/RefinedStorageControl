using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.View;
using static Harness;

internal static class M1CompletionTests
{
    public static void Run()
    {
        var aliases = new ContainerAliases();
        var first = aliases.Ensure(11, "woodenChest");
        Check(first.Token != Guid.Empty && aliases.Dirty, "Alias editors receive a nonempty lifecycle token.");
        Check(aliases.Rename(11, "woodenChest", first.Token, "  Ammo  ") && first.Label == "Ammo", "Aliases use trimmed name rules.");
        Check(!aliases.Rename(11, "woodenChest", Guid.NewGuid(), "Forged") && first.Label == "Ammo", "Stale tokens cannot rename a container.");
        Reject<ArgumentException>(() => aliases.Rename(11, "woodenChest", first.Token, "[markup]"), "Alias markup is rejected.");
        Check(aliases.Ensure(11, "woodenChest").Token == first.Token, "Repeated observation does not create a replacement identity.");
        var loaded = LoadAliases(AliasBytes(aliases));
        Check(!loaded.Dirty && loaded.Find(11, "woodenChest").Label == "Ammo" && loaded.Find(11, "woodenChest").Token == first.Token,
            "Clean save/reload preserves label and edit token.");
        loaded.Remove(11);
        var replacement = loaded.Ensure(11, "woodenChest");
        Check(replacement.Token != first.Token && replacement.Label == "", "Same-position replacements start unnamed with a fresh token.");
        Check(!loaded.Rename(11, "woodenChest", first.Token, "Wrong container"), "A removed container's editor cannot rename its replacement.");
        Check(loaded.Find(11, "steelChest") == null && loaded.Dirty, "A mismatching block type invalidates a stale alias.");
        Check(aliases.Rename(11, "woodenChest", first.Token, "") && first.Label == "", "Default label clears only display metadata.");
        var bytes = AliasBytes(aliases);
        Reject<InvalidDataException>(() => LoadAliases(bytes.Take(bytes.Length - 2).ToArray()), "Truncated alias files are rejected.");
        var bad = (byte[])bytes.Clone(); bad[4] = 99;
        Reject<InvalidDataException>(() => LoadAliases(bad), "Unknown alias versions are rejected.");

        var summary = new TransferSummary();
        summary.Add(1, 100); summary.Add(2, 50); summary.Add(3, 20);
        summary.Finish(1, 100, null, new[] { new TransferDestination("Ammo", 100) });
        Check(!summary.Complete && summary.Requested == 170 && summary.Moved == 100, "Bulk results track one action's requested snapshot.");
        summary.Finish(2, 30, "full", new[] { new TransferDestination("Ammo", 10), new TransferDestination("Overflow", 20) });
        summary.Finish(3, 0, "filter rejected");
        Check(summary.Complete && summary.Moved == 130 && summary.Remaining == 40, "Mixed full/filter results conserve requested accounting.");
        Check(!summary.Finish(2, 30, "duplicate") && summary.Moved == 130, "Duplicate receipts cannot double-credit a transfer summary.");
        Check(!summary.Finish(999, 1, null), "Unrecognized receipt lines cannot alter a summary.");
        string details = summary.Details("Stored", "To");
        Check(details.Contains("Ammo: 110") && details.Contains("Overflow: 20") && details.Contains("full") && details.Contains("filter rejected"),
            "One final report aggregates destination quantities and mixed reasons.");
        var cancelled = new TransferSummary(); cancelled.Add(1, 20); cancelled.Add(2, 30);
        cancelled.Finish(1, 20, null); cancelled.Finish(2, 0, "source changed");
        Check(cancelled.Complete && cancelled.Remaining == 30, "Changed/cancelled source lines remain accounted as unmoved.");
        Reject<ArgumentOutOfRangeException>(() => { var s = new TransferSummary(); s.Add(1, 2); s.Finish(1, 3, null); },
            "Summaries reject more accepted units than requested.");
        var large = new TransferSummary(); large.Add(1, int.MaxValue); large.Add(2, int.MaxValue);
        Check(large.Requested == 2L * int.MaxValue, "Bulk totals do not overflow a single-stack integer.");
        var receipt = new TransferReceipt(300, 210, "partial", Enumerable.Range(0, 20).Select(i => new TransferDestination("Provider " + i, i + 1)));
        Check(receipt.Routes.Count == 9 && receipt.Routes.Sum(r => r.Count) == 210, "Bounded receipt routes retain omitted destination quantities.");
        using (var stream = new MemoryStream())
        {
            var writer = new BinaryWriter(stream); receipt.Write(writer); writer.Flush(); stream.Position = 0;
            var restored = TransferReceipt.Read(new BinaryReader(stream));
            Check(restored.Requested == 300 && restored.Moved == 210 && restored.Reason == "partial" && restored.Routes.Sum(r => r.Count) == 210,
                "Remote receipt serialization preserves counts and bounded routes.");
        }
        var retry = new TransferSummary(); retry.Add(1, 40);
        Reject<ArgumentException>(() => new TransferReceipt(1, 1, null, new[] { new TransferDestination("Wrong", 2) }),
            "Receipt destination totals cannot exceed the actual transfer.");
        Check(!retry.Complete && retry.Moved == 0, "A budget retry has no final receipt yet and contributes no accepted units.");
        retry.Finish(1, 40, null);
        Check(retry.Complete && retry.Moved == 40 && retry.Remaining == 0, "A retried line is credited only at final completion.");
        var bounded = new TransferSummary();
        for (int i = 0; i < 20; i++) { bounded.Add(i, 1); bounded.Finish(i, 1, "reason " + i, new[] { new TransferDestination("route " + i, 1) }); }
        Check(bounded.Details("Stored", "To").Split('\n').Length <= 19 && bounded.Moved == 20,
            "Reports remain bounded without losing total action counts.");
    }

    private static byte[] AliasBytes(ContainerAliases aliases)
    { using (var stream = new MemoryStream()) { var w = new BinaryWriter(stream); aliases.Write(w); w.Flush(); return stream.ToArray(); } }
    private static ContainerAliases LoadAliases(byte[] bytes) => ContainerAliases.Read(new BinaryReader(new MemoryStream(bytes)));
}
