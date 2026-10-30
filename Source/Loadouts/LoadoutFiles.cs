using System;
using System.IO;
using System.Text;

namespace RefinedStorageControl.Loadouts
{
    // Profile metadata only. These backups never carry inventory or transfer authority.
    public static class LoadoutFiles
    {
        public static LoadoutStore Read(string path, Guid world, int profiles, int lines, out bool fromBackup, Action<string> warning = null)
        {
            fromBackup = false; bool existed = false;
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue; existed = true;
                try
                {
                    using (var r = new BinaryReader(File.OpenRead(candidate)))
                    {
                        var store = LoadoutStoreSerializer.Read(r, world, profiles, lines);
                        fromBackup = candidate != path; return store;
                    }
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidOperationException)
                { warning?.Invoke("Loadout file unavailable at " + candidate + ": " + e.Message); }
            }
            if (existed || File.Exists(path + ".tmp")) throw new IOException("Loadout profiles unavailable; preserve primary, backup and temporary files.");
            return new LoadoutStore(world, profiles, lines);
        }
        public static void Write(string path, LoadoutStore store, bool loadedBackup)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string tmp = path + ".tmp";
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
            {
                using (var writer = new BinaryWriter(file, Encoding.UTF8, true))
                { LoadoutStoreSerializer.Write(writer, store); writer.Flush(); }
                file.Flush(true); file.Position = 0;
                LoadoutStoreSerializer.Read(new BinaryReader(file), store.WorldId, store.MaxPerPlayer, store.MaxLines);
            }
            if (File.Exists(path))
                File.Replace(tmp, path, loadedBackup ? path + ".unreadable-" + Guid.NewGuid().ToString("N") : path + ".bak", true);
            else File.Move(tmp, path);
        }
    }
}
