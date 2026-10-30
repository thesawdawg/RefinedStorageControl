using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Config;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;
using static Harness;

internal static class LoadoutTests
{
    internal static LoadoutItem Item(string name, byte variant) => new LoadoutItem(name, new ItemKey(new[] { variant }));
    internal static byte[] Save(LoadoutStore store)
    { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); LoadoutStoreSerializer.Write(w, store); w.Flush(); return s.ToArray(); } }
    internal static LoadoutStore Read(byte[] bytes, Guid world, int profiles = 20, int lines = 40)
    { using (var r = new BinaryReader(new MemoryStream(bytes))) return LoadoutStoreSerializer.Read(r, world, profiles, lines); }
    public static void Run()
    {
        var world = Guid.NewGuid(); var store = new LoadoutStore(world, 2, 2);
        var wood = Item("resourceWood", 1); var ammo = Item("ammo9mm", 2); var variant = Item("resourceWood", 3);
        var p = store.Create("alice", "  Horde night  "); var old = p;
        Check(p.Name == "Horde night" && p.Revision == 1 && store.Get("bob", p.Id) == null && store.List("bob").Length == 0,
            "Profiles are normalized, revisioned and private to the supplied stable player identity.");
        Reject<InvalidOperationException>(() => store.Rename("bob", p.Id, p.Revision, "Stolen"), "Another player cannot edit a profile by knowing its id.");
        store.SetTarget("alice", p.Id, p.Revision, wood, 100); p = store.Get("alice", p.Id);
        Check(old.Lines.Count == 0 && p.Lines.Count == 1 && p.Revision == 2, "Snapshots cannot change behind a preview or editor.");
        Reject<InvalidOperationException>(() => store.SetTarget("alice", p.Id, old.Revision, ammo, 1), "Stale edits cannot replace newer targets.");
        Reject<NotSupportedException>(() => ((IList<LoadoutLine>)p.Lines).Clear(), "Profile line snapshots are immutable.");
        store.Dirty = false;
        Check(!store.SetTarget("alice", p.Id, p.Revision, wood, 100) && !store.Dirty, "Unchanged targets do not consume a revision or dirty the save.");
        store.SetTarget("alice", p.Id, p.Revision, ammo, 50); p = store.Get("alice", p.Id);
        Reject<InvalidOperationException>(() => store.SetTarget("alice", p.Id, p.Revision, variant, 10), "Configured line limits reject additions without evicting an existing variant.");
        var copy = store.Duplicate("alice", p.Id, p.Revision, "Mining");
        store.SetTarget("alice", copy.Id, copy.Revision, wood, 0); copy = store.Get("alice", copy.Id);
        Check(copy.Id != p.Id && copy.Lines.Count == 1 && store.Get("alice", p.Id).Lines.Count == 2, "Duplicate profiles edit independently; zero removes only the selected exact line.");
        Reject<InvalidOperationException>(() => store.Create("alice", "Extra"), "Configured profile limit does not silently replace profiles.");
        store.Create("bob", "Horde night");
        Check(store.List("alice").Length == 2 && store.List("bob").Length == 1, "Equal names and other players' edits do not merge identities.");
        store.Delete("alice", copy.Id, copy.Revision);
        Check(store.Get("alice", copy.Id) == null && store.List("bob").Length == 1, "Deletion affects only the owner's selected identity.");
        Reject<InvalidOperationException>(() => store.Delete("alice", copy.Id, copy.Revision), "A delayed delete cannot target a replacement profile.");
        foreach (string name in new[] { "", " ", "bad\nname", "[red]Bad", new string('a', 41) })
            Reject<ArgumentException>(() => store.Create("alice", name), "Invalid or marked-up profile names are rejected.");
        Reject<ArgumentException>(() => new LoadoutItem("bad", default), "Default item keys cannot become profile lines.");
        Reject<ArgumentException>(() => new LoadoutItem("bad", new ItemKey(new byte[16385])), "Oversized exact item state stays outside the profile format.");
        Reject<ArgumentException>(() => store.SetTarget("alice", p.Id, p.Revision, wood, -1), "Negative target counts are not interpreted as deletion.");
        var bytes = Save(store); var loaded = Read(bytes, world);
        Check(!loaded.Dirty && Save(loaded).SequenceEqual(bytes) && loaded.Get("alice", p.Id).Revision == p.Revision,
            "Versioned world-bound profile serialization round-trips deterministically with exact revisions and references.");
        var lower = Read(bytes, world, 1, 1);
        Check(lower.Get("alice", p.Id).Lines.Count == 2 && lower.List("bob").Length == 1, "Lower configured limits preserve existing saved data.");
        Reject<InvalidOperationException>(() => lower.Create("alice", "New"), "New additions honor lowered profile limits.");
        lower.SetTarget("alice", p.Id, p.Revision, wood, 90); var lp = lower.Get("alice", p.Id);
        lower.SetTarget("alice", p.Id, lp.Revision, ammo, 0);
        Check(lower.Get("alice", p.Id).Lines.Count == 1, "Over-limit profiles can still update or remove existing lines.");
        Reject<InvalidDataException>(() => Read(bytes, Guid.NewGuid()), "Another world cannot import profiles by accident.");
        Reject<InvalidDataException>(() => Read(bytes.Concat(new byte[] { 1 }).ToArray(), world), "Trailing profile data is not silently ignored.");
        foreach (int length in new[] { 0, 1, 12, bytes.Length - 1 })
            Reject<IOException>(() => Read(bytes.Take(length).ToArray(), world), "Truncated profiles fail before replacing the current store.");
        Preview(world, wood, ammo);
        Limits(world);
        Malformed(world);
    }
    private static void Preview(Guid world, LoadoutItem wood, LoadoutItem ammo)
    {
        var store = new LoadoutStore(world); var p = store.Create("alice", "Supplies");
        foreach (var line in new[] { new LoadoutLine(wood, 20), new LoadoutLine(ammo, 10), new LoadoutLine(Item("absentModItem", 4), 5) })
        { p = store.Get("alice", p.Id); store.SetTarget("alice", p.Id, p.Revision, line.Item, line.Target); }
        p = store.Get("alice", p.Id); store.Dirty = false;
        var held = new[] { new LoadoutCount(wood, 5), new LoadoutCount(wood, 6), new LoadoutCount(Item("resourceWood", 9), 100),
            new LoadoutCount(Item("reusedNumericId", 1), 100), new LoadoutCount(ammo, 12) };
        var rows = LoadoutPreview.Build(p, held, new[] { new LoadoutCount(wood, 4), new LoadoutCount(wood, 2), new LoadoutCount(ammo, 99),
            new LoadoutCount(Item("absentModItem", 4), 99) }, item => item.ItemName != "absentModItem");
        Check(rows[0].Held == 11 && rows[0].Missing == 9 && rows[0].Available == 6 && rows[0].AvailableForShortage == 6,
            "Preview aggregates backpack stacks and only offers the accessible portion of a shortage.");
        Check(rows[1].Held == 12 && rows[1].Missing == 0 && rows[1].AvailableForShortage == 0, "Surplus items never become a withdrawal or deposit request.");
        Check(!rows[2].Resolved && rows[2].Missing == 5 && rows[2].Available == 0 && rows[2].AvailableForShortage == 0,
            "Missing or incompatible item references remain visible and cannot request a substitute.");
        Check(!store.Dirty && held[0].Count == 5 && store.Get("alice", p.Id).Revision == p.Revision,
            "Preview reserves and mutates neither stock, backpack nor profile.");
        var enormous = LoadoutPreview.Build(p, new[] { new LoadoutCount(wood, long.MaxValue), new LoadoutCount(wood, 1) }, null, i => true);
        Check(enormous[0].Held == long.MaxValue && enormous[0].Missing == 0, "Large aggregate counts saturate without wrapping into a shortage.");
        store.SetTarget("alice", p.Id, p.Revision, wood, int.MaxValue);
        var largeTarget = LoadoutPreview.Build(store.Get("alice", p.Id), null, new[] { new LoadoutCount(wood, long.MaxValue) }, i => true);
        Check(largeTarget[0].Missing == int.MaxValue && largeTarget[0].AvailableForShortage == int.MaxValue, "Large targets stay within integer request bounds.");
        Reject<ArgumentOutOfRangeException>(() => new LoadoutCount(wood, -1), "Negative stock cannot inflate a preview.");
    }
    private static void Limits(Guid world)
    {
        var warnings = new List<string>();
        var settings = RscSettings.Parse(new[] { new KeyValuePair<string, string>("MaxLoadoutsPerPlayer", "100"),
            new KeyValuePair<string, string>("MaxLoadoutLines", "200") }, warnings);
        Check(settings.MaxLoadoutsPerPlayer == 100 && settings.MaxLoadoutLines == 200 && warnings.Count == 0,
            "Host settings expose bounded configurable profile and line limits.");
        settings = RscSettings.Parse(new[] { new KeyValuePair<string, string>("MaxLoadoutsPerPlayer", "0"),
            new KeyValuePair<string, string>("MaxLoadoutLines", "201") }, warnings);
        Check(settings.MaxLoadoutsPerPlayer == 20 && settings.MaxLoadoutLines == 40 && warnings.Count == 2, "Invalid loadout settings preserve defaults and report warnings.");
        var bounded = new LoadoutStore(world, 100, 1); var big = new LoadoutItem("bigReference", new ItemKey(new byte[16384])); bool stopped = false;
        for (int i = 0; i < 700; i++)
        {
            string actor = "player" + i / 100; var p = bounded.Create(actor, "Profile");
            bounded.Dirty = false;
            try { bounded.SetTarget(actor, p.Id, p.Revision, big, 1); }
            catch (InvalidOperationException)
            { Check(bounded.Get(actor, p.Id).Lines.Count == 0 && !bounded.Dirty, "World reference budget failure is atomic."); stopped = true; break; }
        }
        Check(stopped, "A world-wide reference budget bounds serialized metadata even with many owners.");
        var boundedBytes = Save(bounded);
        Check(boundedBytes.Length < LoadoutStoreSerializer.MaxFileBytes && Read(boundedBytes, world).List("player0").Length == 100,
            "A near-budget world serializes within the file bound and preserves profiles above lowered runtime defaults.");
    }
    private static void Malformed(Guid world)
    {
        foreach (int kind in Enumerable.Range(0, 9))
        {
            using (var s = new MemoryStream())
            {
                var w = new BinaryWriter(s); w.Write(0x5243534c); w.Write(1); w.Write(world.ToByteArray()); w.Write(1);
                if (kind == 0) { w.Write(new byte[] { 255, 255, 255, 255, 7 }); }
                else
                {
                    w.Write("alice"); w.Write(1); w.Write((kind == 1 ? Guid.Empty : Guid.NewGuid()).ToByteArray());
                    w.Write("Profile"); w.Write(kind == 2 ? 0L : 1L); w.Write(kind == 3 ? 201 : 1);
                    if (kind != 3)
                    {
                        w.Write(kind == 4 ? "[bad]" : "item"); w.Write(kind == 5 ? 16385 : 1);
                        w.Write((byte)1); w.Write(kind == 6 ? 0 : 1);
                    }
                    if (kind == 7) { s.Position = 24; w.Write(-1); }
                    if (kind == 8) { s.Position = 4; w.Write(2); }
                }
                w.Flush(); var bytes = s.ToArray();
                if (kind == 0 || kind == 3 || kind == 5 || kind == 7 || kind == 8)
                    Reject<InvalidDataException>(() => Read(bytes, world), "Malformed saved framing and bounds cannot load.");
                else Reject<ArgumentException>(() => Read(bytes, world), "Invalid saved identities, revisions or targets cannot load.");
            }
        }
        for (int kind = 0; kind < 3; kind++)
        {
            using (var s = new MemoryStream())
            {
                var w = new BinaryWriter(s); var id = Guid.NewGuid();
                w.Write(0x5243534c); w.Write(1); w.Write(world.ToByteArray()); w.Write(kind == 0 ? 2 : 1);
                for (int a = 0; a < (kind == 0 ? 2 : 1); a++)
                {
                    w.Write("alice"); w.Write(kind == 1 ? 2 : 1);
                    for (int p = 0; p < (kind == 1 ? 2 : 1); p++)
                    {
                        w.Write(id.ToByteArray()); w.Write("Profile"); w.Write(1L); w.Write(kind == 2 ? 2 : 0);
                        if (kind == 2) for (int i = 0; i < 2; i++)
                        { w.Write("item"); w.Write(1); w.Write((byte)1); w.Write(1); }
                    }
                }
                w.Flush(); var bytes = s.ToArray();
                if (kind == 0) Reject<InvalidDataException>(() => Read(bytes, world), "Duplicate player sections cannot replace another section.");
                else Reject<ArgumentException>(() => Read(bytes, world), "Duplicate profile or item identities cannot merge saved targets.");
            }
        }
        Reject<InvalidDataException>(() => Read(new byte[LoadoutStoreSerializer.MaxFileBytes + 1], world), "Oversized metadata files are refused before parsing.");
    }
}
