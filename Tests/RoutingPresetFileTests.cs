using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Routing;
using static Harness;

internal static class RoutingPresetFileTests
{
    public static void Run()
    {
        var dir = Path.Combine(Path.GetTempPath(), "rsc-presets-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, "presets.dat"); var world = Guid.NewGuid();
        try
        {
            var empty = RoutingPresetFiles.Read(path, world, out bool backup);
            Check(!backup && !empty.Dirty && empty.List("alice").Length == 0 && !File.Exists(path), "A genuinely new world starts an unwritten empty preset library.");
            empty.Create("alice", "Overflow", RoutingRule.Overflow); RoutingPresetFiles.Write(path, empty, false);
            var first = File.ReadAllBytes(path);
            Check(!File.Exists(path + ".tmp") && !File.Exists(path + ".bak"), "First save publishes the validated candidate without inventing a previous generation.");
            var loaded = RoutingPresetFiles.Read(path, world, out backup);
            Check(!backup && loaded.List("alice")[0].Rule.Priority == 100 && loaded.List("bob").Length == 0, "Primary save restores private world-bound preset metadata.");
            loaded.Create("alice", "Building Supplies", new RoutingRule(20, FilterMode.Allow, new[] { "resourceWood" }));
            RoutingPresetFiles.Write(path, loaded, false);
            Check(File.ReadAllBytes(path + ".bak").SequenceEqual(first), "Normal replacement preserves the previous validated generation.");
            var second = File.ReadAllBytes(path); File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            int warnings = 0; loaded = RoutingPresetFiles.Read(path, world, out backup, _ => warnings++);
            Check(backup && warnings == 1 && loaded.List("alice").Length == 1 && !loaded.Dirty, "A corrupt primary uses a valid metadata backup without automatically dirtying/resaving it.");
            Check(File.ReadAllBytes(path).SequenceEqual(new byte[] { 1, 2, 3 }), "Backup loading leaves the original primary untouched.");
            loaded.Create("alice", "Explicit edit", RoutingRule.Overflow); RoutingPresetFiles.Write(path, loaded, backup);
            Check(File.ReadAllBytes(path + ".bak").SequenceEqual(first), "Editing a recovered library never overwrites its known-good backup with the corrupt primary.");
            var archived = Directory.GetFiles(dir, "presets.dat.unreadable-*");
            Check(archived.Length == 1 && File.ReadAllBytes(archived[0]).SequenceEqual(new byte[] { 1, 2, 3 }), "Recovered publication archives the bad primary for inspection.");
            Check(RoutingPresetFiles.Read(path, world, out backup).List("alice").Length == 2 && !backup, "Explicit recovered save is a valid primary.");
            File.WriteAllBytes(path + ".tmp", new byte[] { 9 }); var stable = File.ReadAllBytes(path);
            Reject<IOException>(() => RoutingPresetFiles.Write(path, loaded, false), "Existing candidate is never overwritten.");
            Check(File.ReadAllBytes(path).SequenceEqual(stable) && File.ReadAllBytes(path + ".tmp").SequenceEqual(new byte[] { 9 }), "Candidate conflict leaves every generation intact.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path, new byte[] { 1 }); File.WriteAllBytes(path + ".bak", new byte[] { 2 });
            Reject<IOException>(() => RoutingPresetFiles.Read(path, world, out _), "Two invalid generations disable presets instead of silently creating a new library.");
            Check(File.ReadAllBytes(path).SequenceEqual(new byte[] { 1 }) && File.ReadAllBytes(path + ".bak").SequenceEqual(new byte[] { 2 }), "Failed loading preserves both original files.");
            File.Delete(path); File.Delete(path + ".bak"); File.WriteAllBytes(path + ".tmp", new byte[] { 7 });
            Reject<IOException>(() => RoutingPresetFiles.Read(path, world, out _), "Orphaned first-save candidate is not mistaken for a new world.");
            Check(!File.Exists(path) && File.ReadAllBytes(path + ".tmp").SequenceEqual(new byte[] { 7 }), "Orphaned candidate is preserved without manufacturing a primary.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path, second); File.WriteAllBytes(path + ".bak", first);
            Reject<IOException>(() => RoutingPresetFiles.Read(path, Guid.NewGuid(), out _), "Metadata backup recovery never crosses world identity.");
            Check(File.ReadAllBytes(path).SequenceEqual(second) && File.ReadAllBytes(path + ".bak").SequenceEqual(first), "Wrong-world loading cannot rewrite either generation.");
        }
        finally
        {
            foreach (var file in Directory.GetFiles(dir))
            {
                if (Path.GetDirectoryName(Path.GetFullPath(file)) != Path.GetFullPath(dir)) throw new Exception("Unexpected fixture path.");
                File.Delete(file);
            }
            Directory.Delete(dir);
        }
        Session();
    }
    private static void Session()
    {
        var world = Guid.NewGuid(); var window = Guid.NewGuid(); var session = new RoutingPresetSession(world, "alice");
        var source = new NodeConfig(10, new ItemFilter(FilterMode.Allow, new[] { "ammo" }), "Source label");
        session.Copy(source);
        ((System.Collections.Generic.HashSet<string>)source.Filter.Names).Add("wood");
        Check(session.Clipboard.Names.SequenceEqual(new[] { "ammo" }), "Clipboard is a frozen source snapshot without its device label.");
        var node = new NodeConfig(50, ItemFilter.None, "Keep target label");
        var ticket = session.Stage(window, 123, node, session.Clipboard);
        session.Copy(new NodeConfig(100, ItemFilter.None));
        Check(session.Preview.After.Priority == 10 && session.Clipboard.Priority == 100, "Copying again cannot silently change already reviewed after-values.");
        int writes = 0;
        session.Apply(world, "alice", window, ticket, 123, () => true, () => node, c => { node = c; writes++; });
        Check(writes == 1 && node.Label == "Keep target label" && node.Filter.Accepts("ammo") && !node.Filter.Accepts("wood"), "Scoped explicit Apply publishes only reviewed routing and preserves target label.");
        Reject<InvalidOperationException>(() => session.Apply(world, "alice", window, ticket, 123, () => true, () => node, c => writes++), "Replayed confirmation cannot publish twice.");
        ticket = session.Stage(window, 123, node, RoutingRule.Overflow); var nextWindow = Guid.NewGuid(); session.BindWindow(nextWindow);
        Check(session.Preview == null && session.PreviewId == Guid.Empty && session.Clipboard.Priority == 100, "Changing windows clears previews but preserves the private clipboard for cross-device paste.");
        Reject<InvalidOperationException>(() => session.Apply(world, "alice", window, ticket, 123, () => true, () => node, c => writes++), "Closed-window preview cannot apply to a reopened editor.");
        Reject<InvalidOperationException>(() => session.AssertScope(Guid.NewGuid(), "alice"), "Clipboard cannot be reused as another world session.");
        Reject<InvalidOperationException>(() => session.AssertScope(world, "bob"), "Clipboard cannot be reused as another player's session.");
        Check(new RoutingPresetSession(world, "alice").Clipboard == null, "A new connection/session starts with no clipboard.");
        ticket = session.Stage(nextWindow, 123, node, session.Clipboard); session.ClearPreview();
        Reject<InvalidOperationException>(() => session.Apply(world, "alice", nextWindow, ticket, 123, () => true, () => node, c => writes++), "Discarding a preview never discards the clipboard or permits old confirmation.");
        Check(writes == 1 && session.Clipboard != null, "Refused stale/session requests do not publish target changes.");
    }
}
