using System;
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
        /// <summary>Command of a controller that replaces the conduits with wires.</summary>
        public const string ConvertCommand = "rsc_convertWires";
        private const int ConvertAction = -2;

        /// <summary>Runs a conduit command for the local player, on the host or by asking the host.</summary>
        /// <param name="player">The local player.</param>
        /// <param name="pos">Block that was used.</param>
        /// <param name="command">Name of the block command.</param>
        /// <param name="expected">Conduit faces the player saw.</param>
        public static void Request(EntityPlayerLocal player, Vector3i pos, string command, byte expected)
        {
            int action = command == ConvertCommand ? ConvertAction :
                int.TryParse(command.Substring("rsc_face".Length), out int f) ? f : -99;
            if (!ConnectionManager.Instance.IsServer)
            {
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscConduit>()
                    .Setup(pos, action, expected));
                return;
            }
            var user = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
            if (action == ConvertAction)
                Convert(player, user, pos);
            else
                GameManager.ShowTooltip(player, Act(player, user, pos, action, expected), string.Empty, "");
        }

        // The switch cannot be undone, so the host reads what it will do and confirms it in a window. A tip at the
        // bottom of the screen is too short-lived for that.
        private static void Convert(EntityPlayerLocal player, PlatformUserIdentifierAbs user, Vector3i pos)
        {
            string text = Refusal(player, user, pos, out var kind, out _), title = Localization.Get("rscWireSwitchTitle");
            bool possible = text == null && kind == NodeKind.Controller;
            if (possible)
                text = WireConversion.Preview(pos, out possible);
            var xui = LocalPlayerUI.GetUIForPlayer(player).xui;
            if (!possible)
            {
                XUiC_MessageBoxWindowGroup.ShowOk(xui, title, text ?? HostOnly, _openMainMenuOnClose: false);
                return;
            }
            XUiC_MessageBoxWindowGroup.ShowConfirmCancel(xui, title, text + "\n\n" + Localization.Get("rscWireSwitchBackup"),
                _onConfirm: () => XUiC_MessageBoxWindowGroup.ShowOk(xui, title,
                    Refusal(player, user, pos, out _, out _) ?? WireConversion.Apply(pos), _openMainMenuOnClose: false),
                _openMainMenuOnClose: false);
        }

        private const string HostOnly = "Only the host can do this, at a storage controller";

        private static string Refusal(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, out NodeKind kind, out BlockValue value)
        {
            kind = default;
            value = default;
            var world = GameManager.Instance.World;
            if (player == null || user == null || world == null || Vector3.Distance(player.position, pos.ToVector3() + Vector3.one * 0.5f) > 8)
                return "Too far from the storage device";
            value = world.GetBlock(pos);
            if (!RscBlocks.TryGetRole(value.Block, out kind, out _)) return "The storage device is gone";
            if (!ConnectionMode.Ready) return "World connection mode is not ready";
            var profile = GameManager.Instance.persistentPlayers.GetPlayerData(user);
            if (profile == null) return "Player permissions are not available";
            return world.CanPlaceBlockAt(pos, profile) ? null : "You cannot modify this claimed block";
        }

        public static string Act(EntityPlayer player, PlatformUserIdentifierAbs user, Vector3i pos, int action, byte expected)
        {
            string refusal = Refusal(player, user, pos, out var kind, out var value);
            if (refusal != null) return refusal;
            if (action == ConvertAction) return HostOnly;
            if (kind != NodeKind.Conduit || action < 0 || action > 5 || !ConnectionMode.Conduits) return "This action requires a conduit world";
            if ((value.meta2and1 & 63) != expected) return "Conduit changed; inspect it and retry";
            value.meta2and1 = (byte)(expected ^ (1 << action));
            if ((value.meta2and1 & (1 << action)) == 0 && !ConduitTopology.CanApply(pos, value))
                return "Would join two storage controllers; leave this face capped";
            var world = GameManager.Instance.World;
            world.SetBlockRPC(pos, value);
            // SetBlockRPC is immediate on the server; native metadata persistence
            // and replication carry this mask without a separate client authority.
            ConduitTopology.Track(pos, world.GetBlock(pos));
            return ((value.meta2and1 & (1 << action)) == 0 ? "Opened " : "Capped ")
                + new[] { "east (+X)", "west (-X)", "up (+Y)", "down (-Y)", "north (+Z)", "south (-Z)" }[action];
        }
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
