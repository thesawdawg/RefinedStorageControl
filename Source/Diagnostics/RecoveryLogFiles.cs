using System;
using System.IO;

namespace RefinedStorageControl.Diagnostics
{
    public static class RecoveryLogFiles
    {
        /// <summary>Opens and validates a recovery file, compacting it when useful.</summary>
        /// <param name="path">Primary recovery file.</param>
        /// <param name="world">World the file must belong to.</param>
        /// <param name="limit">Maximum file size in bytes.</param>
        /// <param name="force">Compact even when little space would be saved.</param>
        /// <param name="retirement">Given the loaded log, returns the cursors to leave out, or null to keep all.</param>
        /// <returns>The open primary file.</returns>
        public static FileStream Open(string path, Guid world, long limit, bool force = false,
            Func<TransferRecoveryLog, Func<RecoveryRecord, bool>> retirement = null)
        {
            bool existed = File.Exists(path);
            var source = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            try
            {
                if (existed && source.Length == 0) throw new InvalidDataException("Existing recovery file is empty; preserve it.");
                var log = new TransferRecoveryLog(source, world, limit, () => source.Flush(true));
                string candidate = path + ".compact.tmp";
                if (File.Exists(candidate)) throw new IOException("Interrupted compaction candidate exists; preserve both files and inspect before retrying.");
                var retired = retirement?.Invoke(log);
                force |= retired != null;
                if (!force && source.Length < 1024 * 1024) return source;
                long bytes;
                using (var output = new FileStream(candidate, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read))
                { log.WriteCompacted(output, () => output.Flush(true), retired); bytes = output.Length; }
                if (bytes >= source.Length || (!force && source.Length - bytes < 1024 * 1024))
                { File.Delete(candidate); return source; } // Only our newly generated, redundant candidate.
                source.Dispose();
                // Atomic primary publication. Previous generation is forensic only, NEVER a fallback input.
                File.Replace(candidate, path, path + ".precompact", true);
                source = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
                new TransferRecoveryLog(source, world, limit, () => source.Flush(true));
                return source;
            }
            catch { source.Dispose(); throw; } // Keep primary/previous/candidate intact on uncertainty.
        }
    }
}
