using System;
using System.IO;
using System.Text;

namespace RefinedStorageControl.Stock
{
    // Personal target metadata only. This backup policy must never restore inventory or transfer evidence.
    public static class StockTargetFiles
    {
        public static StockTargetStore Read(string path, Guid world, out bool backup, Action<string> warning = null)
        {
            backup = false; bool existed = false;
            foreach (var candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue; existed = true;
                try
                {
                    using (var r = new BinaryReader(File.OpenRead(candidate)))
                    { var store = StockTargetSerializer.Read(r, world); backup = candidate != path; return store; }
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is InvalidOperationException || e is UnauthorizedAccessException)
                { warning?.Invoke("Target metadata unavailable at " + candidate + ": " + e.Message); }
            }
            if (existed || File.Exists(path + ".tmp")) throw new IOException("Target metadata unavailable; preserve all generations and candidate files.");
            return new StockTargetStore(world);
        }
        public static void Write(string path, StockTargetStore store, bool loadedBackup)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string tmp = path + ".tmp";
            using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
            {
                using (var w = new BinaryWriter(file, Encoding.UTF8, true)) { StockTargetSerializer.Write(w, store); w.Flush(); }
                file.Flush(true); file.Position = 0;
                using (var r = new BinaryReader(file, Encoding.UTF8, true)) StockTargetSerializer.Read(r, store.World);
            }
            if (File.Exists(path)) File.Replace(tmp, path, loadedBackup ? path + ".unreadable-" + Guid.NewGuid().ToString("N") : path + ".bak", true);
            else File.Move(tmp, path);
        }
    }
}
