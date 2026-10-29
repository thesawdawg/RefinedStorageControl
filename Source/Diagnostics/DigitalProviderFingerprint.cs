using System;
using System.Globalization;
using System.IO;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    public static class DigitalProviderFingerprint
    {
        public static string Identity(Guid disk, long cabinet, int slot) => "disk:" + disk.ToString("N")
            + ":cabinet:" + cabinet.ToString(CultureInfo.InvariantCulture) + ":slot:" + slot.ToString(CultureInfo.InvariantCulture);
        public static bool TryIdentity(string identity, out Guid disk, out long cabinet, out int slot)
        {
            disk = Guid.Empty; cabinet = 0; slot = -1;
            if (identity == null || identity.Length > 160) return false;
            var parts = identity.Split(':');
            return parts.Length == 6 && parts[0] == "disk" && parts[2] == "cabinet" && parts[4] == "slot"
                && Guid.TryParseExact(parts[1], "N", out disk) && disk != Guid.Empty
                && long.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out cabinet)
                && int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot)
                && slot >= 0 && slot < DiskStore.CabinetSlots && identity == Identity(disk, cabinet, slot);
        }
        public static byte[] Compute(string identity, DiskRecord disk)
        {
            if (!TryIdentity(identity, out var id, out _, out _) || disk == null || disk.Id != id
                || disk.Items.Count > 1024 || disk.Acl.Entries.Count > 256)
                throw new InvalidDataException("Disk exceeds fingerprint identity/entry limits.");
            return SnapshotDigest.Compute(w => { w.Write(1); w.Write(identity); DiskRecordSerializer.Write(w, disk); }, ProviderMutationEvidence.SnapshotLimit);
        }
        public static bool Matches(DiskStore store, ProviderMutationEvidence.Change change)
        {
            if (store == null || change == null || !TryIdentity(change.Identity, out var id, out long cabinet, out int slot)
                || store.Slots(cabinet)[slot] != id) return false;
            try { return Compute(change.Identity, store.Get(id)).SequenceEqual(change.After); }
            catch (InvalidDataException) { return false; }
            catch (IOException) { return false; }
        }
    }
}
