using System;
using System.IO;
using RefinedStorageControl.Diagnostics;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.UI;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscRecoveryCompare : NetPackage
    {
        private Guid _token, _world;
        private Guid[] _epochs;
        private long[] _requests;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscRecoveryCompare Setup(Guid token, Guid world, RecoveryRecord[] rows)
        {
            _token = token; _world = world; _epochs = new Guid[rows.Length]; _requests = new long[rows.Length];
            for (int i = 0; i < rows.Length; i++) { _epochs[i] = rows[i].Epoch; _requests[i] = RecoveryComparison.RequestId(rows[i]); }
            return this;
        }
        public override void read(PooledBinaryReader r)
        {
            _token = new Guid(r.ReadBytes(16)); _world = new Guid(r.ReadBytes(16)); int count = r.ReadInt32();
            if (count < 1 || count > 32 || _token == Guid.Empty || _world == Guid.Empty) throw new InvalidDataException("Invalid recovery comparison batch.");
            _epochs = new Guid[count]; _requests = new long[count];
            for (int i = 0; i < count; i++)
            {
                _epochs[i] = new Guid(r.ReadBytes(16)); _requests[i] = r.ReadInt64();
                if (_epochs[i] == Guid.Empty || _requests[i] <= 0) throw new InvalidDataException("Invalid recovery identity.");
            }
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_token.ToByteArray()); w.Write(_world.ToByteArray()); w.Write(_epochs.Length);
            for (int i = 0; i < _epochs.Length; i++) { w.Write(_epochs[i].ToByteArray()); w.Write(_requests[i]); }
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null || !(world?.GetEntity(Sender.entityId) is EntityPlayer)) return;
            var observations = new HostRecoveryObservation[_epochs.Length];
            for (int i = 0; i < observations.Length; i++)
                // No user id is accepted from the client. Historical records are always scoped to Sender.
                observations[i] = TransferRecoveryFile.Compare(Sender.InternalId, _world, _epochs[i], _requests[i]);
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscRecoveryCompared>().Setup(_token, _world, observations));
        }
    }

    [Preserve]
    public class NetPackageRscRecoveryCompared : NetPackage
    {
        private Guid _token, _world;
        private HostRecoveryObservation[] _rows;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscRecoveryCompared Setup(Guid token, Guid world, HostRecoveryObservation[] rows)
        { _token = token; _world = world; _rows = rows; return this; }
        public override void read(PooledBinaryReader r)
        {
            _token = new Guid(r.ReadBytes(16)); _world = new Guid(r.ReadBytes(16)); int count = r.ReadInt32();
            if (count < 1 || count > 32) throw new InvalidDataException("Invalid recovery comparison reply.");
            _rows = new HostRecoveryObservation[count];
            for (int i = 0; i < count; i++)
                _rows[i] = new HostRecoveryObservation((HostRecoveryState)r.ReadInt32(), new Guid(r.ReadBytes(16)),
                    r.ReadInt64(), r.ReadInt64(), r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadString(), r.ReadString(), r.ReadString(), r.ReadString());
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_token.ToByteArray()); w.Write(_world.ToByteArray()); w.Write(_rows.Length);
            foreach (var row in _rows)
            {
                w.Write((int)row.State); w.Write(row.Epoch.ToByteArray()); w.Write(row.Request); w.Write(row.HostRequest);
                w.Write(row.Operation); w.Write(row.Moved); w.Write(row.Returned);
                w.Write(row.PlayerSave);
                w.Write(row.CabinetRestart);
                w.Write(row.ProviderState);
                w.Write(row.ProviderSave);
            }
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        { if (!ConnectionManager.Instance.IsServer) XUiC_RscRecovery.Accept(_token, _world, _rows); }
    }
}
