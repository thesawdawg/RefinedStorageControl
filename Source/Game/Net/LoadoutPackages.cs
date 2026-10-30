using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Routing;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscLoadoutEdit : NetPackage
    {
        private sealed class State
        {
            public readonly TransferRequestSequence Sequence = new TransferRequestSequence();
            public readonly LoadoutDraftSession Capture = new LoadoutDraftSession();
        }
        private static ConditionalWeakTable<ClientInfo, State> Sessions = new ConditionalWeakTable<ClientInfo, State>();
        internal static void Reset() => Sessions = new ConditionalWeakTable<ClientInfo, State>();
        private Guid _world, _epoch, _window;
        private long _id; private Vector3i _pos; private byte[] _body;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscLoadoutEdit Setup(Guid world, Guid epoch, Guid window, long id, Vector3i pos, LoadoutEditRequest request)
        { _world = world; _epoch = epoch; _window = window; _id = id; _pos = pos; _body = request.Encode(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(LoadoutWire.Bytes(r, 16)); _epoch = new Guid(LoadoutWire.Bytes(r, 16)); _window = new Guid(LoadoutWire.Bytes(r, 16));
            _id = r.ReadInt64(); _pos = StreamUtils.ReadVector3i(r); _body = LoadoutWire.Bytes(r, LoadoutWire.Count(r, LoadoutWire.MaxBytes));
            if (_world == Guid.Empty || _epoch == Guid.Empty || _window == Guid.Empty || _id <= 0) throw new InvalidDataException("Invalid loadout request identity.");
            LoadoutEditRequest.Read(_body);
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw;
            w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray()); w.Write(_window.ToByteArray()); w.Write(_id);
            StreamUtils.Write(bw, _pos); w.Write(_body.Length); w.Write(_body);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null) return;
            var state = Sessions.GetValue(Sender, _ => new State());
            if (!state.Sequence.TryAccept(_epoch, _id)) return;
            var view = LoadoutService.Handle(world?.GetEntity(Sender.entityId) as EntityPlayer, Sender.InternalId, _pos, _world,
                LoadoutEditRequest.Read(_body), state.Capture, _window, item => {
                    var data = Sender.latestPlayerData;
                    return data != null && data.id == Sender.entityId && data.bagData != null && data.bagData.Length <= LoadoutBackpackReader.MaxBytes
                        && LoadoutService.SnapshotContains(data.bagData.ToArray(), item);
                }, () => {
                    var data = Sender.latestPlayerData;
                    if (data == null || data.id != Sender.entityId || data.bagData == null || data.bagData.Length > LoadoutBackpackReader.MaxBytes)
                        throw new InvalidOperationException("Backpack snapshot unavailable. Refresh and capture again.");
                    return LoadoutService.SnapshotBackpack(data.bagData.ToArray());
                });
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscLoadoutView>().Setup(_world, _epoch, _window, _id, view));
        }
    }
    [Preserve]
    public class NetPackageRscLoadoutView : NetPackage
    {
        private Guid _world, _epoch, _window; private long _id; private byte[] _body;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscLoadoutView Setup(Guid world, Guid epoch, Guid window, long id, LoadoutEditorView view)
        { _world = world; _epoch = epoch; _window = window; _id = id; _body = view.Encode(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _world = new Guid(LoadoutWire.Bytes(r, 16)); _epoch = new Guid(LoadoutWire.Bytes(r, 16)); _window = new Guid(LoadoutWire.Bytes(r, 16));
            _id = r.ReadInt64(); _body = LoadoutWire.Bytes(r, LoadoutWire.Count(r, LoadoutWire.MaxBytes)); LoadoutEditorView.Read(_body);
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray());
            w.Write(_window.ToByteArray()); w.Write(_id); w.Write(_body.Length); w.Write(_body);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        { if (!ConnectionManager.Instance.IsServer) UI.XUiC_RscLoadouts.Accept(_world, _epoch, _window, _id, LoadoutEditorView.Read(_body)); }
    }
}
