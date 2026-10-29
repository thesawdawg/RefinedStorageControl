using System;
using System.Globalization;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    public sealed class CabinetResumeCandidate
    {
        public Guid Epoch { get; private set; }
        public long Id { get; private set; }
        public string Operation { get; private set; }
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Z { get; private set; }
        public CabinetMutation Action { get; private set; }
        public ItemKey? InsertKey { get; private set; }
        public Guid Disk { get; private set; }
        public int SourceSlot { get; private set; }
        public int CabinetSlot { get; private set; }
        public CabinetReplyGuard Guard() => new CabinetReplyGuard(Epoch, Id, Action, InsertKey, Disk);
        public static CabinetResumeCandidate Read(RecoveryRecord source, RecoveryRecord prepare, byte[] currentBag)
        {
            var request = SourceResumeRequest.Read(source, prepare, currentBag);
            if (request == null || request.Count != 1 || (request.Operation != "CabinetInsert" && request.Operation != "CabinetRemove")) return null;
            bool insert = request.Operation == "CabinetInsert";
            if (request.SourceChanged != insert || (insert ? request.Slot < 0 || !request.Key.HasValue : request.Slot != -1 || request.Key.HasValue)) return null;
            var parts = request.Detail.Split(';');
            if (parts.Length < 3 || !parts[0].StartsWith("slot=", StringComparison.Ordinal) || !parts[1].StartsWith("disk=", StringComparison.Ordinal)
                || !int.TryParse(parts[0].Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot)
                || slot < (insert ? -1 : 0) || slot >= DiskStore.CabinetSlots
                || !Guid.TryParseExact(parts[1].Substring(5), "N", out var disk) || (insert ? disk != Guid.Empty : disk == Guid.Empty)) return null;
            // These are the exact metadata tails emitted for Insert and ordinary Remove.
            if (insert ? parts.Length != 3 || parts[2] != "" : parts.Length != 4 || parts[2] != "target=" || parts[3] != "perms=0") return null;
            return new CabinetResumeCandidate { Epoch = request.Epoch, Id = request.Id, Operation = request.Operation,
                X = request.X, Y = request.Y, Z = request.Z, Action = insert ? CabinetMutation.Insert : CabinetMutation.Remove,
                InsertKey = request.Key, Disk = disk, SourceSlot = request.Slot, CabinetSlot = slot };
        }
    }
}
