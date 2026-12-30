using System;
using System.Collections.Generic;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>
    /// A wall screen for its network (XML: Class="RefinedStorageControl.Game.Blocks.RscMonitor, RefinedStorageControl").
    /// It only displays. The page is kept in the block's meta2 bits, which the game saves and sends to all players, and
    /// the meta bits tell which monitors make one large screen (see <see cref="MonitorWall"/>).
    /// </summary>
    [Preserve]
    public class BlockRscMonitor : BlockRscNode
    {
        private const string NextCommand = "rsc_page_next", SettingsCommand = "rsc_monitor_settings";
        private static readonly int Pages = Enum.GetValues(typeof(MonitorPage)).Length;

        /// <summary>Returns the page that a monitor shows.</summary>
        internal static MonitorPage PageOf(BlockValue value) => (MonitorPage)(value.meta2 % Pages);

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
            ForgetSetup(pos); // of a monitor that was here before and got lost without a removal
            MonitorService.Track(pos);
        }

        public override void OnBlockLoaded(WorldBase world, Vector3i pos, BlockValue value)
        {
            base.OnBlockLoaded(world, pos, value);
            MonitorService.Track(pos);
        }

        public override void OnBlockUnloaded(WorldBase world, Vector3i pos, BlockValue value)
        {
            MonitorService.Forget(pos);
            base.OnBlockUnloaded(world, pos, value);
        }

        public override void OnBlockRemoved(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value)
        {
            MonitorService.Forget(pos);
            ForgetSetup(pos);
            base.OnBlockRemoved(world, chunk, pos, value);
        }

        private static void ForgetSetup(Vector3i pos)
        {
            if (ConnectionManager.Instance.IsServer)
                Persistence.MonitorFile.Set(pos, MonitorSetup.Default);
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            UI.MonitorScreen.Show(data?.transform, pos);
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            var list = new List<BlockActivationCommand>
            {
                new BlockActivationCommand(NextCommand, "hand", true),
                new BlockActivationCommand(SettingsCommand, "tool", true),
            };
            list.AddRange(base.GetBlockActivationCommands(world, value, pos, focusing));
            return list.ToArray();
        }

        public override string GetActivationText(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            if (!(focusing is EntityPlayerLocal player))
                return base.GetActivationText(world, value, pos, focusing);
            string text = string.Format(Localization.Get("rscPromptMonitor"), player.playerInput.Activate.GetBindingXuiMarkupString()
                + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString());
            UI.MonitorPrompt.Lower(text);
            return text;
        }

        public override bool OnBlockActivated(string command, WorldBase world, Vector3i pos, BlockValue value, EntityPlayerLocal player)
        {
            if (command == SettingsCommand)
                UI.XUiC_RscMonitorSettings.Open(player, pos);
            else if (command == NextCommand)
                MonitorWall.Show(pos, (MonitorPage)(((int)MonitorWall.PageOf(pos) + 1) % Pages));
            else
                return base.OnBlockActivated(command, world, pos, value, player);
            return true;
        }
    }
}
