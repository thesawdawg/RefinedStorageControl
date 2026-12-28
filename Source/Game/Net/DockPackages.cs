using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Logistics;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Supply;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    // One click in the dock window, client to host. The player is the sender; a
    // repeated or reordered package is ignored, so a click never runs twice.
    [Preserve]
    public class NetPackageRscDockEdit : NetPackage
    {
        private static ConditionalWeakTable<ClientInfo, TransferRequestSequence> _sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
        private Guid _world, _epoch;
        private long _id;
        private Vector3i _pos;
        private byte[] _body;

        internal static void Reset()
        {
            _sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
            UI.XUiC_RscDock.ResetSession();
        }

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscDockEdit Setup(Guid world, Guid epoch, long id, Vector3i pos, DockRequest request)
        {
            _world = world; _epoch = epoch; _id = id; _pos = pos; _body = request.Encode();
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _world = SupplyWire.Guid(r); _epoch = SupplyWire.Guid(r); _id = r.ReadInt64(); _pos = StreamUtils.ReadVector3i(r);
            _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
            if (_world == Guid.Empty || _epoch == Guid.Empty || _id < 1)
                throw new InvalidDataException("Invalid dock request.");
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            var w = (BinaryWriter)bw;
            w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_id); StreamUtils.Write(bw, _pos);
            w.Write(_body.Length); w.Write(_body);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null || Sender.disconnecting
                || !ReferenceEquals(ConnectionManager.Instance.Clients.ForEntityId(Sender.entityId), Sender)
                || !_sequences.GetValue(Sender, _ => new TransferRequestSequence()).TryAccept(_epoch, _id))
                return;
            var view = DockEditorService.Handle(world?.GetEntity(Sender.entityId) as EntityPlayer, Sender.InternalId, _pos, _world, DockRequest.Read(_body));
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscDockState>().Setup(_epoch, _id, view));
        }
    }

    // The host's answer: what this player may see of the dock now.
    [Preserve]
    public class NetPackageRscDockState : NetPackage
    {
        private Guid _epoch;
        private long _id;
        private byte[] _body;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscDockState Setup(Guid epoch, long id, DockView view)
        {
            _epoch = epoch; _id = id; _body = view.Encode();
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _epoch = SupplyWire.Guid(r); _id = r.ReadInt64();
            _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            var w = (BinaryWriter)bw;
            w.Write(_epoch.ToByteArray()); w.Write(_id); w.Write(_body.Length); w.Write(_body);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                UI.XUiC_RscDock.Accept(_epoch, _id, DockView.Read(_body));
        }
    }
}
