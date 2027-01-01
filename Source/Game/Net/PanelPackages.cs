using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Supply;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    /// <summary>One click in the Power Panel's window, from a player to the host. A repeated or reordered one is ignored.</summary>
    [Preserve]
    public class NetPackageRscPanelEdit : NetPackage
    {
        private static ConditionalWeakTable<ClientInfo, TransferRequestSequence> _sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
        private Guid _epoch;
        private long _id;
        private Vector3i _pos;
        private byte[] _body;

        internal static void Reset()
        {
            _sequences = new ConditionalWeakTable<ClientInfo, TransferRequestSequence>();
            UI.XUiC_RscPowerPanel.ResetSession();
        }

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscPanelEdit Setup(Guid epoch, long id, Vector3i pos, PanelRequest request)
        {
            _epoch = epoch; _id = id; _pos = pos; _body = request.Encode();
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _epoch = SupplyWire.Guid(r); _id = r.ReadInt64(); _pos = StreamUtils.ReadVector3i(r);
            _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
            if (_epoch == Guid.Empty || _id < 1)
                throw new InvalidDataException("Invalid power panel request.");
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
            var view = PowerSwitchboard.Handle(world?.GetEntity(Sender.entityId) as EntityPlayer, Sender.InternalId, _pos, PanelRequest.Read(_body));
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscPanelState>().Setup(_epoch, _id, view));
        }
    }

    /// <summary>The host's answer: what the window shows now.</summary>
    [Preserve]
    public class NetPackageRscPanelState : NetPackage
    {
        private Guid _epoch;
        private long _id;
        private byte[] _body;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscPanelState Setup(Guid epoch, long id, PanelView view)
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
                UI.XUiC_RscPowerPanel.Accept(_epoch, _id, PanelView.Read(_body));
        }
    }
}
