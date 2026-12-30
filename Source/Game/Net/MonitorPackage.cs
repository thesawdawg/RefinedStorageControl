using System.IO;
using RefinedStorageControl.Supply;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    /// <summary>What one player sees on one monitor. The host sends it when it changes and the player is near.</summary>
    [Preserve]
    public class NetPackageRscMonitor : NetPackage
    {
        private Vector3i _pos;
        private byte[] _body;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscMonitor Setup(Vector3i pos, byte[] body)
        {
            _pos = pos;
            _body = body;
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _pos = StreamUtils.ReadVector3i(r);
            _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            StreamUtils.Write(bw, _pos);
            var w = (BinaryWriter)bw;
            w.Write(_body.Length); w.Write(_body);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                UI.MonitorFeed.Accept(_pos, MonitorReport.Read(_body));
        }
    }
}
