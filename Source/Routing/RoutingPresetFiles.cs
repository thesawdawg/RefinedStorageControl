using System;
using System.IO;
using System.Text;

namespace RefinedStorageControl.Routing
{
    // Metadata-only backup recovery. Never use this policy for inventory or transfer journals.
    public static class RoutingPresetFiles
    {
        public static RoutingPresetStore Read(string path, Guid world, out bool backup, Action<string> warning = null)
        {
            backup = false; bool existed = false;
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                existed = true;
                try
                {
                    using (var r = new BinaryReader(File.OpenRead(candidate)))
                    { var store = RoutingPresetSerializer.Read(r, world); backup = candidate != path; return store; }
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is InvalidOperationException || e is UnauthorizedAccessException)
                { warning?.Invoke("Preset file unavailable at " + candidate + ": " + e.Message); }
            }
            if (existed || File.Exists(path + ".tmp")) throw new IOException("Preset metadata unavailable; preserve primary, backup and candidate files.");
            return new RoutingPresetStore(world);
        }
        public static void Write(string path, RoutingPresetStore store, bool loadedBackup)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string candidate = path + ".tmp";
            using (var file = new FileStream(candidate, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
            {
                using (var w = new BinaryWriter(file, Encoding.UTF8, true)) { RoutingPresetSerializer.Write(w, store); w.Flush(); }
                file.Flush(true); file.Position = 0;
                using (var r = new BinaryReader(file, Encoding.UTF8, true)) RoutingPresetSerializer.Read(r, store.World);
            }
            if (File.Exists(path)) File.Replace(candidate, path,
                loadedBackup ? path + ".unreadable-" + Guid.NewGuid().ToString("N") : path + ".bak", true);
            else File.Move(candidate, path);
        }
    }
}
