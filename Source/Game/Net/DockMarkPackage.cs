using System.IO;
using RefinedStorageControl.Logistics;
using RefinedStorageControl.Supply;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    /// <summary>The docks one player may use, for that player's map. The host sends the whole list after each change.</summary>
    [Preserve]
    public class NetPackageRscDockMarks : NetPackage
    {
        private byte[] _body;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscDockMarks Setup(byte[] body)
        {
            _body = body;
            return this;
        }

        public override void read(PooledBinaryReader r) => _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            var w = (BinaryWriter)bw;
            w.Write(_body.Length); w.Write(_body);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                UI.DockWaypoints.Accept(DockMarks.Read(_body));
        }
    }
}
