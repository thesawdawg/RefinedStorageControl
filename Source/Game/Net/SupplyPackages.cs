using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Supply;
using RefinedStorageControl.Routing;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscSupplyEdit : NetPackage
    {
        private sealed class State
        {
            public readonly TransferRequestSequence Sequence = new TransferRequestSequence();
            public readonly SupplyEditorContext Context = new SupplyEditorContext();
        }
        private static ConditionalWeakTable<ClientInfo, State> States = new ConditionalWeakTable<ClientInfo, State>();
        internal static void Reset() { States = new ConditionalWeakTable<ClientInfo, State>(); UI.XUiC_RscSupply.ResetSession(); }
        private Guid _world, _epoch, _window; private long _id; private Vector3i _pos; private byte[] _body;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscSupplyEdit Setup(Guid world, Guid epoch, Guid window, long id, Vector3i pos, SupplyEditRequest q)
        { _world = world; _epoch = epoch; _window = window; _id = id; _pos = pos; _body = q.Encode(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(SupplyWire.Bytes(r, 16)); _epoch = new Guid(SupplyWire.Bytes(r, 16)); _window = new Guid(SupplyWire.Bytes(r, 16));
            _id = r.ReadInt64(); _pos = StreamUtils.ReadVector3i(r); _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
            if (_world == Guid.Empty || _epoch == Guid.Empty || _window == Guid.Empty || _id < 1) throw new InvalidDataException("Invalid supply identity.");
            SupplyEditRequest.Read(_body);
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_window.ToByteArray());
            w.Write(_id); StreamUtils.Write(bw, _pos); w.Write(_body.Length); w.Write(_body);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null || Sender.disconnecting
                || !ReferenceEquals(ConnectionManager.Instance.Clients.ForEntityId(Sender.entityId), Sender)) return;
            var s = States.GetValue(Sender, _ => new State()); if (!s.Sequence.TryAccept(_epoch, _id)) return;
            var v = SupplyEditorService.Handle(world?.GetEntity(Sender.entityId) as EntityPlayer, Sender.InternalId, _pos,
                _world, _window, SupplyEditRequest.Read(_body), s.Context);
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscSupplyState>().Setup(_world, _epoch, _window, _id, v));
        }
    }
    [Preserve]
    public class NetPackageRscSupplyState : NetPackage
    {
        private Guid _world, _epoch, _window; private long _id; private byte[] _body;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscSupplyState Setup(Guid world, Guid epoch, Guid window, long id, SupplyView v)
        { _world = world; _epoch = epoch; _window = window; _id = id; _body = v.Encode(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(SupplyWire.Bytes(r, 16)); _epoch = new Guid(SupplyWire.Bytes(r, 16)); _window = new Guid(SupplyWire.Bytes(r, 16));
            _id = r.ReadInt64(); _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes)); SupplyView.Read(_body);
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_window.ToByteArray());
            w.Write(_id); w.Write(_body.Length); w.Write(_body);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        { if (!ConnectionManager.Instance.IsServer) UI.XUiC_RscSupply.Accept(_world, _epoch, _window, _id, SupplyView.Read(_body)); }
    }
}
