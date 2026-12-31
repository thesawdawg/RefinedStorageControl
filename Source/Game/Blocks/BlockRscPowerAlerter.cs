using System.Collections.Generic;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>
    /// Watches the generators, battery banks and solar banks that it touches (XML:
    /// Class="RefinedStorageControl.Game.Blocks.RscPowerAlerter, RefinedStorageControl"). Its own lamp works without a network; wired
    /// to one, the monitors show the sources and warn. When it warns is kept in the block's meta and meta2 bits, which the
    /// game saves and sends to all players.
    /// </summary>
    [Preserve]
    public class BlockRscPowerAlerter : BlockRscNode
    {
        private const string SettingsCommand = "rsc_power_settings";

        /// <summary>Returns when an alerter warns.</summary>
        internal static PowerLimits LimitsOf(BlockValue value) => new PowerLimits(value.meta, value.meta2);

        /// <summary>Changes when an alerter warns, for all players.</summary>
        internal static void SetLimits(Vector3i pos, PowerLimits limits)
        {
            var world = GameManager.Instance.World;
            var value = world.GetBlock(pos);
            if (!(value.Block is BlockRscPowerAlerter) || LimitsOf(value).Equals(limits))
                return;
            value.meta = limits.PercentBits;
            value.meta2 = limits.TimeBits;
            world.SetBlockRPC(pos, value);
        }

        /// <summary>Whether a player may change an alerter: whoever may build there, as for a camera.</summary>
        internal static bool MayChange(Vector3i pos) =>
            GameManager.Instance.World.CanPlaceBlockAt(pos, GameManager.Instance.GetPersistentLocalPlayer());

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
            PowerWatch.Track(pos);
        }

        public override void OnBlockLoaded(WorldBase world, Vector3i pos, BlockValue value)
        {
            base.OnBlockLoaded(world, pos, value);
            PowerWatch.Track(pos);
        }

        public override void OnBlockUnloaded(WorldBase world, Vector3i pos, BlockValue value)
        {
            PowerWatch.Unload(pos);
            base.OnBlockUnloaded(world, pos, value);
        }

        public override void OnBlockRemoved(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value)
        {
            PowerWatch.Remove(pos);
            base.OnBlockRemoved(world, chunk, pos, value);
        }

        public override void OnBlockValueChanged(WorldBase world, Chunk chunk, Vector3i pos, BlockValue oldValue, BlockValue value)
        {
            base.OnBlockValueChanged(world, chunk, pos, oldValue, value);
            PowerWatch.Hurry();
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            UI.PowerLamp.Show(data?.transform, pos);
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            var list = new List<BlockActivationCommand> { new BlockActivationCommand(SettingsCommand, "tool", true) };
            list.AddRange(base.GetBlockActivationCommands(world, value, pos, focusing));
            return list.ToArray();
        }

        public override string GetActivationText(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            if (!(focusing is EntityPlayerLocal player))
                return base.GetActivationText(world, value, pos, focusing);
            string key = player.playerInput.Activate.GetBindingXuiMarkupString() + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString();
            var readings = UI.PowerFeed.Get(pos);
            // The one that needs attention first; the window lists all.
            string state = readings == null ? "" : readings.Length == 0 ? Localization.Get("rscPowerNone") : UI.PowerText.Line(readings[0]);
            return string.Format(Localization.Get("rscPromptPower"), key, GetLocalizedBlockName(), state);
        }

        public override bool OnBlockActivated(string command, WorldBase world, Vector3i pos, BlockValue value, EntityPlayerLocal player)
        {
            if (command != SettingsCommand)
                return base.OnBlockActivated(command, world, pos, value, player);
            UI.XUiC_RscPower.Open(player, pos);
            return true;
        }
    }
}
