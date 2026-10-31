using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Stock;
using RefinedStorageControl.Storage;
using static Harness;

internal static class StockPersistenceTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var controller = Guid.NewGuid(); var other = Guid.NewGuid(); var store = new StockTargetStore(world);
        var item = LoadoutTests.Item("missingModItem", 1); var variant = LoadoutTests.Item("missingModItem", 2);
        var s = store.Set("alice", controller, 0, item, 100); store.Set("alice", controller, s.Revision, variant, 2);
        s = store.Set("bob", controller, 0, item, 12); store.Set("bob", controller, s.Revision, item, 0);
        store.Set("alice", other, 0, item, 5);
        var bytes = Save(store); var loaded = Read(bytes, world);
        Check(!loaded.Dirty && Save(loaded).SequenceEqual(bytes), "Stock metadata roundtrip is deterministic and not automatically dirty.");
        Check(loaded.Get("alice", controller).Lines.Count == 2 && loaded.Get("alice", controller).Lines[1].Item.Equals(variant), "Exact variants and unknown item references survive without native reconstruction.");
        Check(loaded.Get("bob", controller).Revision == 2 && loaded.Get("bob", controller).Lines.Count == 0, "Empty revision tombstones survive save/reload.");
        Reject<InvalidOperationException>(() => loaded.Set("bob", controller, 0, item, 12), "Old revision-zero requests stay stale after reload.");
        Check(loaded.Get("charlie", controller).Lines.Count == 0 && loaded.Get("alice", Guid.NewGuid()).Revision == 0, "Metadata stays private per actor and controller identity.");
        Reject<InvalidDataException>(() => Read(bytes, Guid.NewGuid()), "Another world's target file is refused.");
        foreach (int length in new[] { 0, 4, 12, bytes.Length - 1 }) Reject<InvalidDataException>(() => Read(bytes.Take(length).ToArray(), world), "Truncated target metadata fails whole.");
        Reject<InvalidDataException>(() => Read(bytes.Concat(new byte[] { 0 }).ToArray(), world), "Trailing target metadata is rejected.");
        var invalid = bytes.ToArray(); invalid[4] = 99;
        Reject<InvalidDataException>(() => Read(invalid, world), "Unknown target versions are not silently emptied.");
        invalid = bytes.ToArray(); BitConverter.GetBytes(StockTargetStore.MaxSets + 1).CopyTo(invalid, 24);
        Reject<InvalidDataException>(() => Read(invalid, world), "Scope count is bounded before allocation.");
        Reject<InvalidDataException>(() => Read(new byte[StockTargetSerializer.MaxFileBytes + 1], world), "Whole-file byte limit is enforced.");
        Reject<ArgumentException>(() => loaded.Set("alice", controller, 2, new LoadoutItem("empty", new ItemKey(Array.Empty<byte>())), 1), "Unserializable empty references cannot poison later saves.");
        using (var m = new MemoryStream())
        {
            var w = new BinaryWriter(m); w.Write(new byte[] { 82, 83, 67, 75 }); w.Write(1); w.Write(world.ToByteArray()); w.Write(2);
            for (int i = 0; i < 2; i++) { w.Write("alice"); w.Write(controller.ToByteArray()); w.Write(1L); w.Write(0); }
            w.Flush(); Reject<InvalidDataException>(() => Read(m.ToArray(), world), "Duplicate actor/controller scopes reject the entire file.");
        }
        Files(world, store); Identity(world, store, item);
    }
    private static void Files(Guid world, StockTargetStore store)
    {
        string dir = Path.Combine(Path.GetTempPath(), "rsc-stock-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "stocktargets.dat");
        try
        {
            Check(!StockTargetFiles.Read(path, world, out var backup).Dirty && !backup && !File.Exists(path), "New worlds do not manufacture a target file before an edit.");
            StockTargetFiles.Write(path, store, false); var first = File.ReadAllBytes(path);
            Check(!File.Exists(path + ".tmp") && StockTargetFiles.Read(path, world, out backup).Get("alice", store.Entries.First().Controller) != null, "Validated first candidate publishes cleanly.");
            var edit = StockTargetFiles.Read(path, world, out backup); edit.Set("new-player", Guid.NewGuid(), 0, LoadoutTests.Item("wood", 3), 22);
            StockTargetFiles.Write(path, edit, false); var second = File.ReadAllBytes(path);
            Check(File.ReadAllBytes(path + ".bak").SequenceEqual(first), "Normal publication retains the previous metadata generation.");
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 }); int warnings = 0;
            var recovered = StockTargetFiles.Read(path, world, out backup, _ => warnings++);
            Check(backup && warnings == 1 && !recovered.Dirty && File.ReadAllBytes(path).SequenceEqual(new byte[] { 1, 2, 3 }), "Backup read validates world and leaves the bad primary unchanged.");
            recovered.Set("recovered-player", Guid.NewGuid(), 0, LoadoutTests.Item("wood", 3), 5); StockTargetFiles.Write(path, recovered, true);
            var archives = Directory.GetFiles(dir, "stocktargets.dat.unreadable-*");
            Check(File.ReadAllBytes(path + ".bak").SequenceEqual(first) && archives.Length == 1 && File.ReadAllBytes(archives[0]).SequenceEqual(new byte[] { 1, 2, 3 }), "Recovered edit preserves both the good backup and archived bad primary.");
            File.WriteAllBytes(path + ".tmp", new byte[] { 9 }); var stable = File.ReadAllBytes(path);
            Reject<IOException>(() => StockTargetFiles.Write(path, recovered, false), "Existing candidate is not overwritten.");
            Check(File.ReadAllBytes(path).SequenceEqual(stable) && File.ReadAllBytes(path + ".tmp").SequenceEqual(new byte[] { 9 }), "Candidate conflict preserves primary and candidate.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path, new byte[] { 1 }); File.WriteAllBytes(path + ".bak", new byte[] { 2 });
            Reject<IOException>(() => StockTargetFiles.Read(path, world, out _), "Two invalid generations disable targets instead of starting empty.");
            Check(File.ReadAllBytes(path).Length == 1 && File.ReadAllBytes(path + ".bak").Length == 1, "Invalid generations remain intact for inspection.");
            File.Delete(path); File.Delete(path + ".bak"); File.WriteAllBytes(path + ".tmp", new byte[] { 7 });
            Reject<IOException>(() => StockTargetFiles.Read(path, world, out _), "Orphaned candidate is not mistaken for a new world.");
            Check(!File.Exists(path) && File.ReadAllBytes(path + ".tmp")[0] == 7, "Orphan candidate creates no primary.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path, second); File.WriteAllBytes(path + ".bak", first);
            Reject<IOException>(() => StockTargetFiles.Read(path, Guid.NewGuid(), out _), "Metadata backup recovery cannot cross world identity.");
        }
        finally
        {
            foreach (var f in Directory.GetFiles(dir))
            { if (Path.GetDirectoryName(Path.GetFullPath(f)) != Path.GetFullPath(dir)) throw new Exception("Unexpected fixture path."); File.Delete(f); }
            Directory.Delete(dir);
        }
    }
    private static void Identity(Guid world, StockTargetStore targets, LoadoutItem item)
    {
        ushort local = ControllerIdentityMap.Local(3, 70, 9); var old = Guid.NewGuid();
        var map = new ControllerIdentityMap(world, -1, 2); map.Put(local, old);
        var bytes = map.Encode(); var restored = ControllerIdentityMap.Read(bytes, world, -1, 2);
        Check(restored.Get(local) == old && restored.Encode().SequenceEqual(bytes), "Native chunk payload preserves a random placed-controller identity across reload.");
        Reject<InvalidDataException>(() => ControllerIdentityMap.Read(bytes, Guid.NewGuid(), -1, 2), "Copied-world identity payload is refused.");
        Reject<InvalidDataException>(() => ControllerIdentityMap.Read(bytes, world, 3, 2), "Copied-chunk identity payload cannot rebind by local coordinates.");
        Reject<InvalidDataException>(() => ControllerIdentityMap.Read(bytes.Take(bytes.Length - 1).ToArray(), world, -1, 2), "Truncated identity payload is rejected.");
        Reject<ArgumentException>(() => map.Put((ushort)(local + 1), old), "Duplicate identity at another local position is refused.");
        targets.Set("identity-owner", old, 0, item, 50); var replacement = Guid.NewGuid();
        Check(restored.Remove(local) == old && restored.Get(local) == Guid.Empty, "Removal retires the position binding, not saved personal plans.");
        restored.Put(local, replacement);
        Check(replacement != old && targets.Get("identity-owner", replacement).Lines.Count == 0 && targets.Get("identity-owner", old).Lines.Count == 1,
            "Replacement at identical coordinates has a new Guid and cannot inherit old plans.");
        Reject<ArgumentException>(() => ControllerIdentityMap.Local(16, 0, 0), "Local x/z bounds are enforced.");
        Reject<ArgumentException>(() => ControllerIdentityMap.Local(0, 256, 0), "Local height bounds are enforced.");
        var full = new ControllerIdentityMap(world, 0, 0);
        for (int i = 0; i < ControllerIdentityMap.MaxControllers; i++) full.Put((ushort)i, Guid.NewGuid());
        Check(full.Encode().Length <= ushort.MaxValue && full.Encode().Length <= ControllerIdentityMap.MaxBytes,
            "Maximum identity map fits native ChunkCustomData's UInt16 payload length.");
        Reject<InvalidOperationException>(() => full.Put(ushort.MaxValue, Guid.NewGuid()), "Chunk controller count refuses overflow without truncation.");
        using (var m = new MemoryStream())
        {
            var w = new BinaryWriter(m); w.Write("rsc.controllers.fixture"); w.Write(ulong.MaxValue); w.Write(false); w.Write((ushort)bytes.Length); w.Write(bytes); w.Write(1234567); w.Flush(); m.Position = 0;
            var r = new BinaryReader(m); r.ReadString(); r.ReadUInt64(); r.ReadBoolean();
            var decoded = ControllerIdentityMap.Read(r.ReadBytes(r.ReadUInt16()), world, -1, 2);
            Check(decoded.Get(local) == old && r.ReadInt32() == 1234567, "Opaque chunk metadata framing leaves the following native record aligned.");
        }
    }
    private static byte[] Save(StockTargetStore store)
    { using (var m = new MemoryStream()) { var w = new BinaryWriter(m); StockTargetSerializer.Write(w, store); w.Flush(); return m.ToArray(); } }
    private static StockTargetStore Read(byte[] bytes, Guid world)
    { using (var r = new BinaryReader(new MemoryStream(bytes))) return StockTargetSerializer.Read(r, world); }
}
