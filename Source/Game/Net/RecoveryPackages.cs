using System;
using System.IO;
using RefinedStorageControl.Game.Persistence;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscRecoveryQuery : NetPackage
    {
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        public override void read(PooledBinaryReader reader) { }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (ConnectionManager.Instance.IsServer && Sender?.InternalId != null)
                Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscRecoveryState>()
                    .Setup(TransferRecoveryFile.CanAccept, TransferRecoveryFile.WorldId, TransferRecoveryFile.AvailabilityError));
        }
    }

    [Preserve]
    public class NetPackageRscRecoveryState : NetPackage
    {
        private bool _ready;
        private Guid _world;
        private string _error;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscRecoveryState Setup(bool ready, Guid world, string error)
        { _ready = ready; _world = world; _error = error ?? ""; return this; }
        public override void read(PooledBinaryReader reader)
        { _ready = reader.ReadBoolean(); _world = new Guid(reader.ReadBytes(16)); _error = reader.ReadString(); }
        public override void write(PooledBinaryWriter writer)
        { base.write(writer); var w = (BinaryWriter)writer; w.Write(_ready); w.Write(_world.ToByteArray()); w.Write(_error); }
        public override void ProcessPackage(World world, GameManager callbacks)
        { if (!ConnectionManager.Instance.IsServer) ClientSession.OnRecoveryState(_ready, _world, _error); }
    }
}
