using System;
using System.IO;
using RefinedStorageControl.Game.Persistence;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscProviderCheckpoint : NetPackage
    {
        private Guid _world, _epoch;
        private long _request;
        private string _operation;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscProviderCheckpoint Setup(Guid world, Guid epoch, long request, string operation)
        { _world = world; _epoch = epoch; _request = request; _operation = operation; return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(r.ReadBytes(16)); _epoch = new Guid(r.ReadBytes(16)); _request = r.ReadInt64(); _operation = r.ReadString();
            if (_world == Guid.Empty || _epoch == Guid.Empty || _request <= 0 || (_operation != "Store" && _operation != "Take"))
                throw new InvalidDataException("Invalid provider checkpoint request.");
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_request); w.Write(_operation);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (ConnectionManager.Instance.IsServer && Sender?.InternalId != null && world?.GetEntity(Sender.entityId) is EntityPlayer)
            {
                ProviderSaveCheckpointFile.Request(Sender, _world, _epoch, _request, _operation);
                PhysicalChunkCheckpointFile.Request(Sender, _world, _epoch, _request, _operation);
            }
        }
    }
}
