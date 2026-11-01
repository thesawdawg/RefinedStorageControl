using System;
using System.IO;
using System.Linq;
using System.Text;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Supply;
using static Harness;

internal static class SupplyBoardTests
{
    private static readonly LoadoutItem Wood = Item("wood", 1), Stone = Item("stone", 2);
    private static LoadoutItem Item(string name, byte key) => new LoadoutItem(name, new ItemKey(new[] { key }));
    private static bool Eligible(LoadoutItem item) => item.Equals(Wood) || item.Equals(Stone);
    private static SupplyRequest Request(SupplyBoardStore s, Guid c, string actor, params LoadoutLine[] lines)
        => s.CreateRequest(actor, c, s.Get(actor, c).Revision, "Build project", lines, Eligible);
    private static SupplyContributionStart Begin(SupplyBoardStore s, Guid c, Guid request, string actor, Guid op, LoadoutItem item, int count)
    {
        var b = s.Get(actor, c); var r = b.Requests.Single(q => q.Id == request);
        return s.BeginContribution(op, actor, c, request, item, count, b.Revision, r.Revision, Eligible);
    }
    private static byte[] Encode(SupplyBoardStore store)
    {
        using (var memory = new MemoryStream())
        { using (var writer = new BinaryWriter(memory, Encoding.UTF8, true)) SupplyBoardSerializer.Write(writer, store); return memory.ToArray(); }
    }
    private static SupplyBoardStore Decode(byte[] bytes, Guid world)
    { using (var reader = new BinaryReader(new MemoryStream(bytes))) return SupplyBoardSerializer.Read(reader, world); }
    public static void Run()
    { MembershipAndRequests(); Contributions(); Quotas(); Codec(); Files(); }
    private static void MembershipAndRequests()
    {
        var s = new SupplyBoardStore(Guid.NewGuid()); Guid c = Guid.NewGuid();
        Reject<ArgumentException>(() => new SupplyBoardStore(Guid.Empty), "Supply requires a world identity.");
        var initial = s.CreateBoard("owner", c);
        Check(initial.Owner == "owner" && initial.Available && initial.Members.SequenceEqual(new[] { "owner" }), "Owner is an explicit initial member.");
        Reject(() => s.Get("stranger", c), "Nonmember cannot view private board requests.");
        Reject(() => s.ListContributions("stranger", c), "Nonmember cannot inspect fulfillment activity.");
        Reject(() => s.SetMember("owner", c, initial.Revision, "owner", false), "Owner cannot revoke self.");
        var board = s.SetMember("owner", c, initial.Revision, "member", true);
        Check(initial.Members.Count == 1 && initial.Revision == 1, "Board snapshots do not change when membership changes.");
        Reject(() => s.SetMember("owner", c, initial.Revision, "other", true), "Membership edits reject stale revisions.");
        Reject(() => s.SetMember("member", c, board.Revision, "other", true), "Member cannot manage allowlist.");
        var r = Request(s, c, "member", new LoadoutLine(Wood, 10), new LoadoutLine(Stone, 3));
        Check(r.Requester == "member" && r.Status == SupplyRequestStatus.Open && r.Title == "Build project", "Members create their own material requests.");
        var draft = Request(s, c, "member");
        Check(draft.Lines.Count == 0 && draft.Status == SupplyRequestStatus.Open, "Named empty draft remains Open.");
        Reject(() => s.AddLine("owner", c, s.Get("owner", c).Revision, draft.Id, draft.Revision, Wood, 3, Eligible), "Owner cannot silently edit another requester's draft.");
        var edited = s.AddLine("member", c, s.Get("member", c).Revision, draft.Id, draft.Revision, Wood, 3, Eligible);
        Check(edited.Lines.Count == 1 && draft.Lines.Count == 0, "Requester appends line and old draft stays immutable.");
        Reject<ArgumentException>(() => s.AddLine("member", c, s.Get("member", c).Revision, draft.Id, edited.Revision, Wood, 4, Eligible), "Draft duplicate exact line rejected.");
        Check(s.Exists(c) && s.IsMember("member", c) && !s.IsMember("stranger", c) && !s.Exists(Guid.NewGuid()), "Metadata-only existence and membership APIs disclose no request contents.");
        Reject<ArgumentException>(() => Request(s, c, "member", new LoadoutLine(Wood, 1), new LoadoutLine(Wood, 2)), "Duplicate exact request lines are rejected.");
        Reject<ArgumentException>(() => Request(s, c, "member", new LoadoutLine(Item("equipment", 3), 1)), "Adapter eligibility rejects equipment and other ineligible references.");
        Reject<ArgumentException>(() => s.CreateRequest("member", c, s.Get("member", c).Revision, "<bad>", new[] { new LoadoutLine(Wood, 1) }, Eligible), "Titles reject markup.");
        board = s.SetMember("owner", c, s.Get("owner", c).Revision, "other", true);
        Reject(() => s.CancelRequest("other", c, board.Revision, r.Id, r.Revision), "Unrelated member cannot cancel another member's request.");
        var cancelled = s.CancelRequest("member", c, board.Revision, r.Id, r.Revision);
        Check(cancelled.Status == SupplyRequestStatus.Cancelled && r.Status == SupplyRequestStatus.Open, "Requester cancels and old request snapshot stays immutable.");
        var second = Request(s, c, "member", new LoadoutLine(Wood, 1));
        Check(s.CancelRequest("owner", c, s.Get("owner", c).Revision, second.Id, second.Revision).Status == SupplyRequestStatus.Cancelled, "Owner can cancel any request.");
        s.MarkUnavailable(c, s.Get("owner", c).Revision);
        Check(!s.Get("member", c).Available, "Removed controller leaves visible unavailable metadata.");
        Reject(() => Request(s, c, "member", new LoadoutLine(Wood, 1)), "Removed board rejects new requests.");
        Reject(() => s.CreateBoard("owner", c), "Removed controller identity cannot be recreated.");
        Guid replacement = Guid.NewGuid(); s.CreateBoard("owner", replacement);
        Check(s.Get("owner", replacement).Requests.Count == 0 && s.Get("owner", c).Requests.Count == 3, "Replacement Guid does not inherit archived requests.");
        Check(!s.Archive(c) && s.Archive(replacement) && !s.Archive(replacement) && !s.Archive(Guid.NewGuid()), "Trusted Archive is idempotent for retired, present and unknown identities.");
    }
    private static void Contributions()
    {
        Guid c = Guid.NewGuid(); var s = new SupplyBoardStore(Guid.NewGuid()); s.CreateBoard("owner", c);
        s.SetMember("owner", c, 1, "member", true);
        var request = Request(s, c, "member", new LoadoutLine(Wood, 10), new LoadoutLine(Stone, 2));
        var board = s.Get("member", c); Guid op = Guid.NewGuid();
        var plan = s.PlanContribution(op, "member", c, request.Id, Wood, 7, board.Revision, request.Revision, Eligible);
        Check(plan.Allowance == 7 && s.ListContributions("member", c).Length == 0
            && s.Get("member", c).Revision == board.Revision && s.Get("member", c).Requests.Single().Lines[0].Reserved == 0,
            "Contribution preflight does not reserve or record credit.");
        var begin = s.BeginContribution(plan); var line = s.Get("member", c).Requests.Single().Lines[0];
        Check(begin.IsNew && begin.Operation.Status == SupplyContributionStatus.Pending && line.Contributed == 0 && line.Reserved == 7 && line.Available == 3, "Begin reserves allowance without crediting a deposit.");
        var retry = s.BeginContribution(plan);
        Check(!retry.IsNew && retry.Operation.OperationId == op, "Repeated begin never authorizes another deposit.");
        Guid second = Guid.NewGuid(); var next = Begin(s, c, request.Id, "owner", second, Wood, 100);
        Check(next.Operation.Allowance == 3, "Concurrent contribution is clamped to unreserved remaining count.");
        Reject(() => Begin(s, c, request.Id, "owner", Guid.NewGuid(), Wood, 1), "Fully reserved line cannot receive another operation.");
        Reject<ArgumentException>(() => s.CompleteContribution(op, 8), "Trusted result cannot exceed reserved allowance.");
        Reject<ArgumentException>(() => s.CompleteContribution(op, -1), "Negative acceptance cannot mutate credit.");
        var done = s.CompleteContribution(op, 5);
        Check(done.Accepted == 5 && done.Status == SupplyContributionStatus.Completed && begin.Operation.Status == SupplyContributionStatus.Pending, "Completion credits trusted accepted count and snapshots remain immutable.");
        Check(s.Get("owner", c).Requests.Single().Status == SupplyRequestStatus.InProgress, "Partial accepted contribution moves request in progress.");
        long rev = s.Get("owner", c).Revision;
        s.CompleteContribution(op, 5); Check(s.Get("owner", c).Revision == rev, "Same receipt completion is idempotent.");
        Reject(() => s.CompleteContribution(op, 4), "Conflicting completion result cannot change a receipt.");
        Reject(() => Begin(s, c, request.Id, "member", op, Wood, 6), "Operation GUID cannot be reused with a different payload.");
        Reject(() => Begin(s, c, request.Id, "owner", op, Wood, 7), "Operation GUID binds contributing actor.");
        s.CompleteContribution(second, 0);
        Check(s.Get("owner", c).Requests.Single().Lines[0].Available == 5, "Known never-routed zero completion releases only its reserved allowance.");
        Check(!Begin(s, c, request.Id, "owner", second, Wood, 100).IsNew, "Zero accepted receipt remains a permanent replay tombstone.");
        var last = Begin(s, c, request.Id, "owner", Guid.NewGuid(), Wood, int.MaxValue); s.CompleteContribution(last.Operation.OperationId, 5);
        var stone = Begin(s, c, request.Id, "member", Guid.NewGuid(), Stone, 2); s.CompleteContribution(stone.Operation.OperationId, 2);
        var fulfilled = s.Get("owner", c).Requests.Single();
        Check(fulfilled.Status == SupplyRequestStatus.Fulfilled && fulfilled.Lines.All(l => l.Contributed == l.Target), "Exact accepted totals fulfill all request lines.");
        Reject(() => Begin(s, c, request.Id, "owner", Guid.NewGuid(), Wood, 1), "Fulfilled state is final and cannot be credited again.");
        Reject(() => s.CancelRequest("owner", c, s.Get("owner", c).Revision, request.Id, fulfilled.Revision), "Fulfilled requests cannot be cancelled/reopened.");

        var r2 = Request(s, c, "member", new LoadoutLine(Wood, 4));
        var pending = Begin(s, c, r2.Id, "member", Guid.NewGuid(), Wood, 4);
        board = s.Get("owner", c); var current = board.Requests.Single(r => r.Id == r2.Id);
        s.CancelRequest("member", c, board.Revision, r2.Id, current.Revision);
        s.SetMember("owner", c, s.Get("owner", c).Revision, "member", false);
        Reject(() => s.GetContribution("member", c, pending.Operation.OperationId), "Revoked actor cannot view receipts.");
        s.MarkUnavailable(c, s.Get("owner", c).Revision);
        s.CompleteContribution(pending.Operation.OperationId, 3);
        current = s.Get("owner", c).Requests.Single(r => r.Id == r2.Id);
        Check(current.Status == SupplyRequestStatus.Cancelled && current.Lines[0].Contributed == 3 && current.Lines[0].Reserved == 0,
            "Trusted completion after cancellation, revocation and removal settles metadata without reopening request.");

        var other = new SupplyBoardStore(Guid.NewGuid()); other.CreateBoard("owner", c);
        Reject<ArgumentException>(() => other.BeginContribution(plan), "Plans are bound to the originating store instance.");
        var s2 = new SupplyBoardStore(Guid.NewGuid()); s2.CreateBoard("owner", c); var r3 = Request(s2, c, "owner", new LoadoutLine(Wood, 2));
        var b3 = s2.Get("owner", c); var stale = s2.PlanContribution(Guid.NewGuid(), "owner", c, r3.Id, Wood, 2, b3.Revision, r3.Revision, Eligible);
        s2.SetMember("owner", c, b3.Revision, "member", true);
        byte[] before = Encode(s2); Reject(() => s2.BeginContribution(stale), "Stale preflight cannot reserve after board edits.");
        Check(Encode(s2).SequenceEqual(before), "Failed stale preflight does not mutate metadata.");
        Reject<ArgumentException>(() => Begin(s2, c, r3.Id, "owner", Guid.NewGuid(), Item("wood", 9), 1), "Same item name with different exact bytes is not a request match.");
        Reject<ArgumentException>(() => Begin(s2, c, r3.Id, "owner", Guid.NewGuid(), Wood, 0), "Begin requires positive requested quantity.");
        var neverRouted = Begin(s2, c, r3.Id, "owner", Guid.NewGuid(), Wood, 1); s2.CompleteContribution(neverRouted.Operation.OperationId, 0);
        var open = s2.Get("owner", c).Requests.Single();
        Check(open.Status == SupplyRequestStatus.Open, "Zero-acceptance receipt keeps request Open.");
        Reject(() => s2.AddLine("owner", c, s2.Get("owner", c).Revision, open.Id, open.Revision, Stone, 1, Eligible),
            "Even completed-zero tombstone permanently locks draft line indices.");
    }
    private static void Quotas()
    {
        Guid c = Guid.NewGuid(); var s = new SupplyBoardStore(Guid.NewGuid()); s.CreateBoard("owner", c);
        for (int i = 1; i < SupplyBoardStore.MaxMembers; i++) s.SetMember("owner", c, s.Get("owner", c).Revision, "member" + i, true);
        byte[] before = Encode(s); Reject(() => s.SetMember("owner", c, s.Get("owner", c).Revision, "excess", true), "Member quota includes owner.");
        Check(before.SequenceEqual(Encode(s)), "Failed member quota is atomic.");
        for (int i = 0; i < SupplyBoardStore.MaxActiveRequests; i++) Request(s, c, "owner", new LoadoutLine(Wood, 1));
        before = Encode(s); Reject(() => Request(s, c, "owner", new LoadoutLine(Wood, 1)), "Active request quota enforced.");
        Check(before.SequenceEqual(Encode(s)), "Failed active request quota does not mutate metadata.");
        foreach (var r in s.Get("owner", c).Requests) s.CancelRequest("owner", c, s.Get("owner", c).Revision, r.Id, r.Revision);
        for (int i = SupplyBoardStore.MaxActiveRequests; i < SupplyBoardStore.MaxRetainedRequests; i++)
        { var r = Request(s, c, "owner", new LoadoutLine(Wood, 1)); s.CancelRequest("owner", c, s.Get("owner", c).Revision, r.Id, r.Revision); }
        before = Encode(s); Reject(() => Request(s, c, "owner", new LoadoutLine(Wood, 1)), "Archive quota never evicts stable request tombstones.");
        Check(before.SequenceEqual(Encode(s)), "Failed retained request quota is atomic.");
        var full = new SupplyBoardStore(Guid.NewGuid());
        for (int i = 0; i < SupplyBoardStore.MaxBoards; i++) full.CreateBoard("owner", Guid.NewGuid());
        before = Encode(full); Reject(() => full.CreateBoard("owner", Guid.NewGuid()), "World board quota enforced.");
        Check(before.SequenceEqual(Encode(full)), "Failed board quota is atomic.");
        var draftStore = new SupplyBoardStore(Guid.NewGuid()); draftStore.CreateBoard("owner", c);
        var draft = Request(draftStore, c, "owner");
        for (int i = 0; i < SupplyBoardStore.MaxLines; i++)
            draft = draftStore.AddLine("owner", c, draftStore.Get("owner", c).Revision, draft.Id, draft.Revision, Item("material", (byte)(i + 1)), 1, _ => true);
        before = Encode(draftStore);
        Reject(() => draftStore.AddLine("owner", c, draftStore.Get("owner", c).Revision, draft.Id, draft.Revision, Stone, 1, _ => true), "Append enforces 16-line cap.");
        Check(before.SequenceEqual(Encode(draftStore)), "Failed line quota does not alter revision or stable indices.");

        // Exercise the byte boundary directly, without allocating 24 MiB of unrelated item references.
        var cap = new SupplyBoardStore(Guid.NewGuid()); cap.CreateBoard("owner", c); var q = Request(cap, c, "owner", new LoadoutLine(Wood, 1));
        cap.MetadataBytes = SupplyBoardStore.MaxMetadataBytes;
        before = Encode(cap); Reject(() => Begin(cap, c, q.Id, "owner", Guid.NewGuid(), Wood, 1), "Global byte quota is checked during preflight.");
        Check(before.SequenceEqual(Encode(cap)) && cap.Get("owner", c).Requests.Single().Lines[0].Reserved == 0, "Failed byte quota cannot reserve or create an operation.");
        cap.MetadataBytes = 0;
        for (int i = 0; i < SupplyBoardStore.MaxReceipts; i++)
        { var started = Begin(cap, c, q.Id, "owner", Guid.NewGuid(), Wood, 1); cap.CompleteContribution(started.Operation.OperationId, 0); }
        Reject(() => Begin(cap, c, q.Id, "owner", Guid.NewGuid(), Wood, 1), "Global permanent receipt quota is enforced before reservation.");
        Check(cap.Get("owner", c).Requests.Single().Lines[0].Reserved == 0 && cap.Operations.Count == SupplyBoardStore.MaxReceipts, "Receipt quota failure leaves reservation and receipt count unchanged.");
    }
    private static void Codec()
    {
        Guid world = Guid.NewGuid(), c = Guid.NewGuid(); var s = new SupplyBoardStore(world); s.CreateBoard("owner", c);
        var r = Request(s, c, "owner", new LoadoutLine(Wood, 10));
        Guid pending = Guid.NewGuid(), completed = Guid.NewGuid(), zero = Guid.NewGuid();
        Begin(s, c, r.Id, "owner", pending, Wood, 6); Begin(s, c, r.Id, "owner", completed, Wood, 3); s.CompleteContribution(completed, 2);
        Begin(s, c, r.Id, "owner", zero, Wood, 1); s.CompleteContribution(zero, 0);
        byte[] bytes = Encode(s); var copy = Decode(bytes, world); var row = copy.Get("owner", c).Requests.Single().Lines.Single();
        Check(Encode(copy).SequenceEqual(bytes) && !copy.Dirty, "Whole-world codec roundtrips deterministically without dirtying.");
        Guid draftController = Guid.NewGuid(); copy.CreateBoard("owner", draftController); var draft = Request(copy, draftController, "owner");
        Check(Decode(Encode(copy), world).Get("owner", draftController).Requests.Single().Status == SupplyRequestStatus.Open,
            "Empty draft stays Open after serialization instead of vacuous fulfillment.");
        Check(row.Contributed == 2 && row.Reserved == 6 && row.Available == 2, "Restart retains pending headroom and reconstructs accepted credit from receipts.");
        Check(!Begin(copy, c, r.Id, "owner", pending, Wood, 6).IsNew && !Begin(copy, c, r.Id, "owner", zero, Wood, 1).IsNew, "Pending and completed-zero operations cannot replay after reload.");
        copy.CompleteContribution(completed, 2); Check(copy.Get("owner", c).Requests.Single().Lines[0].Contributed == 2, "Completed contribution cannot double-credit after reload.");
        Reject<InvalidDataException>(() => Decode(bytes, Guid.NewGuid()), "Codec rejects wrong world.");
        var bad = (byte[])bytes.Clone(); bad[4] = 99; Reject<InvalidDataException>(() => Decode(bad, world), "Codec rejects future version.");
        bad = (byte[])bytes.Clone(); bad[30] ^= 1; Reject<InvalidDataException>(() => Decode(bad, world), "Checksum detects otherwise parseable metadata corruption.");
        Reject<InvalidDataException>(() => Decode(bytes.Take(bytes.Length - 1).ToArray(), world), "Truncated metadata fails closed.");
        Reject<InvalidDataException>(() => Decode(bytes.Concat(new byte[] { 0 }).ToArray(), world), "Trailing metadata fails closed.");
        Reject<InvalidDataException>(() => Decode(new byte[SupplyBoardSerializer.MaxFileBytes + 1], world), "Whole-world file size is bounded.");
        // Writer is intentionally not a repair API; semantic decoder checks apply even to a valid checksum.
        s.Boards[c].Members.Remove("owner"); Reject<InvalidDataException>(() => Decode(Encode(s), world), "Codec rejects owner missing from allowlist.");
        s.Boards[c].Members.Add("owner"); s.Operations[completed].Accepted = 10;
        Reject<InvalidDataException>(() => Decode(Encode(s), world), "Codec rejects receipt acceptance beyond its reservation.");
    }
    private static void Files()
    {
        string dir = Path.Combine(Path.GetTempPath(), "RscSupplyTests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "supply.dat"); Guid world = Guid.NewGuid(), c = Guid.NewGuid();
        try
        {
            var store = SupplyBoardFiles.Read(path, world); SupplyBoardFiles.Write(path, store);
            Check(!File.Exists(path) && !store.Dirty, "Reading and saving a clean new world creates no file.");
            store.CreateBoard("owner", c); SupplyBoardFiles.Write(path, store);
            var r = Request(store, c, "owner", new LoadoutLine(Wood, 10)); SupplyBoardFiles.Write(path, store);
            Guid op = Guid.NewGuid(); Begin(store, c, r.Id, "owner", op, Wood, 10); SupplyBoardFiles.Write(path, store);
            var restart = SupplyBoardFiles.Read(path, world);
            Check(restart.GetContribution("owner", c, op).Status == SupplyContributionStatus.Pending && restart.Get("owner", c).Requests.Single().Lines[0].Available == 0,
                "Durable Begin survives interruption without guessed replay or credit.");
            restart.CompleteContribution(op, 7); SupplyBoardFiles.Write(path, restart);
            Check(SupplyBoardFiles.Read(path, world).GetContribution("owner", c, op).Accepted == 7 && File.Exists(path + ".bak") && !File.Exists(path + ".tmp"), "Validated atomic publication retains completed receipt.");
            File.WriteAllBytes(path + ".bak", new byte[] { 8, 9 });
            restart.SetMember("owner", c, restart.Get("owner", c).Revision, "first", true); SupplyBoardFiles.Write(path, restart);
            Check(File.ReadAllBytes(path + ".bak").SequenceEqual(new byte[] { 8, 9 }), "Publication never overwrites a corrupt forensic generation.");
            var stale = store; var latest = SupplyBoardFiles.Read(path, world); byte[] primary = File.ReadAllBytes(path);
            stale.CompleteContribution(op, 0);
            Reject<IOException>(() => SupplyBoardFiles.Write(path, stale), "Stale writer cannot erase receipts from a newer primary.");
            Check(File.ReadAllBytes(path).SequenceEqual(primary) && File.Exists(path + ".tmp"), "Publication conflict preserves primary and exclusive candidate.");
            Reject<IOException>(() => SupplyBoardFiles.Read(path, world), "Existing primary plus interrupted candidate fails closed.");
            byte[] candidate = File.ReadAllBytes(path + ".tmp");
            latest.SetMember("owner", c, latest.Get("owner", c).Revision, "member", true);
            Reject<IOException>(() => SupplyBoardFiles.Write(path, latest), "Exclusive candidate is never overwritten.");
            Check(File.ReadAllBytes(path + ".tmp").SequenceEqual(candidate), "Conflicting candidate bytes are preserved.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path, new byte[] { 1, 2, 3 }); byte[] backup = File.ReadAllBytes(path + ".bak");
            Reject<IOException>(() => SupplyBoardFiles.Read(path, world), "Corrupt primary never falls back to a valid older backup.");
            Check(File.ReadAllBytes(path).SequenceEqual(new byte[] { 1, 2, 3 }) && File.ReadAllBytes(path + ".bak").SequenceEqual(backup), "Corruption preserves both generations.");
            Reject<IOException>(() => SupplyBoardFiles.Write(path, latest), "Write cannot replace corrupt primary with a fresh valid candidate.");
            Check(File.Exists(path + ".tmp") && File.ReadAllBytes(path).Length == 3, "Corrupt-primary write preserves validated candidate and corruption.");
            File.Delete(path + ".tmp"); File.Delete(path);
            Reject<IOException>(() => SupplyBoardFiles.Read(path, world), "Backup-only history never becomes a fresh world or fallback.");
            File.Delete(path + ".bak"); File.WriteAllBytes(path + ".tmp", new byte[] { 5 });
            Reject<IOException>(() => SupplyBoardFiles.Read(path, world), "Orphaned first-publish candidate blocks fresh-state creation.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path + ".forensic", new byte[] { 7 });
            Reject<IOException>(() => SupplyBoardFiles.Read(path, world), "Other retained history also blocks empty-world reset.");
        }
        finally
        { foreach (string file in Directory.GetFiles(dir)) File.Delete(file); Directory.Delete(dir); }
    }
}
