using System;
using System.IO;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Diagnostics;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscResumeReply : NetPackage
    {
        private static ConditionalWeakTable<ClientInfo, ResumeDispatchCache> Dispatches = new ConditionalWeakTable<ClientInfo, ResumeDispatchCache>();
        internal static void ResetDispatches() => Dispatches = new ConditionalWeakTable<ClientInfo, ResumeDispatchCache>();
        private Guid _token, _world, _epoch;
        private long _id;
        private string _operation;
        private byte[] _sourceDigest;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscResumeReply Setup(Guid token, Guid world, Guid epoch, long id, string operation, byte[] sourceDigest)
        { _token = token; _world = world; _epoch = epoch; _id = id; _operation = operation; _sourceDigest = sourceDigest; return this; }
        public override void read(PooledBinaryReader r)
        {
            _token = new Guid(r.ReadBytes(16)); _world = new Guid(r.ReadBytes(16)); _epoch = new Guid(r.ReadBytes(16)); _id = r.ReadInt64(); _operation = r.ReadString();
            _sourceDigest = r.ReadBytes(32);
            if (_token == Guid.Empty || _world == Guid.Empty || _epoch == Guid.Empty || _id <= 0 || !Diagnostics.LiveReplyCache.Supports(_operation) || _sourceDigest.Length != 32)
                throw new InvalidDataException("Invalid reply resume request.");
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_token.ToByteArray()); w.Write(_world.ToByteArray());
            w.Write(_epoch.ToByteArray()); w.Write(_id); w.Write(_operation); w.Write(_sourceDigest);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender?.InternalId == null || !(world?.GetEntity(Sender.entityId) is EntityPlayer)) return;
            var payload = Dispatches.GetValue(Sender, _ => new ResumeDispatchCache()).Resolve(_token, _world, _epoch, _id, _operation, _sourceDigest,
                () => LiveReplyRecovery.Claim(Sender, _world, _epoch, _id, _operation, _sourceDigest));
            Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscResumedReply>().Setup(_token, _world, _epoch, _id, payload));
        }
    }
    [Preserve]
    public class NetPackageRscResumedReply : NetPackage
    {
        private Guid _token, _world, _epoch;
        private long _id;
        private byte[] _payload;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscResumedReply Setup(Guid token, Guid world, Guid epoch, long id, byte[] payload)
        { _token = token; _world = world; _epoch = epoch; _id = id; _payload = payload ?? Array.Empty<byte>(); return this; }
        public override void read(PooledBinaryReader r)
        {
            _token = new Guid(r.ReadBytes(16)); _world = new Guid(r.ReadBytes(16)); _epoch = new Guid(r.ReadBytes(16)); _id = r.ReadInt64();
            int length = r.ReadInt32(); if (length < 0 || length > 16384) throw new InvalidDataException("Invalid reply resume payload.");
            _payload = r.ReadBytes(length); if (_payload.Length != length) throw new EndOfStreamException();
        }
        public override void write(PooledBinaryWriter bw)
        {
            base.write(bw); var w = (BinaryWriter)bw; w.Write(_token.ToByteArray()); w.Write(_world.ToByteArray()); w.Write(_epoch.ToByteArray());
            w.Write(_id); w.Write(_payload.Length); w.Write(_payload);
        }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer)
            { ClientSession.OnResumedReply(_token, _world, _epoch, _id, _payload); UI.XUiC_RscRecovery.RecoveryChanged(); }
        }
    }
}
