using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Routing;
using static Harness;

internal static class LoadoutCaptureTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var window = Guid.NewGuid(); var store = new LoadoutStore(world);
        var saved = store.Create("alice", "Existing"); store.Dirty = false; var before = LoadoutTests.Save(store);
        var wood = LoadoutTests.Item("wood", 1); var ammo = LoadoutTests.Item("ammo", 2);
        var otherVariant = LoadoutTests.Item("wood", 3);
        var source = new List<LoadoutCount> { new LoadoutCount(wood, 6), new LoadoutCount(wood, 4),
            new LoadoutCount(ammo, 2), new LoadoutCount(otherVariant, 5) };
        var session = new LoadoutDraftSession(); session.Bind(world, "alice", window); int snapshots = 0;
        var begin = new LoadoutEditRequest { Action = LoadoutEditAction.BeginCapture, Profile = saved.Id };
        LoadoutEditResult Apply(LoadoutEditRequest request) => LoadoutEdits.Apply(store, "alice", request, i => false, session,
            () => { snapshots++; return source; });
        Apply(begin); var draft = session.Draft;
        Check(draft.Lines.Count == 3 && draft.Lines[0].Target == 10 && draft.Lines[2].Item.Equals(otherVariant) && snapshots == 1,
            "Capture combines exact backpack supplies while preserving distinct variants and first-seen order.");
        Check(!store.Dirty && LoadoutTests.Save(store).SequenceEqual(before), "Capture does not create a profile, change existing data or dirty a save.");
        source.Clear();
        Apply(new LoadoutEditRequest { Action = LoadoutEditAction.Query, Profile = draft.Id });
        Check(session.Draft.Lines[0].Target == 10 && snapshots == 1, "Later backpack changes and polling do not recapture the draft.");
        Reject<InvalidOperationException>(() => Apply(begin), "Starting another capture cannot overwrite edits in the active draft.");
        Check(snapshots == 1, "Duplicate capture refusal happens before another native snapshot is read.");
        Reject<InvalidOperationException>(() => Apply(new LoadoutEditRequest { Action = LoadoutEditAction.Delete,
            Profile = saved.Id, Revision = saved.Revision }), "Saved-profile edits cannot accidentally act on a capture preview.");
        Apply(new LoadoutEditRequest { Action = LoadoutEditAction.EditCaptureLine, Profile = draft.Id, Revision = draft.Revision, Line = 0, Target = 15 });
        Check(draft.Lines[0].Target == 10 && session.Draft.Lines[0].Target == 15, "Draft snapshots are immutable and edited targets advance only the draft.");
        Reject<InvalidOperationException>(() => Apply(new LoadoutEditRequest { Action = LoadoutEditAction.EditCaptureLine,
            Profile = draft.Id, Revision = draft.Revision, Line = 1, Target = 0 }), "Stale draft revision cannot remove a shifted line.");
        draft = session.Draft;
        Apply(new LoadoutEditRequest { Action = LoadoutEditAction.EditCaptureLine, Profile = draft.Id, Revision = draft.Revision, Line = 1, Target = 0 });
        draft = session.Draft;
        Check(draft.Lines.Count == 2 && !store.Dirty && source.Count == 0, "Zero excludes a captured line without touching inventory or profile persistence.");
        var confirm = new LoadoutEditRequest { Action = LoadoutEditAction.ConfirmCapture, Profile = draft.Id, Revision = draft.Revision, Name = "Captured" };
        var sequence = new TransferRequestSequence(); var epoch = Guid.NewGuid(); Guid id = Guid.Empty;
        if (sequence.TryAccept(epoch, 1)) id = Apply(confirm).Selected;
        if (sequence.TryAccept(epoch, 1)) Apply(confirm);
        Check(id != Guid.Empty && id != draft.Id && store.Get("alice", id).Lines[0].Target == 15
            && store.List("alice").Length == 2 && session.Draft == null, "Explicit confirmation publishes one new profile with all edited targets.");
        Reject<InvalidOperationException>(() => Apply(confirm), "A second confirmation cannot publish another profile after the draft is consumed.");
        var resync = Apply(new LoadoutEditRequest { Action = LoadoutEditAction.Query, Profile = draft.Id });
        Check(resync.Selected == id && snapshots == 1, "Lost-confirmation acknowledgement resynchronizes to the result without repeating capture or publication.");
        Check(store.Get("alice", saved.Id).Lines.Count == 0 && store.Get("bob", id) == null,
            "Capture publication preserves the original profile and actor privacy.");
        var loaded = LoadoutTests.Read(LoadoutTests.Save(store), world);
        Check(loaded.Get("alice", id).Lines.Count == 2, "Only the confirmed profile survives ordinary metadata serialization.");
        Limits(world, wood, ammo); Binding(world, wood); Codec(wood);
    }
    private static void Limits(Guid world, LoadoutItem wood, LoadoutItem ammo)
    {
        var store = new LoadoutStore(world, 2, 1); var original = store.Create("alice", "Original"); store.Dirty = false;
        var session = new LoadoutDraftSession(); session.Bind(world, "alice", Guid.NewGuid());
        session.Begin(new[] { new LoadoutCount(wood, 1), new LoadoutCount(ammo, 2) }, original.Id);
        var d = session.Draft; var bytes = LoadoutTests.Save(store);
        Reject<InvalidOperationException>(() => session.Confirm(store, "alice", d.Id, d.Revision, "Too many"),
            "Over-limit capture can be reviewed but cannot silently truncate or partially publish.");
        Check(session.Draft.Lines.Count == 2 && !store.Dirty && LoadoutTests.Save(store).SequenceEqual(bytes),
            "Failed confirmation preserves the full editable draft and all stored profiles.");
        Reject<ArgumentException>(() => session.Confirm(store, "alice", d.Id, d.Revision, " "),
            "An invalid confirmation name cannot publish capture metadata.");
        Check(session.Draft.Id == d.Id && !store.Dirty && LoadoutTests.Save(store).SequenceEqual(bytes),
            "Name validation failure preserves the draft for correction.");
        session.SetTarget(d.Id, d.Revision, 1, 0); d = session.Draft;
        session.Confirm(store, "alice", d.Id, d.Revision, "Within limit");
        var full = new LoadoutDraftSession(); full.Bind(world, "alice", Guid.NewGuid()); full.Begin(new[] { new LoadoutCount(wood, 1) }, original.Id);
        var f = full.Draft; bytes = LoadoutTests.Save(store); store.Dirty = false;
        Reject<InvalidOperationException>(() => full.Confirm(store, "alice", f.Id, f.Revision, "Third"), "Profile cap is checked before any captured profile is created.");
        Check(LoadoutTests.Save(store).SequenceEqual(bytes) && full.Draft != null && !store.Dirty,
            "Profile-cap failure is atomic and retains the review draft.");
        full.Discard(f.Id, f.Revision);
        Check(full.Draft == null && !store.Dirty, "Discard never modifies a saved profile.");
        foreach (var counts in new[] { Array.Empty<LoadoutCount>(), new[] { new LoadoutCount(wood, (long)int.MaxValue + 1) },
            new[] { new LoadoutCount(wood, int.MaxValue), new LoadoutCount(wood, 1) } })
        {
            var failed = new LoadoutDraftSession(); failed.Bind(world, "alice", Guid.NewGuid());
            Reject<InvalidOperationException>(() => failed.Begin(counts, Guid.Empty), "Empty or overflowing capture is refused without target truncation.");
            Check(failed.Draft == null, "Failed capture cannot leave a partial draft.");
        }
        var many = new LoadoutDraftSession(); many.Bind(world, "alice", Guid.NewGuid());
        Reject<InvalidOperationException>(() => many.Begin(Enumerable.Range(0, 201).Select(i => new LoadoutCount(
            LoadoutTests.Item("item" + i, 1), 1)), Guid.Empty), "Hard variant bound rejects the whole capture.");
        Check(many.Draft == null, "Hard-limit refusal cannot silently keep only an early subset.");
        var duplicates = new LoadoutStore(world);
        Reject<ArgumentException>(() => duplicates.CreateFromLines("bob", "Invalid", new[] { new LoadoutLine(wood, 1), new LoadoutLine(wood, 2) }),
            "Atomic publication refuses duplicate exact references before creating a profile.");
        Check(duplicates.List("bob").Length == 0, "Rejected bulk publication cannot leave an empty profile behind.");
    }
    private static void Binding(Guid world, LoadoutItem wood)
    {
        var s = new LoadoutDraftSession(); var window = Guid.NewGuid(); s.Bind(world, "alice", window);
        s.Begin(new[] { new LoadoutCount(wood, 1) }, Guid.Empty); var d = s.Draft;
        s.Bind(world, "alice", window);
        Check(s.Draft.Id == d.Id, "Ordinary polling preserves the same bound capture.");
        Reject<InvalidOperationException>(() => s.Confirm(new LoadoutStore(world), "bob", d.Id, d.Revision, "Wrong actor"),
            "Another actor cannot publish a captured draft.");
        Reject<InvalidOperationException>(() => s.Confirm(new LoadoutStore(Guid.NewGuid()), "alice", d.Id, d.Revision, "Wrong world"),
            "Another world cannot publish the draft.");
        s.Bind(world, "alice", Guid.NewGuid());
        Check(s.Draft == null, "A reopened window abandons the unsaved draft.");
        Reject<InvalidOperationException>(() => s.Discard(d.Id, d.Revision), "An old window's draft nonce cannot address a new session.");
        s.Begin(new[] { new LoadoutCount(wood, 2) }, Guid.Empty); s.Bind(world, "bob", Guid.NewGuid());
        Check(s.Draft == null, "Binding another actor clears prior private draft references.");
    }
    private static void Codec(LoadoutItem wood)
    {
        var view = new LoadoutEditorView { DraftId = Guid.NewGuid(), DraftRevision = 2, TotalLines = 1, NextLine = 1 };
        view.Lines.Add(new LoadoutEditorRow { Index = 0, Item = wood, Label = "Wood", Target = 12 });
        var copy = LoadoutEditorView.Read(view.Encode());
        Check(copy.Selected == Guid.Empty && copy.DraftId == view.DraftId && copy.DraftRevision == 2 && copy.Lines[0].Target == 12,
            "Capture pages round-trip without pretending the draft is a saved profile.");
        view.DraftRevision = 0;
        Reject<InvalidDataException>(() => LoadoutEditorView.Read(view.Encode()), "Draft identity requires a valid positive revision.");
        view.DraftId = Guid.Empty; view.DraftRevision = 1;
        Reject<InvalidDataException>(() => LoadoutEditorView.Read(view.Encode()), "A revision without a draft identity is rejected.");
        foreach (var action in new[] { LoadoutEditAction.EditCaptureLine, LoadoutEditAction.ConfirmCapture, LoadoutEditAction.DiscardCapture })
            Reject<InvalidDataException>(() => new LoadoutEditRequest { Action = action }.Encode(), "Capture mutations require exact draft identity and revision.");
    }
}
