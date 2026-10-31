using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Routing;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscRestockCommand : NetPackage
    {
        private static ConditionalWeakTable<ClientInfo, TransferRequestSequence> Sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
        internal static void Reset() { Sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>(); RemoteRestockService.Reset(); }
        private Guid _world, _epoch, _window; private long _id; private Vector3i _pos; private byte[] _body;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscRestockCommand Setup(Guid world, Guid epoch, Guid window, long id, Vector3i pos, RestockCommand q)
        { _world = world; _epoch = epoch; _window = window; _id = id; _pos = pos; _body = q.Encode(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(LoadoutWire.Bytes(r, 16)); _epoch = new Guid(LoadoutWire.Bytes(r, 16)); _window = new Guid(LoadoutWire.Bytes(r, 16));
            _id = r.ReadInt64(); _pos = StreamUtils.ReadVector3i(r); _body = LoadoutWire.Bytes(r, LoadoutWire.Count(r, LoadoutWire.MaxBytes));
            if (_world == Guid.Empty || _epoch == Guid.Empty || _window == Guid.Empty || _id < 1) throw new InvalidDataException("Invalid restock identity.");
            RestockCommand.Read(_body);
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_window.ToByteArray());
            w.Write(_id); StreamUtils.Write(bw, _pos); w.Write(_body.Length); w.Write(_body);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null || !Sequences.GetValue(Sender, _ => new TransferRequestSequence()).TryAccept(_epoch, _id)) return;
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscRestockState>().Setup(_world, _epoch, _window, _id,
                RemoteRestockService.Handle(Sender, _world, _window, _pos, RestockCommand.Read(_body))));
        }
    }
    [Preserve]
    public class NetPackageRscRestockState : NetPackage
    {
        private Guid _world, _epoch, _window; private long _id; private byte[] _body;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscRestockState Setup(Guid world, Guid epoch, Guid window, long id, RestockReport view)
        { _world = world; _epoch = epoch; _window = window; _id = id; _body = view.Encode(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(LoadoutWire.Bytes(r, 16)); _epoch = new Guid(LoadoutWire.Bytes(r, 16)); _window = new Guid(LoadoutWire.Bytes(r, 16));
            _id = r.ReadInt64(); _body = LoadoutWire.Bytes(r, LoadoutWire.Count(r, LoadoutWire.MaxBytes)); RestockReport.Read(_body);
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_window.ToByteArray());
            w.Write(_id); w.Write(_body.Length); w.Write(_body);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        { if (!ConnectionManager.Instance.IsServer) RemoteRestockClient.Accept(_world, _epoch, _window, _id, RestockReport.Read(_body)); }
    }
}
