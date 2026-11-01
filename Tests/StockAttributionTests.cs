using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Crafting;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using RefinedStorageControl.Storage;
using static Harness;

internal static class StockAttributionTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var controller = Guid.NewGuid(); var item = LoadoutTests.Item("ammo", 1);
        var variant = LoadoutTests.Item("ammo", 2); var binding = new CraftOutputAttribution(world, controller, item, 10);
        var store = new CraftJobStore(); int id = store.NewId();
        store.Add(new CraftJob { Id = id, Requester = "alice", Controller = 77, Station = 78, Node = 79,
            Recipe = "ammoRecipe", OutputItem = "ammo", Crafts = 5, Completed = 20, Owed = 10, Attribution = binding });
        store.Bank("alice", new XpGrant { Recipe = "ammoRecipe", Item = "ammo", Exp = 5, Count = 2 });
        var bytes = Save(store); var read = Read(bytes); var loaded = read.Get(id);
        Check(BitConverter.ToInt32(bytes, 4) == 2 && !read.Dirty && Save(read).SequenceEqual(bytes), "RSCJ v2 roundtrip is deterministic and clean.");
        Check(loaded.Attribution.World == world && loaded.Attribution.Controller == controller && loaded.Attribution.PerCraft == 10
            && loaded.Attribution.Output.Equals(item), "New-job exact output, effective batch and native controller/world binding survive restart metadata.");
        Check(loaded.Owed == 10 && loaded.Completed == 20 && read.Banked("alice").Single().Count == 2,
            "Adding progress attribution preserves collection ledger and banked XP.");
        var legacy = Read(Legacy());
        Check(legacy.Get(1).Attribution == null && legacy.Get(1).Owed == 3 && legacy.Get(1).Controller == 77 && legacy.NextId == 2,
            "Real v1 record layout loads without manufacturing exact controller/output attribution.");
        Check(legacy.Banked("alice").Single().Count == 2 && Read(Save(legacy)).Get(1).Attribution == null,
            "Forward upgrade preserves legacy XP and unknown attribution.");
        var broken = bytes.ToArray(); broken[4] = 3;
        Reject<InvalidDataException>(() => Read(broken), "Future job versions are not misparsed as v2.");
        Reject<InvalidDataException>(() => Read(bytes.Take(bytes.Length - 1).ToArray()), "Truncated v2 job files fail whole.");
        Reject<ArgumentException>(() => new CraftOutputAttribution(Guid.Empty, controller, item, 1), "Attribution requires a world.");
        Reject<ArgumentException>(() => new CraftOutputAttribution(world, Guid.Empty, item, 1), "Attribution requires an instance, not a position.");
        Reject<ArgumentException>(() => new CraftOutputAttribution(world, controller, item, 0), "Zero effective output cannot become progress.");
        Reject<ArgumentException>(() => new CraftOutputAttribution(world, controller, new LoadoutItem("ammo", new ItemKey(Array.Empty<byte>())), 1), "Empty exact references cannot poison attribution saves.");
        var encoded = Binding(binding);
        using (var r = new BinaryReader(new MemoryStream(encoded))) Check(CraftOutputAttribution.Read(r).Output.Equals(item), "Bounded attribution codec preserves exact state.");
        foreach (int n in new[] { 0, 15, 31, encoded.Length - 1 })
            Reject<EndOfStreamException>(() => { using (var r = new BinaryReader(new MemoryStream(encoded.Take(n).ToArray()))) CraftOutputAttribution.Read(r); }, "Truncated attribution fails before publication.");
        var invalidUtf8 = encoded.ToArray(); invalidUtf8[33] = 255;
        Reject<InvalidDataException>(() => { using (var r = new BinaryReader(new MemoryStream(invalidUtf8))) CraftOutputAttribution.Read(r); }, "Invalid attribution UTF8 is not silently replaced.");
        foreach (int count in new[] { 0, -1, LoadoutItem.MaxKeyBytes + 1 })
        {
            using (var m = new MemoryStream())
            {
                var w = new BinaryWriter(m); w.Write(world.ToByteArray()); w.Write(controller.ToByteArray()); w.Write("ammo"); w.Write(count); w.Flush(); m.Position = 0;
                Reject<InvalidDataException>(() => CraftOutputAttribution.Read(new BinaryReader(m)), "Attribution key size is bounded before allocation.");
            }
        }
        Check(StockProgress.Outstanding(binding, new[] { new LoadoutCount(item, 30) }, new[] { new LoadoutCount(item, 10) }, 20, 5) == 35,
            "Progress bounds all produced output together by physical output, separately from future tagged queue output.");
        Check(StockProgress.Outstanding(binding, null, new[] { new LoadoutCount(item, 10) }, 0, 0) == 0,
            "Unharvested completion metadata cannot resurrect output already taken by hand.");
        Check(StockProgress.Outstanding(binding, new[] { new LoadoutCount(item, 30) }, new[] { new LoadoutCount(item, 10) }, 20, 100) == 60,
            "Abundant station output cannot inflate produced progress beyond actual tagged records and owed.");
        Check(StockProgress.Outstanding(binding, null, null, 10, 0) == 0, "Output taken by hand is not still reported as outstanding.");
        Check(StockProgress.Outstanding(binding, new[] { new LoadoutCount(item, long.MaxValue) }, new[] { new LoadoutCount(item, 1) }, 1, 1) == long.MaxValue,
            "Large tagged progress saturates without overflow.");
        Reject<InvalidOperationException>(() => StockProgress.Outstanding(binding, new[] { new LoadoutCount(variant, 30) }, null, 0, 0), "A tagged queue with changed exact output cannot be counted by name.");
        Reject<InvalidOperationException>(() => StockProgress.Outstanding(binding, null, new[] { new LoadoutCount(variant, 10) }, 0, 0), "Completion state mismatch remains a warning, not exact progress.");
        Reject<ArgumentException>(() => StockProgress.Outstanding(binding, null, null, -1, 10), "Negative owed is refused.");
        var targets = new StockTargetStore(world); var scope = targets.Set("alice", controller, 0, item, 100);
        var hint = new StockWorkHint(world, controller, "ammo");
        var shortage = StockPreview.Build(scope, new[] { new LoadoutCount(item, 20) }, null, _ => true, new[] { hint }).Single();
        Check(shortage.RelevantWork && shortage.OwnInProgress == 0 && shortage.Stored == 20 && shortage.Missing == 80,
            "Legacy/pending/in-use hints never fabricate exact quantities or satisfy shortage.");
        Check(!StockPreview.Build(scope, null, null, _ => true, new[] { new StockWorkHint(Guid.NewGuid(), controller, "ammo"),
            new StockWorkHint(world, Guid.NewGuid(), "ammo"), new StockWorkHint(world, controller, "other") }).Single().RelevantWork,
            "Unknown-work hints stay in their current world/controller/item scope.");
        Check(!StockPreview.Build(scope, null, null, _ => false, new[] { hint }).Single().RelevantWork, "Unresolved targets do not acquire inferred progress.");
        var recipe = new StockRecipe(1, item, 10, 100, "Native review", "station-instance-and-effective-inputs");
        var reviewed = new StockCraftPlan(StockPreview.Build(scope, new[] { new LoadoutCount(item, 20) }, null, _ => true).Single(), recipe, 999);
        var confirmation = new StockCraftConfirmation(reviewed); int calls = 0;
        Reject<InvalidOperationException>(() => confirmation.Confirm(world, "alice", controller,
            () => new StockCraftPlan(shortage, recipe, 999), _ => calls++), "New unknown-work warning invalidates an older manual craft review.");
        Check(calls == 0 && !confirmation.Consumed, "Changed work warning cannot publish a request.");
        Reject<ArgumentException>(() => new StockWorkHint(world, controller, new string('x', 257)), "Work hint labels are bounded.");
    }
    private static byte[] Binding(CraftOutputAttribution binding)
    { using (var m = new MemoryStream()) { var w = new BinaryWriter(m); binding.Write(w); w.Flush(); return m.ToArray(); } }
    private static byte[] Save(CraftJobStore store)
    { using (var m = new MemoryStream()) { var w = new BinaryWriter(m); CraftJobSerializer.Write(w, store); w.Flush(); return m.ToArray(); } }
    private static CraftJobStore Read(byte[] bytes)
    { using (var r = new BinaryReader(new MemoryStream(bytes))) return CraftJobSerializer.Read(r); }
    private static byte[] Legacy()
    {
        using (var m = new MemoryStream())
        {
            var w = new BinaryWriter(m); w.Write(new byte[] { 82, 83, 67, 74 }); w.Write(1); w.Write(2); w.Write(1);
            w.Write(1); w.Write("alice"); w.Write(7); w.Write(78L); w.Write(79L); w.Write(77L); w.Write(false); w.Write(0L);
            w.Write("ammoRecipe"); w.Write("ammo"); w.Write(0); w.Write(5); w.Write(20); w.Write(3); w.Write(false);
            w.Write(1); w.Write("alice"); w.Write(1); w.Write("ammoRecipe"); w.Write("ammo"); w.Write(5); w.Write(2); w.Flush(); return m.ToArray();
        }
    }
}
