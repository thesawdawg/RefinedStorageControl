using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Routing;
using static Harness;

internal static class RoutingPresetTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var store = new RoutingPresetStore(world);
        var names = new List<string> { "ammo9mmBulletBall", "ammo762mmBulletBall" };
        var rule = new RoutingRule(10, FilterMode.Allow, names); names.Clear();
        Check(rule.Names.Count == 2 && rule.Names[0] == "ammo762mmBulletBall", "Preset snapshot copies and canonically sorts explicit selections.");
        var exported = rule.WithLabel("Ammo box"); ((HashSet<string>)exported.Filter.Names).Clear();
        Check(rule.Names.Count == 2, "Mutable native filter exports cannot change an immutable preset.");
        Reject<NotSupportedException>(() => ((IList<string>)rule.Names).Add("wood"), "Public name collection is immutable.");
        var p = store.Create("alice", " Ammo ", rule); store.Dirty = false;
        Check(p.Name == "Ammo" && p.Revision == 1 && store.List("bob").Length == 0 && store.Get("bob", p.Id) == null,
            "Presets are named private per-player metadata.");
        var old = p; p = store.Replace("alice", p.Id, p.Revision, "Overflow", RoutingRule.Overflow);
        Check(old.Rule.Equals(rule) && p.Revision == 2 && p.Rule.Priority == 100 && p.Rule.Mode == FilterMode.None && p.Rule.Names.Count == 0,
            "Replacement advances revision without mutating old snapshots; Overflow is unfiltered priority 100.");
        Reject<InvalidOperationException>(() => store.Replace("alice", p.Id, old.Revision, "stale", rule), "Stale edit does not overwrite a preset.");
        Reject<InvalidOperationException>(() => store.Delete("bob", p.Id, p.Revision), "Another actor cannot delete a private preset.");
        var merelyNamed = store.Create("alice", "Ammo", RoutingRule.Capture(NodeConfig.Default));
        Check(merelyNamed.Rule.Mode == FilterMode.None && merelyNamed.Rule.Priority == 50, "Suggested names alone do not classify or route items.");
        var unknown = new RoutingRule(0, FilterMode.Allow, new[] { "missingModItem" });
        store.Create("bob", "Unknown retained", unknown);
        var bytes = Save(store); var loaded = Read(bytes, world);
        Check(!loaded.Dirty && Save(loaded).SequenceEqual(bytes) && loaded.Get("alice", p.Id).Revision == p.Revision,
            "World-bound preset codec preserves revisions, private owners and deterministic data.");
        Check(loaded.List("bob")[0].Rule.Names[0] == "missingModItem", "Unknown explicit item names survive without instantiating substitutes.");
        Reject<InvalidDataException>(() => Read(bytes, Guid.NewGuid()), "Metadata from another world is refused.");
        Reject<InvalidDataException>(() => Read(bytes.Concat(new byte[] { 0 }).ToArray(), world), "Trailing preset bytes are refused.");
        foreach (int length in new[] { 0, 4, 8, 20, bytes.Length - 1 })
            Reject<InvalidDataException>(() => Read(bytes.Take(length).ToArray(), world), "Truncated metadata is rejected whole.");
        var bad = bytes.ToArray(); bad[4] = 99;
        Reject<InvalidDataException>(() => Read(bad, world), "Unknown file version does not load as an empty library.");
        bad = bytes.ToArray(); BitConverter.GetBytes(-1).CopyTo(bad, 24);
        Reject<InvalidDataException>(() => Read(bad, world), "Negative preset counts are rejected before allocation.");
        bad = bytes.ToArray(); BitConverter.GetBytes(RoutingPresetStore.MaxPresets + 1).CopyTo(bad, 24);
        Reject<InvalidDataException>(() => Read(bad, world), "Oversized record counts are rejected before allocation.");
        Reject<InvalidDataException>(() => Read(new byte[RoutingPresetSerializer.MaxFileBytes + 1], world), "File size is bounded before parsing.");
        using (var m = new MemoryStream())
        {
            var w = new BinaryWriter(m); w.Write(new byte[] { 82, 83, 67, 80 }); w.Write(1); w.Write(world.ToByteArray()); w.Write(2);
            for (int i = 0; i < 2; i++) { w.Write("alice"); w.Write(p.Id.ToByteArray()); w.Write(1L); w.Write("Same id"); w.Write(100); w.Write(0); w.Write(0); }
            w.Flush(); Reject<InvalidDataException>(() => Read(m.ToArray(), world), "Duplicate owner/preset identity rejects the entire file.");
        }
        Reject<ArgumentException>(() => new RoutingRule(101, FilterMode.None, null), "Out-of-range priority is rejected.");
        Reject<ArgumentException>(() => new RoutingRule(50, (FilterMode)100, null), "Unknown filter mode is rejected.");
        Reject<ArgumentException>(() => new RoutingRule(50, FilterMode.Allow, new[] { "wood", "wood" }), "Duplicate selections are rejected rather than silently changed.");
        Reject<ArgumentException>(() => new RoutingRule(50, FilterMode.Allow, new[] { "bad\nname" }), "Control characters cannot enter filter snapshots.");
        Reject<ArgumentException>(() => new RoutingRule(50, FilterMode.Allow, Enumerable.Range(0, 4097).Select(i => "item" + i)), "Name-count overflow refuses the whole snapshot.");
        Reject<ArgumentException>(() => new RoutingRule(50, FilterMode.Allow, Enumerable.Range(0, 1000).Select(i => new string('x', 100) + i)), "Rule byte overflow refuses the whole snapshot.");
        var quota = new RoutingPresetStore(world);
        for (int i = 0; i < RoutingPresetStore.MaxPerPlayer; i++) quota.Create("alice", "Preset " + i, rule);
        quota.Dirty = false; var before = Save(quota);
        Reject<InvalidOperationException>(() => quota.Create("alice", "too many", rule), "Personal quota is enforced before publication.");
        Check(!quota.Dirty && Save(quota).SequenceEqual(before), "Failed creation never publishes partial metadata.");
        var removed = quota.List("alice")[0]; quota.Delete("alice", removed.Id, removed.Revision);
        Check(quota.Create("alice", "Replacement", rule) != null, "Deletion releases preset capacity.");
        var owners = new RoutingPresetStore(world);
        for (int i = 0; i < RoutingPresetStore.MaxPlayers; i++) owners.Create("owner" + i, "One", RoutingRule.Overflow);
        owners.Dirty = false;
        Reject<InvalidOperationException>(() => owners.Create("extra", "One", rule), "World owner quota is bounded.");
        Check(!owners.Dirty, "Owner quota failure does not publish a new owner.");
        var worldQuota = new RoutingPresetStore(world);
        for (int i = 0; i < RoutingPresetStore.MaxPresets; i++) worldQuota.Create("owner" + i / RoutingPresetStore.MaxPerPlayer, "Preset", RoutingRule.Overflow);
        Reject<InvalidOperationException>(() => worldQuota.Create("extra", "One", rule), "World preset quota is bounded independently of per-player limits.");
        Preview(world, rule);
        Ordering(rule);
    }
    private static void Preview(Guid world, RoutingRule rule)
    {
        var configs = new NodeConfigStore(); configs.Set(10, NodeConfig.Default.WithLabel("Keep this device name"));
        var preview = new RoutingChangePreview(world, "alice", 10, configs.Get(10), rule); int reads = 0, writes = 0;
        NodeConfig ReadCurrent() { reads++; return configs.Get(10); }
        void Publish(NodeConfig c) { writes++; configs.Set(10, c); }
        Reject<InvalidOperationException>(() => preview.Apply(world, "alice", 10, () => false, ReadCurrent, Publish), "Revoked authority prevents confirmation.");
        Check(reads == 0 && writes == 0 && !preview.Consumed, "Unauthorized confirmation neither reads private target settings nor writes them.");
        Reject<InvalidOperationException>(() => preview.Apply(Guid.NewGuid(), "alice", 10, () => true, ReadCurrent, Publish), "World changed invalidates preview.");
        Reject<InvalidOperationException>(() => preview.Apply(world, "bob", 10, () => true, ReadCurrent, Publish), "Actor changed invalidates preview.");
        Reject<InvalidOperationException>(() => preview.Apply(world, "alice", 11, () => true, ReadCurrent, Publish), "Preview cannot be pasted onto an unreviewed target.");
        configs.Set(10, new NodeConfig(20, ItemFilter.None, "Keep this device name"));
        Reject<InvalidOperationException>(() => preview.Apply(world, "alice", 10, () => true, ReadCurrent, Publish), "Changed priority/filter requires a fresh before/after preview.");
        Check(writes == 0, "Stale confirmation leaves target unchanged.");
        preview = new RoutingChangePreview(world, "alice", 10, configs.Get(10), rule);
        configs.Set(10, configs.Get(10).WithLabel("Renamed during review"));
        preview.Apply(world, "alice", 10, () => true, ReadCurrent, Publish);
        Check(writes == 1 && configs.Get(10).Label == "Renamed during review" && RoutingRule.Capture(configs.Get(10)).Equals(rule),
            "Confirmation applies routing only and preserves the latest label, without copying ACL/ownership.");
        Reject<InvalidOperationException>(() => preview.Apply(world, "alice", 10, () => true, ReadCurrent, Publish), "Consumed confirmation cannot publish twice.");
        preview = new RoutingChangePreview(world, "alice", 10, configs.Get(10), RoutingRule.Overflow);
        Reject<IOException>(() => preview.Apply(world, "alice", 10, () => true, ReadCurrent, c => { throw new IOException("save failed"); }), "Publisher failure is surfaced.");
        Check(preview.Consumed && writes == 1, "A failed publisher cannot be blindly retried through the same confirmation.");
    }
    private static void Ordering(RoutingRule rule)
    {
        var providers = new[] { new ProviderInfo(1, rule.Priority, rule.WithLabel("").Filter, false),
            new ProviderInfo(2, 100, ItemFilter.None, false), new ProviderInfo(3, 100, ItemFilter.None, true) };
        Check(ProviderRouting.DepositOrder(providers, "ammo9mmBulletBall").SequenceEqual(new[] { 0, 2, 1 }),
            "Explicit Ammo selection runs before priority-100 destinations; matching preference still breaks equal ties.");
        Check(ProviderRouting.DepositOrder(providers, "wood").SequenceEqual(new[] { 2, 1 }), "Overflow is ordinary unfiltered priority 100, not a guaranteed-last class.");
    }
    private static byte[] Save(RoutingPresetStore store)
    { using (var m = new MemoryStream()) { var w = new BinaryWriter(m); RoutingPresetSerializer.Write(w, store); w.Flush(); return m.ToArray(); } }
    private static RoutingPresetStore Read(byte[] bytes, Guid world)
    { using (var r = new BinaryReader(new MemoryStream(bytes))) return RoutingPresetSerializer.Read(r, world); }
}
