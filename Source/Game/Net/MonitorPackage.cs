using System.IO;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Supply;
using RefinedStorageControl.View;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    /// <summary>What one player sees on one monitor. The host sends it when it changes and the player is near.</summary>
    [Preserve]
    public class NetPackageRscMonitor : NetPackage
    {
        private Vector3i _pos;
        private float _clock;
        private byte[] _body;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageRscMonitor Setup(Vector3i pos, byte[] body)
        {
            _pos = pos;
            _clock = Time.time; // apart from the report, so that time alone is no reason to send it again
            _body = body;
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _pos = StreamUtils.ReadVector3i(r);
            _clock = r.ReadSingle();
            _body = SupplyWire.Bytes(r, SupplyWire.Count(r, SupplyWire.MaxBytes));
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            StreamUtils.Write(bw, _pos);
            var w = (BinaryWriter)bw;
            w.Write(_clock); w.Write(_body.Length); w.Write(_body);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
                UI.MonitorFeed.Accept(_pos, MonitorReport.Read(_body), _clock);
        }
    }

    /// <summary>A player pins an item to a monitor or takes one away. One item at a time, so two players do not undo each other.</summary>
    [Preserve]
    public class NetPackageRscMonitorPin : NetPackage
    {
        private Vector3i _pos;
        private string _name;
        private bool _pinned;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscMonitorPin Setup(Vector3i pos, string name, bool pinned)
        {
            _pos = pos;
            _name = name;
            _pinned = pinned;
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _pos = StreamUtils.ReadVector3i(r);
            _name = SupplyWire.Text(r, MonitorSetup.MaxNameLength);
            _pinned = r.ReadBoolean();
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            StreamUtils.Write(bw, _pos);
            var w = (BinaryWriter)bw;
            w.Write(_name); w.Write(_pinned);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (ConnectionManager.Instance.IsServer && Sender != null && !Sender.disconnecting)
                MonitorService.Pin(world?.GetEntity(Sender.entityId) as EntityPlayer, _pos, _name, _pinned);
        }
    }

    /// <summary>A player chooses the camera that a monitor shows.</summary>
    [Preserve]
    public class NetPackageRscMonitorCamera : NetPackage
    {
        private Vector3i _pos;
        private long _camera;
        private bool _cycles;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageRscMonitorCamera Setup(Vector3i pos, long camera, bool cycles)
        {
            _pos = pos;
            _camera = camera;
            _cycles = cycles;
            return this;
        }

        public override void read(PooledBinaryReader r)
        {
            _pos = StreamUtils.ReadVector3i(r);
            _camera = r.ReadInt64();
            _cycles = r.ReadBoolean();
        }

        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw);
            StreamUtils.Write(bw, _pos);
            var w = (BinaryWriter)bw;
            w.Write(_camera); w.Write(_cycles);
        }

        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (ConnectionManager.Instance.IsServer && Sender != null && !Sender.disconnecting)
                MonitorService.ChooseCamera(world?.GetEntity(Sender.entityId) as EntityPlayer, _pos, _camera, _cycles);
        }
    }
}
