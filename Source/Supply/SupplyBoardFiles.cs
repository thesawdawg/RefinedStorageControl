using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace RefinedStorageControl.Supply
{
    // Unlike editable personal metadata, receipts are a replay boundary. .bak is forensic ONLY.
    // No fallback, candidate promotion, repair, rotation or new-world reset when history exists.
    public static class SupplyBoardFiles
    {
        public static SupplyBoardStore Read(string path, Guid world)
        {
            path = Path.GetFullPath(path);
            if (Exists(path + ".tmp")) throw new IOException("Supply candidate exists; preserve it and fail closed.");
            if (!Exists(path))
            {
                if (HistoryExists(path)) throw new IOException("Supply primary missing with retained history; no empty-world fallback.");
                return new SupplyBoardStore(world) { PublishedPath = path };
            }
            try
            {
                byte[] bytes = ReadBytes(path);
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    var store = SupplyBoardSerializer.Read(r, world); store.PublishedHash = Hash(bytes); store.PublishedPath = path;
                    return store;
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is InvalidOperationException || e is UnauthorizedAccessException)
            { throw new IOException("Supply primary unavailable; preserve all generations. Backups must never replace receipts.", e); }
        }
        public static void Write(string path, SupplyBoardStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store)); path = Path.GetFullPath(path);
            lock (store.Gate)
            {
                if (store.PublishedPath != null && !string.Equals(store.PublishedPath, path, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Supply store belongs to a different primary path.");
                if (!store.Dirty) return;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // CreateNew + None serializes cooperating publishers. Never delete a failed candidate.
                string tmp = path + ".tmp"; byte[] candidate;
                using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
                {
                    using (var w = new BinaryWriter(file, Encoding.UTF8, true)) { SupplyBoardSerializer.Write(w, store); w.Flush(); }
                    file.Flush(true); file.Position = 0;
                    using (var r = new BinaryReader(file, Encoding.UTF8, true)) SupplyBoardSerializer.Read(r, store.World);
                    file.Position = 0; candidate = new byte[checked((int)file.Length)];
                    int offset = 0, n; while (offset < candidate.Length && (n = file.Read(candidate, offset, candidate.Length - offset)) > 0) offset += n;
                    if (offset != candidate.Length) throw new IOException("Incomplete supply candidate readback.");
                    ValidatePrimary(path, store);
                }
                // Candidate remains present until atomic publication; another cooperative writer cannot enter.
                if (store.PublishedHash == null) File.Move(tmp, path);
                // Keep an existing forensic generation byte-for-byte, including a corrupt one.
                // Retain the first previous primary only; never rotate it into current authority.
                else File.Replace(tmp, path, Exists(path + ".bak") ? null : path + ".bak", true);
                store.PublishedHash = Hash(candidate); store.PublishedPath = path; store.Dirty = false;
            }
        }
        private static void ValidatePrimary(string path, SupplyBoardStore store)
        {
            if (store.PublishedHash == null)
            {
                if (Exists(path) || HistoryExists(path, false)) throw new IOException("Supply publication conflicts with existing history.");
                return;
            }
            if (!Exists(path)) throw new IOException("Supply primary disappeared; preserve candidate and history.");
            byte[] bytes = ReadBytes(path);
            try { using (var r = new BinaryReader(new MemoryStream(bytes))) SupplyBoardSerializer.Read(r, store.World); }
            catch (InvalidDataException e) { throw new IOException("Supply primary is corrupt; preserve primary and candidate.", e); }
            if (!Hash(bytes).SequenceEqual(store.PublishedHash)) throw new IOException("Supply primary changed; preserve conflicting candidate.");
        }
        // File.Exists hides access failures. Attributes must succeed or surface an error instead of creating fresh state.
        private static bool Exists(string path)
        {
            try { File.GetAttributes(path); return true; }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }
        private static bool HistoryExists(string path, bool includeTemporary = true)
        {
            string dir = Path.GetDirectoryName(path), name = Path.GetFileName(path);
            if (!Exists(dir)) return false;
            return Directory.EnumerateFileSystemEntries(dir, name + ".*").Any(p => includeTemporary || !string.Equals(p, path + ".tmp", StringComparison.OrdinalIgnoreCase));
        }
        private static byte[] ReadBytes(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length > SupplyBoardSerializer.MaxFileBytes) throw new InvalidDataException("Oversized supply primary.");
                using (var r = new BinaryReader(file))
                { byte[] bytes = r.ReadBytes(SupplyBoardSerializer.MaxFileBytes + 1); if (bytes.Length != file.Length) throw new IOException("Supply primary changed during read."); return bytes; }
            }
        }
        private static byte[] Hash(byte[] bytes) { using (var sha = SHA256.Create()) return sha.ComputeHash(bytes); }
    }
}
