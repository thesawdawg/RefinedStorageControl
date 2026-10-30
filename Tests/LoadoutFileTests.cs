using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using static Harness;

internal static class LoadoutFileTests
{
    public static void Run()
    {
        string dir = Path.Combine(Path.GetTempPath(), "RscLoadoutTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir); string path = Path.Combine(dir, "loadouts.dat"); var world = Guid.NewGuid();
        try
        {
            var store = LoadoutFiles.Read(path, world, 20, 40, out var backup);
            Check(!backup && !store.Dirty && !File.Exists(path), "A new world does not create profile files during read.");
            var p = store.Create("alice", "First"); LoadoutFiles.Write(path, store, false);
            store.Rename("alice", p.Id, p.Revision, "Second"); LoadoutFiles.Write(path, store, false);
            Check(File.Exists(path + ".bak") && !File.Exists(path + ".tmp")
                && LoadoutFiles.Read(path, world, 20, 40, out backup).Get("alice", p.Id).Name == "Second",
                "Atomic publication preserves a previous generation and publishes the validated edited profile.");
            File.WriteAllBytes(path, new byte[] { 0, 1, 2 }); byte[] bad = File.ReadAllBytes(path), goodBackup = File.ReadAllBytes(path + ".bak");
            var recovered = LoadoutFiles.Read(path, world, 20, 40, out backup);
            Check(backup && recovered.Get("alice", p.Id).Name == "First" && File.ReadAllBytes(path).SequenceEqual(bad),
                "Metadata fallback reads the valid backup without rewriting the corrupt primary.");
            recovered.Rename("alice", p.Id, p.Revision, "Recovered"); LoadoutFiles.Write(path, recovered, backup);
            Check(File.ReadAllBytes(path + ".bak").SequenceEqual(goodBackup)
                && File.ReadAllBytes(Directory.GetFiles(dir, "loadouts.dat.unreadable-*").Single()).SequenceEqual(bad),
                "Editing a recovered profile preserves both the good backup and unreadable original.");
            byte[] before = File.ReadAllBytes(path); File.WriteAllBytes(path + ".tmp", new byte[] { 9 });
            Reject<IOException>(() => LoadoutFiles.Write(path, recovered, false), "An interrupted candidate is not silently overwritten.");
            Check(File.ReadAllBytes(path).SequenceEqual(before) && File.ReadAllBytes(path + ".tmp").SequenceEqual(new byte[] { 9 }),
                "Candidate conflict leaves primary and temporary evidence intact.");
            File.Delete(path + ".tmp"); File.WriteAllBytes(path, new byte[] { 1 }); File.WriteAllBytes(path + ".bak", new byte[] { 2 });
            Reject<IOException>(() => LoadoutFiles.Read(path, world, 20, 40, out _), "Two unreadable profile generations disable loading instead of starting empty.");
            Check(File.ReadAllBytes(path).SequenceEqual(new byte[] { 1 }) && File.ReadAllBytes(path + ".bak").SequenceEqual(new byte[] { 2 }),
                "Failed metadata loading preserves both original files.");
            File.Delete(path); File.Delete(path + ".bak"); File.WriteAllBytes(path + ".tmp", new byte[] { 7 });
            Reject<IOException>(() => LoadoutFiles.Read(path, world, 20, 40, out _), "An orphaned first-save candidate is not mistaken for an empty new world.");
            Check(!File.Exists(path) && File.ReadAllBytes(path + ".tmp").SequenceEqual(new byte[] { 7 }),
                "Orphaned candidate loading never manufactures a primary or overwrites the possible profile history.");
        }
        finally
        {
            // Only the files in this uniquely created test directory; never recursive workspace cleanup.
            foreach (string file in Directory.GetFiles(dir)) File.Delete(file);
            Directory.Delete(dir);
        }
    }
}
