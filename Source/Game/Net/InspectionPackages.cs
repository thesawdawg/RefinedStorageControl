using System.IO;
using RefinedStorageControl.Game.Topology;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscInspect : NetPackage
    {
        private Vector3i _pos;
        private int _request, _action;
        private string _name, _token;
        private bool _aliases;
        private int _index;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscInspect Setup(Vector3i pos, int request, int action, string name, bool aliases = false, int index = 0, string token = "")
        { _pos = pos; _request = request; _action = action; _name = name ?? ""; _aliases = aliases; _index = index; _token = token ?? ""; return this; }
        public override void read(PooledBinaryReader r)
        { _pos = StreamUtils.ReadVector3i(r); _request = r.ReadInt32(); _action = r.ReadInt32(); _name = r.ReadString(); _aliases = r.ReadBoolean(); _index = r.ReadInt32(); _token = r.ReadString(); }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); StreamUtils.Write(bw, _pos);
            var w = (BinaryWriter)bw; w.Write(_request); w.Write(_action); w.Write(_name); w.Write(_aliases); w.Write(_index); w.Write(_token);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender == null) return;
            if (_action < 0 || _action > 2 || _name.Length > 256 || _token.Length > 32 || _index < 0 || _index > 5) return;
            var player = world?.GetEntity(Sender.entityId) as EntityPlayer;
            var view = _aliases ? Providers.ContainerAliasService.Build(player, Sender.InternalId, _pos, _index, _action, _name, _token)
                : DeviceInspection.Build(player, Sender.InternalId, _pos, _action, _name);
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscInspectState>().Setup(_request, view));
        }
    }

    [Preserve]
    public class NetPackageRscInspectState : NetPackage
    {
        private int _request;
        private DeviceInspection _view;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscInspectState Setup(int request, DeviceInspection view)
        { _request = request; _view = view; return this; }
        public override void read(PooledBinaryReader r)
        {
            _request = r.ReadInt32();
            _view = new DeviceInspection { Title = r.ReadString(), Label = r.ReadString(), Status = r.ReadString(),
                Details = r.ReadString(), Message = r.ReadString(), CanRename = r.ReadBoolean(), AliasCount = r.ReadInt32(), AliasToken = r.ReadString() };
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw;
            w.Write(_request); w.Write(_view.Title); w.Write(_view.Label); w.Write(_view.Status);
            w.Write(_view.Details); w.Write(_view.Message); w.Write(_view.CanRename); w.Write(_view.AliasCount); w.Write(_view.AliasToken);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer) UI.XUiC_RscInspect.Accept(_request, _view);
        }
    }
}
