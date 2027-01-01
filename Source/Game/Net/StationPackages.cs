using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Supply;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    /// <summary>One click in the Stations tab of a terminal, from a player to the host. A repeated or reordered one is ignored.</summary>
    [Preserve]
    public class NetPackageRscStationEdit : NetPackage
    {
        private static ConditionalWeakTable<ClientInfo, TransferRequestSequence> _sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
        private Guid _epoch;
        private long _id;
        private Vector3i _pos;
        private byte[] _body;

        internal static void Reset()
        {
            _sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
            UI.StationPanelSession.ResetSession();
        }

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscStationEdit Setup(Guid epoch, long id, Vector3i pos, StationRequest request)
        {
            _epoch = epoch; _id = id; _pos = pos; _body = request.Encode();
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _epoch = SupplyWire.Guid(r); _id = r.ReadInt64(); _pos = StreamUtils.ReadVector3i(r);
            _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
            if (_epoch == Guid.Empty || _id < 1)
                throw new InvalidDataException("Invalid station request.");
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            var w = (BinaryWriter)bw;
            w.Write(_epoch.ToByteArray()); w.Write(_id); StreamUtils.Write(bw, _pos); w.Write(_body.Length); w.Write(_body);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null || Sender.disconnecting
                || !ReferenceEquals(ConnectionManager.Instance.Clients.ForEntityId(Sender.entityId), Sender)
                || !_sequences.GetValue(Sender, _ => new TransferRequestSequence()).TryAccept(_epoch, _id))
                return;
            var view = Crafting.StationControl.Handle(world?.GetEntity(Sender.entityId) as EntityPlayer, Sender.InternalId, _pos, StationRequest.Read(_body));
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscStationState>().Setup(_epoch, _id, view));
        }
    }

    /// <summary>The host's answer: what the tab shows now.</summary>
    [Preserve]
    public class NetPackageRscStationState : NetPackage
    {
        private Guid _epoch;
        private long _id;
        private byte[] _body;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscStationState Setup(Guid epoch, long id, StationView view)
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
                UI.StationPanelSession.Accept(_epoch, _id, StationView.Read(_body));
        }
    }
}
