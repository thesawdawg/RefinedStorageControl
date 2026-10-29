using System;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using System.IO;
using RefinedStorageControl.Access;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Providers;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    internal enum CabinetAction { Query, Insert, Remove, SetPermissions, Transfer }

    // Client -> server: read the cabinet or act on it. An Insert carries the disk
    // item, already removed from the client's backpack; if the server refuses it,
    // the item returns in the same correlated cabinet acknowledgement.
    [Preserve]
    public class NetPackageRscCabinet : NetPackage
    {
        private Vector3i _pos;
        private CabinetAction _action;
        private int _slot;
        private string _target = "";
        private DigitalPermission _perms;
        private ItemValue _item;
        private Guid _epoch, _disk;
        private long _requestId;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscCabinet Setup(Vector3i pos, CabinetAction action, int slot = -1, string target = null,
            DigitalPermission perms = DigitalPermission.None, ItemValue item = null, Guid epoch = default, long requestId = 0, Guid disk = default)
        {
            _pos = pos;
            _action = action;
            _slot = slot;
            _target = target ?? "";
            _perms = perms;
            _item = item; _epoch = epoch; _requestId = requestId; _disk = disk;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _action = (CabinetAction)_br.ReadInt32();
            _epoch = new Guid(_br.ReadBytes(16)); _requestId = _br.ReadInt64(); _disk = new Guid(_br.ReadBytes(16));
            _slot = _br.ReadInt32();
            _target = _br.ReadString();
            _perms = (DigitalPermission)_br.ReadInt32();
            _item = null;
            if (_br.ReadBoolean())
            {
                _item = new ItemValue();
                _item.Read(_br);
            }
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            var w = (BinaryWriter)_bw;
            StreamUtils.Write(_bw, _pos);
            w.Write((int)_action);
            w.Write(_epoch.ToByteArray()); w.Write(_requestId); w.Write(_disk.ToByteArray());
            w.Write(_slot);
            w.Write(_target);
            w.Write((int)_perms);
            w.Write(_item != null);
            if (_item != null)
                _item.Write(_bw);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                return;
            if (Sender == null || !Enum.IsDefined(typeof(CabinetAction), _action)) return;
            bool mutation = _action != CabinetAction.Query;
            if (mutation && !TerminalRequestGuard.TryBegin(Sender, _epoch, _requestId, "Cabinet" + _action, _pos, 1,
                _item == null || _item.IsEmpty() ? (Storage.ItemKey?)null : ItemKeys.FromItemValue(_item),
                "slot=" + _slot + ";disk=" + _disk.ToString("N") + ";target=" + _target + ";perms=" + (int)_perms)) return;
            if (!mutation && (_item != null || _requestId != 0 || _epoch != Guid.Empty)) return;
            if (mutation && (_action == CabinetAction.Insert ? _item == null || !DiskItems.TryGetTier(_item, out _) : _item != null)) return;
            string message = null;
            ItemValue giveBack = null;
            bool authorized = RemoteGuard.TryAuthorize(Sender, _pos, NodeKind.DriveCabinet, out var user, out message);
            if (!authorized)
            {
                giveBack = _item; // never keep an item for a refused request
            }
            else if (mutation && _action != CabinetAction.Insert && !CurrentDiskMatches())
                message = "The selected disk changed; refresh the cabinet and try again.";
            else
            {
                switch (_action)
                {
                    case CabinetAction.Insert:
                        message = _item == null ? "Nothing to insert" : CabinetService.InsertDisk(user, _pos, _slot, _item, out _);
                        if (message != null)
                            giveBack = _item;
                        break;
                    case CabinetAction.Remove:
                        message = CabinetService.RemoveDisk(user, _pos, _slot, out giveBack);
                        break;
                    case CabinetAction.SetPermissions:
                        message = CabinetService.SetPermissions(user, _pos, _slot, _target, _perms);
                        break;
                    case CabinetAction.Transfer:
                        message = CabinetService.TransferOwnership(user, _pos, _slot, _target);
                        break;
                }
            }
            if (mutation && !TransferRecoveryFile.Complete(Sender, _epoch, _requestId, "Cabinet" + _action, _pos,
                message == null ? 1 : 0, giveBack == null ? 0 : 1, giveBack, message)) return;
            var view = authorized ? CabinetService.BuildView(user, _pos) : new CabinetView { Error = message };
            if (mutation) RscLog.Event("cabinet-receipt", _epoch.ToString("N") + "/" + _requestId
                + " " + _action + " success=" + (message == null) + " returned=" + (giveBack != null)
                + " for=" + Sender.InternalId.CombinedString);
            var reply = NetPackageManager.GetPackage<NetPackageRscCabinetState>()
                .Setup(_pos, message, view, _epoch, _requestId, _action, message == null, giveBack);
            if (mutation && (_action == CabinetAction.Insert || _action == CabinetAction.Remove))
                LiveReplyRecovery.Remember(Sender, _epoch, _requestId, "Cabinet" + _action, reply);
            Sender.SendPackage(reply);
        }
        private bool CurrentDiskMatches()
        {
            var store = DiskFile.Store;
            return store != null && _slot >= 0 && _slot < Storage.DiskStore.CabinetSlots && _disk != Guid.Empty
                && store.Slots(RscBlocks.ToNodeId(_pos).Value)[_slot] == _disk;
        }
    }

    // Server -> client: cabinet contents for that player plus the result of the action.
    [Preserve]
    public class NetPackageRscCabinetState : NetPackage
    {
        private Vector3i _pos;
        private string _message;
        private CabinetView _view;
        private Guid _epoch;
        private long _requestId;
        private CabinetAction _action;
        private bool _success;
        private ItemValue _item;
        private Guid _recoveryStore;
        private long _recoveryCustody;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscCabinetState Setup(Vector3i pos, string message, CabinetView view, Guid epoch, long requestId, CabinetAction action, bool success, ItemValue item)
        {
            _pos = pos;
            _message = message;
            _view = view; _epoch = epoch; _requestId = requestId; _action = action; _success = success; _item = item;
            return this;
        }

        public override void read(PooledBinaryReader _br)
        {
            ReadExchange(_br);
            _view = CabinetView.Read(_br);
        }

        private void ReadExchange(PooledBinaryReader _br)
        {
            _pos = StreamUtils.ReadVector3i(_br);
            _epoch = new Guid(_br.ReadBytes(16)); _requestId = _br.ReadInt64();
            _action = (CabinetAction)_br.ReadInt32(); _success = _br.ReadBoolean();
            _item = null;
            if (_br.ReadBoolean()) { _item = new ItemValue(); _item.Read(_br); }
            _message = _br.ReadBoolean() ? _br.ReadString() : null;
        }

        public override void write(PooledBinaryWriter _bw)
        {
            base.write(_bw);
            WriteExchange(_bw);
            _view.Write((BinaryWriter)_bw);
        }

        private void WriteExchange(PooledBinaryWriter _bw)
        {
            var w = (BinaryWriter)_bw;
            StreamUtils.Write(_bw, _pos);
            ((BinaryWriter)_bw).Write(_epoch.ToByteArray()); ((BinaryWriter)_bw).Write(_requestId);
            ((BinaryWriter)_bw).Write((int)_action); ((BinaryWriter)_bw).Write(_success);
            ((BinaryWriter)_bw).Write(_item != null); if (_item != null) _item.Write(_bw);
            w.Write(_message != null);
            if (_message != null)
                w.Write(_message);
        }

        // Deliberately excludes CabinetView: owner/allowlist/stock must be queried with current authority.
        internal byte[] RecoveryPayload(Storage.DiskStore store)
        {
            using (var memory = new MemoryStream())
            {
                using (var w = MemoryPools.poolBinaryWriter.AllocSync(_bReset: false))
                {
                    w.SetBaseStream(memory); var writer = (BinaryWriter)w;
                    var disk = DiskItems.DiskId(_item);
                    writer.Write(1); writer.Write((store?.RuntimeId ?? Guid.Empty).ToByteArray());
                    writer.Write(disk.HasValue && DiskItems.WorldId(_item) == store?.WorldId ? store?.CustodyVersion(disk.Value) ?? -1 : -1);
                    WriteExchange(w);
                }
                return memory.ToArray();
            }
        }
        internal void ReadRecoveryPayload(byte[] payload)
        {
            using (var memory = new MemoryStream(payload))
            using (var r = MemoryPools.poolBinaryReader.AllocSync(_bReset: false))
            {
                r.SetBaseStream(memory);
                if (r.ReadInt32() != 1) throw new InvalidDataException("Unsupported cabinet recovery envelope.");
                _recoveryStore = new Guid(r.ReadBytes(16)); _recoveryCustody = r.ReadInt64();
                if (_recoveryStore == Guid.Empty || _recoveryCustody < -1) throw new InvalidDataException("Invalid cabinet custody envelope.");
                ReadExchange(r);
                if (memory.Position != memory.Length) throw new InvalidDataException("Trailing cabinet recovery data.");
            }
            _view = new CabinetView { Error = "Historical exchange recovered; refresh current cabinet access." };
        }
        internal bool MatchesRecovery(CabinetReplyGuard guard, Vector3i pos, Guid world)
        {
            bool isDisk = DiskItems.TryGetTier(_item, out _);
            var key = _item == null || _item.IsEmpty() || _item.ItemClass == null ? (Storage.ItemKey?)null : ItemKeys.FromItemValue(_item);
            return _pos == pos && guard.Matches(_epoch, _requestId, (CabinetMutation)_action, _success, key, DiskItems.DiskId(_item), isDisk)
                && (_action != CabinetAction.Remove || !_success || DiskItems.WorldId(_item) == world);
        }
        internal bool CanRecoverDisk(Storage.DiskStore store)
        {
            if (store == null || store.RuntimeId != _recoveryStore) return false;
            var disk = DiskItems.DiskId(_item);
            bool localRecord = disk.HasValue && DiskItems.WorldId(_item) == store.WorldId && store.Get(disk.Value) != null;
            if (disk.HasValue && DiskItems.WorldId(_item) == store.WorldId
                && !CabinetRecoveryPolicy.CustodyAllows(_recoveryCustody, localRecord, store.CustodyVersion(disk.Value))) return false;
            return CabinetRecoveryPolicy.MayDeliver((CabinetMutation)_action, _success, _item != null, DiskItems.TryGetTier(_item, out _),
                disk, DiskItems.WorldId(_item), store.WorldId, disk.HasValue && store.Get(disk.Value) != null,
                disk.HasValue && store.FindCabinet(disk.Value).HasValue);
        }
        internal bool CanRecoverSavedDisk(Storage.DiskStore store)
        {
            if (store == null || store.RuntimeId == _recoveryStore) return false;
            var disk = DiskItems.DiskId(_item);
            bool record = disk.HasValue && DiskItems.WorldId(_item) == store.WorldId && store.Get(disk.Value) != null;
            if (disk.HasValue && DiskItems.WorldId(_item) == store.WorldId
                && !CabinetRecoveryPolicy.SavedCustodyAllows(_recoveryCustody, record, store.CustodyVersion(disk.Value))) return false;
            return CabinetRecoveryPolicy.MayDeliver((CabinetMutation)_action, _success, _item != null, DiskItems.TryGetTier(_item, out _),
                disk, DiskItems.WorldId(_item), store.WorldId, record, disk.HasValue && store.FindCabinet(disk.Value).HasValue);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                ClientSession.OnCabinetReply(_pos, _message, _view, _epoch, _requestId, _action, _success, _item);
        }
    }
}
