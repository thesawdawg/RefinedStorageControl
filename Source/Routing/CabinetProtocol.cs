using System;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Routing
{
    public enum CabinetMutation { Insert = 1, Remove = 2, SetPermissions = 3, Transfer = 4 }

    // A cabinet reply always acknowledges an action, even when it has no item.
    public sealed class CabinetReplyGuard
    {
        private readonly Guid _epoch, _disk;
        private readonly long _id;
        private readonly CabinetMutation _action;
        private readonly ItemKey? _insertKey;
        public bool Consumed { get; private set; }

        public CabinetReplyGuard(Guid epoch, long id, CabinetMutation action, ItemKey? insertKey, Guid disk)
        {
            if (epoch == Guid.Empty || id <= 0 || !Enum.IsDefined(typeof(CabinetMutation), action)
                || (action == CabinetMutation.Insert ? !insertKey.HasValue || insertKey.Value.ToArray().Length == 0 : disk == Guid.Empty))
                throw new ArgumentException("Invalid cabinet exchange.");
            _epoch = epoch; _id = id; _action = action; _insertKey = insertKey; _disk = disk;
        }

        public bool Matches(Guid epoch, long id, CabinetMutation action, bool success, ItemKey? key, Guid? disk, bool isDisk)
        {
            if (Consumed || epoch != _epoch || id != _id || action != _action || isDisk != key.HasValue) return false;
            if (_action == CabinetMutation.Insert)
                return success ? !key.HasValue : isDisk && key.HasValue && key == _insertKey;
            if (_action == CabinetMutation.Remove && success)
                return isDisk && key.HasValue && disk == _disk;
            return !key.HasValue;
        }

        public bool TryConsume(Guid epoch, long id, CabinetMutation action, bool success, ItemKey? key, Guid? disk, bool isDisk)
        {
            if (!Matches(epoch, id, action, success, key, disk, isDisk)) return false;
            Consumed = true;
            return true;
        }
    }
}
