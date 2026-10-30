using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Diagnostics;
using static Harness;

internal static class LoadoutEditorTests
{
    public static void Run()
    {
        Commands(); Codec(); Eligibility(); BackpackSnapshot();
    }
    private static void Commands()
    {
        var store = new LoadoutStore(Guid.NewGuid()); var epoch = Guid.NewGuid(); var sequence = new TransferRequestSequence();
        var q = new LoadoutEditRequest { Action = LoadoutEditAction.Create, Name = "Supplies" };
        Guid selected = Guid.Empty;
        if (sequence.TryAccept(epoch, 1)) selected = LoadoutEdits.Apply(store, "alice", q, i => true).Selected;
        if (sequence.TryAccept(epoch, 1)) LoadoutEdits.Apply(store, "alice", q, i => true);
        Check(selected != Guid.Empty && store.List("alice").Length == 1, "Duplicate edit request cannot create a second profile through the shared sequence guard.");
        Check(!sequence.TryAccept(Guid.NewGuid(), 2), "Changing epoch on the same authenticated connection cannot reset metadata replay history.");
        q = new LoadoutEditRequest { Action = LoadoutEditAction.Rename, Profile = selected, Revision = 1, Name = "Stolen" };
        Reject<InvalidOperationException>(() => LoadoutEdits.Apply(store, "bob", q, i => true), "Edit dispatcher scopes every lookup to the trusted actor, not the supplied profile id.");
        var item = new LoadoutItem("wood", new ItemKey(new byte[] { 9, 0, 4, 0 }));
        q = new LoadoutEditRequest { Action = LoadoutEditAction.AddItem, Profile = selected, Revision = 1, Item = item, Target = 20 };
        Reject<InvalidOperationException>(() => LoadoutEdits.Apply(store, "alice", q, i => false), "New references require current adapter supply/source authority.");
        Check(store.Get("alice", selected).Lines.Count == 0, "Denied selection leaves the profile unchanged.");
        LoadoutEdits.Apply(store, "alice", q, i => true);
        var p = store.Get("alice", selected);
        Check(p.Revision == 2 && p.Lines.Single().Target == 20, "Accepted selection creates only reference metadata.");
        q = new LoadoutEditRequest { Action = LoadoutEditAction.SetLine, Profile = selected, Revision = 1, Line = 0, Target = 50 };
        Reject<InvalidOperationException>(() => LoadoutEdits.Apply(store, "alice", q, i => true), "An edit selected before a refresh cannot upgrade its frozen revision.");
        q.Revision = p.Revision; LoadoutEdits.Apply(store, "alice", q, i => false);
        p = store.Get("alice", selected);
        Check(p.Lines[0].Target == 50, "Owned existing references remain editable after stock disappears or resolution becomes unavailable.");
        q = new LoadoutEditRequest { Action = LoadoutEditAction.Duplicate, Profile = selected, Revision = p.Revision, Name = "Copy" };
        var copy = LoadoutEdits.Apply(store, "alice", q, null).Selected;
        Check(copy != selected && store.Get("alice", copy).Lines.Single().Item.Equals(item), "Copy dispatch preserves exact references under a new identity.");
        q = new LoadoutEditRequest { Action = LoadoutEditAction.SetLine, Profile = selected, Revision = p.Revision, Line = 0, Target = 0 };
        LoadoutEdits.Apply(store, "alice", q, null);
        Check(store.Get("alice", selected).Lines.Count == 0 && store.Get("alice", copy).Lines.Count == 1,
            "Zero removes an owned indexed line without deleting copied supplies.");
        q = new LoadoutEditRequest { Action = LoadoutEditAction.Delete, Profile = copy, Revision = 1 };
        LoadoutEdits.Apply(store, "alice", q, null);
        Check(store.Get("alice", copy) == null && store.Get("alice", selected) != null, "Delete dispatch affects only the selected private profile.");
    }
    private static void Codec()
    {
        var item = new LoadoutItem("supply", new ItemKey(new byte[] { 9, 0, 4, 0 }));
        var request = new LoadoutEditRequest { Action = LoadoutEditAction.AddItem, Profile = Guid.NewGuid(), Revision = 12,
            Item = item, Target = 999, LineStart = 4, StockStart = 19 };
        var bytes = request.Encode(); var loaded = LoadoutEditRequest.Read(bytes);
        Check(loaded.Profile == request.Profile && loaded.Revision == 12 && loaded.Item.Equals(item)
            && loaded.LineStart == 4 && loaded.StockStart == 19 && loaded.Target == 999, "Editor requests preserve exact item and stale-edit/page boundaries.");
        foreach (int size in new[] { 0, 1, 20, bytes.Length - 1 })
            Reject<IOException>(() => LoadoutEditRequest.Read(bytes.Take(size).ToArray()), "Truncated request is rejected before application.");
        Reject<InvalidDataException>(() => LoadoutEditRequest.Read(bytes.Concat(new byte[] { 1 }).ToArray()), "Trailing request bytes cannot smuggle another action.");
        var flag = new LoadoutEditRequest().Encode(); flag[flag.Length - 1] = 2;
        Reject<InvalidDataException>(() => LoadoutEditRequest.Read(flag), "Noncanonical request flags are refused.");
        foreach (var invalid in new[] {
            new LoadoutEditRequest { Action = (LoadoutEditAction)255 },
            new LoadoutEditRequest { Name = new string('a', 41) },
            new LoadoutEditRequest { LineStart = 200 },
            new LoadoutEditRequest { StockStart = 1000001 },
            new LoadoutEditRequest { Target = -1 },
            new LoadoutEditRequest { Action = LoadoutEditAction.Delete, Profile = Guid.NewGuid(), Revision = 0 },
            new LoadoutEditRequest { Action = LoadoutEditAction.SetLine, Profile = Guid.NewGuid(), Revision = 1 },
            new LoadoutEditRequest { Action = LoadoutEditAction.AddItem, Profile = Guid.NewGuid(), Revision = 1 } })
            Reject<InvalidDataException>(() => invalid.Encode(), "Invalid command shape cannot be sent or applied.");
        var view = new LoadoutEditorView { Selected = Guid.NewGuid(), TotalLines = 200, TotalStock = 1000000 };
        for (int i = 0; i < 100; i++) view.Profiles.Add(new LoadoutSummary {
            Id = i == 0 ? view.Selected : Guid.NewGuid(), Revision = i + 1, Name = new string('\u4e00', 40), Lines = i == 0 ? 200 : 0 });
        var large = new LoadoutItem(new string('\u4e00', 256), new ItemKey(new byte[16384]));
        var candidates = Enumerable.Range(0, 12).Select(i => new LoadoutEditorRow { Index = i, Item = large,
            Label = new string('\u4e00', 256), Target = 10, Available = long.MaxValue, Resolved = true });
        view.Lines = LoadoutEditorView.Page(candidates); view.Stock = LoadoutEditorView.Page(candidates);
        view.NextLine = view.Lines.Count; view.NextStock = view.Stock.Count;
        Check(view.Lines.Count == 1 && view.Stock.Count == 1, "Large references adapt page size instead of overflowing or truncating a row.");
        var body = view.Encode(); var result = LoadoutEditorView.Read(body);
        Check(body.Length < LoadoutWire.MaxBytes && result.Profiles.Count == 100 && result.Lines[0].Item.Equals(large)
            && result.Stock[0].Available == long.MaxValue, "Maximum-size names, references and private profile list fit one bounded view.");
        Check(LoadoutEditorView.Page(Enumerable.Range(0, 8).Select(i => new LoadoutEditorRow {
            Index = i, Label = "small", Item = item })).Count == 6, "Ordinary supply pages use all six UI rows.");
        foreach (int size in new[] { 0, 4, body.Length - 1 })
            Reject<IOException>(() => LoadoutEditorView.Read(body.Take(size).ToArray()), "Incomplete response cannot populate partial private state.");
        Reject<InvalidDataException>(() => LoadoutEditorView.Read(new byte[LoadoutWire.MaxBytes + 1]), "Oversized response is rejected before decoding.");
        view.NextLine++;
        Reject<InvalidDataException>(() => LoadoutEditorView.Read(view.Encode()), "Response page markers must match actual returned row count.");
        view.NextLine--; view.Profiles[1].Id = view.Selected;
        Reject<InvalidDataException>(() => LoadoutEditorView.Read(view.Encode()), "Duplicate private profile identities cannot replace an existing summary.");
        view.Profiles[1].Id = Guid.NewGuid(); view.Selected = Guid.NewGuid();
        Reject<InvalidDataException>(() => LoadoutEditorView.Read(view.Encode()), "An unknown selected profile cannot bind the editor to arbitrary metadata.");
    }
    private static void Eligibility()
    {
        Check(LoadoutItemRules.Allows(true, 100, false, false, false), "Stackable supplies are eligible.");
        Check(!LoadoutItemRules.Allows(false, 100, false, false, false) && !LoadoutItemRules.Allows(true, 1, false, false, false),
            "Unstackable definitions do not become supplies through a larger requested target.");
        Check(!LoadoutItemRules.Allows(true, 100, true, false, false), "Stack-size overrides do not admit quality equipment.");
        Check(!LoadoutItemRules.Allows(true, 100, false, true, false) && !LoadoutItemRules.Allows(true, 100, false, false, true),
            "Disks and equipment are excluded even when a mod makes them stackable.");
        var item = new LoadoutItem("wood", new ItemKey(new byte[] { 9, 0, 4, 0 }));
        Check(LoadoutItemRules.HasCanonicalType(item, t => t == 4 ? "wood" : null), "Inspected header maps to its original canonical type name.");
        Check(!LoadoutItemRules.HasCanonicalType(item, t => "otherModItem") && !LoadoutItemRules.HasCanonicalType(item, t => null),
            "Reused numeric ids and missing types are unresolved before native item reconstruction.");
        Check(LoadoutItemRules.HasCanonicalType(new LoadoutItem("block", new ItemKey(new byte[] { 9, 1, 4, 0 })),
            t => t == 65540 ? "block" : null), "High item ids retain the inspected header extension.");
        foreach (var key in new[] { new byte[] { 0 }, new byte[] { 8, 0, 4, 0 }, new byte[] { 9, 4, 4, 0 } })
            Check(!LoadoutItemRules.HasCanonicalType(new LoadoutItem("wood", new ItemKey(key)), t => "wood"),
                "Unknown or incomplete headers cannot trigger canonical-name admission.");
    }
    private static void BackpackSnapshot()
    {
        byte[] Body(byte bagVersion = 2, ushort gridVersion = 2, int width = 2, byte locksFlag = 1)
        {
            using (var s = new MemoryStream())
            {
                var w = new BinaryWriter(s); w.Write(bagVersion); w.Write(gridVersion); w.Write(width); w.Write(1); w.Write((short)2);
                w.Write((ushort)3); w.Write(CompositeStorageTests.Item(seed: 42)); w.Write((ushort)0);
                w.Write(locksFlag); if (locksFlag == 1) { w.Write((byte)2); w.Write((byte)1); }
                w.Write(true); w.Write(10); w.Write(false); w.Write(false); w.Write(true);
                w.Write((ushort)1); w.Write((ushort)8); w.Write(CompositeStorageTests.Item(metadata: 99));
                w.Write(0L); w.Write(true); w.Flush(); return s.ToArray();
            }
        }
        LoadoutBackpackItem[] Read(byte[] b) => LoadoutBackpackReader.Read(b, r => CompositeStorageReader.SkipItem(r, t => false));
        var bytes = Body(); var rows = Read(bytes);
        Check(rows.Length == 1 && rows[0].Count == 3 && rows[0].Key.ToArray().SequenceEqual(CompositeStorageTests.Item(seed: 42)),
            "Backpack readback preserves raw item state and counts owned locked slots without counting preference copies.");
        Reject<InvalidDataException>(() => Read(Body(bagVersion: 1)), "Legacy bag layout cannot authorize profile selection.");
        Reject<InvalidDataException>(() => Read(Body(gridVersion: 3)), "Unknown grid version cannot authorize profile selection.");
        Reject<InvalidDataException>(() => Read(Body(width: -1)), "Invalid grid dimensions cannot authorize profile selection.");
        Reject<InvalidDataException>(() => Read(Body(locksFlag: 2)), "Unknown lock presence flags are not guessed.");
        foreach (int n in new[] { 0, 1, 15, bytes.Length - 1 })
            Reject<IOException>(() => Read(bytes.Take(n).ToArray()), "Incomplete trailing backpack data rejects even an earlier valid matching slot.");
        Reject<InvalidDataException>(() => Read(bytes.Concat(new byte[] { 1 }).ToArray()), "Trailing backpack bytes do not silently create membership proof.");
        Reject<InvalidDataException>(() => Read(new byte[LoadoutBackpackReader.MaxBytes + 1]), "Backpack membership validation is bounded before decoding.");
    }
}
