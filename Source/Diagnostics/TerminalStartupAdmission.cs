using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    public static class TerminalStartupAdmission
    {
        public static string Key(string user, Guid epoch, long id) => SavedReplyStartupAdmission.Key(user, epoch, id);
        public static HashSet<string> Audit(CabinetDeliveryOutbox outbox, DiskStore loaded, byte[] primaryHash,
            Func<string, Guid, RecoveryRecord> hostCursor, Func<CabinetDeliveryOutbox.Entry, bool> providerProof = null,
            SavedReplyStartupAdmission.Attempt attempt = null)
        {
            Func<CabinetDeliveryOutbox.Entry, bool> proof = e =>
            {
                var envelope = TerminalReplyEnvelope.Read(e.Payload);
                return (providerProof != null ? providerProof(e) : primaryHash != null && e.ProviderHash.SequenceEqual(primaryHash))
                    && envelope.Matches(loaded, restart: true, physical: c => providerProof != null);
            };
            return attempt != null ? attempt.Run(outbox, hostCursor, proof) : SavedReplyStartupAdmission.Audit(outbox, hostCursor, proof);
        }
    }
}
