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
        private string _name;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscInspect Setup(Vector3i pos, int request, int action, string name)
        { _pos = pos; _request = request; _action = action; _name = name ?? ""; return this; }
        public override void read(PooledBinaryReader r)
        { _pos = StreamUtils.ReadVector3i(r); _request = r.ReadInt32(); _action = r.ReadInt32(); _name = r.ReadString(); }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); StreamUtils.Write(bw, _pos);
            var w = (BinaryWriter)bw; w.Write(_request); w.Write(_action); w.Write(_name);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender == null) return;
            if (_action < 0 || _action > 2 || _name.Length > 256) return;
            var view = DeviceInspection.Build(world?.GetEntity(Sender.entityId) as EntityPlayer,
                Sender.InternalId, _pos, _action, _name);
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
                Details = r.ReadString(), Message = r.ReadString(), CanRename = r.ReadBoolean() };
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw;
            w.Write(_request); w.Write(_view.Title); w.Write(_view.Label); w.Write(_view.Status);
            w.Write(_view.Details); w.Write(_view.Message); w.Write(_view.CanRename);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer) UI.XUiC_RscInspect.Accept(_request, _view);
        }
    }
}
