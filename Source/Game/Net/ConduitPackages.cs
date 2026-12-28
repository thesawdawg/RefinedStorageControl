using System;
using System.Collections.Generic;
using System.IO;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Topology;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Net
{
    [Preserve]
    public class NetPackageRscModeQuery : NetPackage
    {
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        public override void read(PooledBinaryReader reader) { }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (ConnectionManager.Instance.IsServer && Sender != null)
                Sender.SendPackage(NetPackageManager.GetPackage<NetPackageRscModeState>().Setup());
        }
    }

    [Preserve]
    public class NetPackageRscModeState : NetPackage
    {
        private bool _ready, _conduits;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;
        internal NetPackageRscModeState Setup()
        { _ready = ConnectionMode.Ready; _conduits = ConnectionMode.Conduits; return this; }
        public override void read(PooledBinaryReader r) { _ready = r.ReadBoolean(); _conduits = r.ReadBoolean(); }
        public override void write(PooledBinaryWriter bw)
        { base.write(bw); var w = (BinaryWriter)bw; w.Write(_ready); w.Write(_conduits); }
        public override void ProcessPackage(World world, GameManager callbacks) => ConnectionMode.AcceptServer(_ready, _conduits);
    }

    internal static class ConduitActions
    {
        private static readonly Dictionary<int, double> ConversionPreviews = new Dictionary<int, double>();

        public static void Request(EntityPlayerLocal player, Vector3i pos, string command, byte expected)
        {
            int action = command == "rsc_inspect" ? -1 : command == "rsc_previewConduits" ? -2 : command == "rsc_convertConduits" ? -3 :
                int.TryParse(command.Substring("rsc_face".Length), out int f) ? f : -99;
            if (ConnectionManager.Instance.IsServer)
            {
                var user = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
                string message = Act(player, user, pos, action, expected);
                GameManager.ShowTooltip(player, message, string.Empty, "");
            }
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscConduit>()
                    .Setup(pos, action, expected));
        }

        public static string Act(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, int action, byte expected)
        {
            var world = GameManager.Instance.World;
            if (player == null || user == null || world == null || Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * 0.5f) > 8)
                return "Too far from the storage device";
            var value = world.GetBlock(pos);
            if (!RscBlocks.TryGetRole(value.Block, out var kind, out _)) return "The storage device is gone";
            if (action == -1) return ConduitTopology.Describe(pos);
            if (!ConnectionMode.Ready) return "World connection mode is not ready";
            var profile = GameManager.Instance.persistentPlayers.GetPlayerData(user);
            if (profile == null) return "Player permissions are not available";
            if (!world.CanPlaceBlockAt(pos, profile))
                return "You cannot modify this claimed block";
            if (action == -2 || action == -3)
            {
                if (kind != NodeKind.Controller || !(player is EntityPlayerLocal)) return "Only the host at a controller can convert this world";
                if (ConnectionMode.Conduits) return "This world already uses conduits";
                string failure = ConversionCheck();
                if (failure != null) return failure;
                if (action == -2)
                {
                    ConversionPreviews[player.entityId] = Time.realtimeSinceStartupAsDouble + 30;
                    return "Conduit preflight passed. Back up this whole save first. Within 30 seconds choose Confirm conversion. All RSC data wires will be detached.";
                }
                if (!ConversionPreviews.TryGetValue(player.entityId, out double expiry) || expiry < Time.realtimeSinceStartupAsDouble)
                    return "Preview conversion first; confirm within 30 seconds after backing up the save";
                ConversionPreviews.Remove(player.entityId);
                if (!ConnectionMode.EnableConduits()) return "Connection mode could not be saved; conversion refused";
                Providers.TransferQueue.Reset();
                Providers.TransferService.Reset();
                ConduitTopology.RefreshPower();
                RscLog.Out("Host explicitly converted this world to storage conduits");
                return "World converted to conduits. Vanilla power inputs remain; reconnect data paths with conduit blocks.";
            }
            if (kind != NodeKind.Conduit || action < 0 || action > 5 || !ConnectionMode.Conduits) return "This action requires a conduit world";
            if ((value.meta2and1 & 63) != expected) return "Conduit changed; inspect it and retry";
            value.meta2and1 = (byte)(expected ^ (1 << action));
            if ((value.meta2and1 & (1 << action)) == 0 && !ConduitTopology.CanApply(pos, value))
                return "Would join two storage controllers; leave this face capped";
            world.SetBlockRPC(pos, value);
            // SetBlockRPC is immediate on the server; native metadata persistence
            // and replication carry this mask without a separate client authority.
            ConduitTopology.Track(pos, world.GetBlock(pos));
            return ((value.meta2and1 & (1 << action)) == 0 ? "Opened " : "Capped ")
                + new[] { "east (+X)", "west (-X)", "up (+Y)", "down (-Y)", "north (+Z)", "south (-Z)" }[action];
        }

        private static string ConversionCheck()
        {
            if (Crafting.CraftService.HasActiveWork) return "Finish all terminal jobs/countdowns before conversion";
            var graph = ConduitTopology.Snapshot();
            if (ConduitGraph.HasConflict(graph)) return "Conduit preflight found multiple controllers; separate their paths";
            var known = new HashSet<NodeId>();
            foreach (var part in ConduitTopology.Known)
            {
                known.Add(part.Id);
                if (part.Kind == NodeKind.Controller && !ConduitTopology.Complete(part.Id))
                    return "Load and connect every conduit path before conversion";
                if (part.Kind != NodeKind.Conduit && part.Kind != NodeKind.Dock && !graph.GetStatus(part.Id).Controller.HasValue)
                    return "A device has no conduit controller; connect all devices before conversion";
            }
            if (PowerManager.Instance == null) return "Native power manager is not ready";
            foreach (var item in PowerManager.Instance.PowerItemDictionary.Values)
                if (RscBlocks.TryGetRole(Block.list[item.BlockID], out _, out _) && !known.Contains(RscBlocks.ToNodeId(item.Position)))
                    return "An existing RSC device is not loaded; load every wired network before conversion";
            return null;
        }

        public static void Reset() => ConversionPreviews.Clear();
    }

    [Preserve]
    public class NetPackageRscConduit : NetPackage
    {
        private Vector3i _pos;
        private int _action;
        private byte _expected;
        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;
        internal NetPackageRscConduit Setup(Vector3i pos, int action, byte expected)
        { _pos = pos; _action = action; _expected = expected; return this; }
        public override void read(PooledBinaryReader r)
        { _pos = StreamUtils.ReadVector3i(r); _action = r.ReadInt32(); _expected = r.ReadByte(); }
        public override void write(PooledBinaryWriter bw)
        { base.write(bw); StreamUtils.Write(bw, _pos); var w = (BinaryWriter)bw; w.Write(_action); w.Write(_expected); }
        public override void ProcessPackage(World world, GameManager callbacks)
        {
            if (!ConnectionManager.Instance.IsServer || Sender == null || _expected > 63) return;
            if (!(world?.GetEntity(Sender.entityId) is EntityPlayer player)) return;
            string result = ConduitActions.Act(player, Sender.InternalId, _pos, _action, _expected);
            GameManager.ShowTooltipMP(player, result, "");
        }
    }
}
