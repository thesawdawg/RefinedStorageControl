using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    public static class SavedReplyStartupAdmission
    {
        // One per loaded DiskStore runtime; a failed audit may retry retirement, never fresh eligibility.
        public sealed class Attempt
        {
            private bool _started;
            public void Invalidate() => _started = true;
            public HashSet<string> Run(CabinetDeliveryOutbox outbox, Func<string, Guid, RecoveryRecord> hostCursor,
                Func<CabinetDeliveryOutbox.Entry, bool> providerProof)
            {
                if (providerProof == null) throw new ArgumentNullException(nameof(providerProof));
                bool first = !_started; _started = true;
                return Audit(outbox, hostCursor, entry => first && providerProof(entry));
            }
        }
        public static string Key(string user, Guid epoch, long id) => user + "/" + epoch.ToString("N")
            + "/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Run before new remote mutations. A later snapshot match must never create startup authority.
        public static HashSet<string> Audit(CabinetDeliveryOutbox outbox, Func<string, Guid, RecoveryRecord> hostCursor,
            Func<CabinetDeliveryOutbox.Entry, bool> providerProof)
        {
            if (outbox == null || hostCursor == null || providerProof == null) throw new ArgumentNullException();
            var admitted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in outbox.Entries.Where(e => !e.Claimed))
            {
                var host = hostCursor(entry.User, entry.Epoch);
                if (host == null || host.User != entry.User || host.Epoch != entry.Epoch || host.Id != entry.Id
                    || !host.Outcome || host.Operation != entry.Operation) continue;
                if (entry.HasCheckpoint && providerProof(entry)) admitted.Add(Key(entry.User, entry.Epoch, entry.Id));
                else if (!outbox.ClaimLive(entry.User, entry.Epoch, entry.Id, entry.Operation, host))
                    throw new IOException("Unable to retire an unproven startup reply.");
            }
            return admitted;
        }
    }
}
