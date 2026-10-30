using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    public static class TerminalStartupAdmission
    {
        public static string Key(string user, Guid epoch, long id) => user + "/" + epoch.ToString("N") + "/" + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public static HashSet<string> Audit(CabinetDeliveryOutbox outbox, DiskStore loaded, byte[] primaryHash,
            Func<string, Guid, RecoveryRecord> hostCursor, Func<CabinetDeliveryOutbox.Entry, bool> providerProof = null)
        {
            var admitted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in outbox.Entries.Where(e => !e.Claimed))
            {
                var host = hostCursor(e.User, e.Epoch);
                if (host == null || host.User != e.User || host.Epoch != e.Epoch || host.Id != e.Id
                    || !host.Outcome || host.Operation != e.Operation) continue;
                var envelope = TerminalReplyEnvelope.Read(e.Payload);
                if (e.HasCheckpoint && (providerProof != null ? providerProof(e) : primaryHash != null && e.ProviderHash.SequenceEqual(primaryHash))
                    && envelope.Matches(loaded, restart: true, physical: c => providerProof != null))
                    admitted.Add(Key(e.User, e.Epoch, e.Id));
                else
                {
                    if (!outbox.ClaimLive(e.User, e.Epoch, e.Id, e.Operation, host))
                        throw new IOException("Unable to retire an unproven startup terminal reply.");
                }
            }
            return admitted;
        }
    }
}
