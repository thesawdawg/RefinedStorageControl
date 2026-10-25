using System.IO;
using RefinedStorageControl.Game.Topology;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscNetworkQuery : NetPackage
    {
        private Vector3i _pos;
        private int _request, _page;
        private bool _providers;
        private ItemValue _probe;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscNetworkQuery Setup(Vector3i pos, int request, bool providers, int page, ItemValue probe)
        { _pos = pos; _request = request; _providers = providers; _page = page; _probe = probe; return this; }
        public override void read(PooledBinaryReader r)
        {
            _pos = StreamUtils.ReadVector3i(r); _request = r.ReadInt32(); _providers = r.ReadBoolean(); _page = r.ReadInt32();
            _probe = null;
            if (r.ReadBoolean()) { _probe = new ItemValue(); _probe.Read(r); }
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); StreamUtils.Write(bw, _pos); var w = (BinaryWriter)bw;
            w.Write(_request); w.Write(_providers); w.Write(_page); w.Write(_probe != null);
            _probe?.Write(bw);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender == null) return;
            var page = NetworkDiagnostics.Build(world?.GetEntity(Sender.entityId) as EntityPlayer,
                Sender.InternalId, _pos, _providers, _page, _probe);
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscNetworkPage>().Setup(_request, page));
        }
    }

    [Preserve]
    public class NetPackageRscNetworkPage : NetPackage
    {
        private int _request;
        private NetworkPage _page;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscNetworkPage Setup(int request, NetworkPage page)
        { _request = request; _page = page; return this; }
        public override void read(PooledBinaryReader r) { _request = r.ReadInt32(); _page = NetworkPage.Read(r); }
        public override void write(PooledBinaryWriter bw)
        { base.write(bw); var w = (BinaryWriter)bw; w.Write(_request); _page.Write(w); }
        public override void ProcessPackage(World world, GameManager callbacks)
        { if (!ConnectionManager.Instance.IsServer) UI.NetworkPanelSession.Accept(_request, _page); }
    }
}
