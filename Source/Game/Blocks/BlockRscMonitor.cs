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
        private const string NextCommand = "rsc_page_next", PageCommand = "rsc_page", PinsCommand = "rsc_pins", JoinCommand = "rsc_join",
            SplitCommand = "rsc_split";
        private static readonly int Pages = Enum.GetValues(typeof(MonitorPage)).Length;

        /// <summary>Returns the page that a monitor shows.</summary>
        internal static MonitorPage PageOf(BlockValue value) => (MonitorPage)(value.meta2 % Pages);

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
            ForgetPins(pos); // of a monitor that was here before and got lost without a removal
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
            ForgetPins(pos);
            base.OnBlockRemoved(world, chunk, pos, value);
        }

        private static void ForgetPins(Vector3i pos)
        {
            if (ConnectionManager.Instance.IsServer)
                Persistence.MonitorFile.Set(pos, new string[0]);
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            UI.MonitorScreen.Show(data?.transform, pos);
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            var group = MonitorWall.GroupOf(pos);
            int shown = (int)PageOf(world.GetBlock(group.Leader));
            var list = new List<BlockActivationCommand> { new BlockActivationCommand(NextCommand, "hand", true) };
            // The game's menu has room for 13 entries. With everything enabled, this list and the inherited one fill it.
            for (int i = 0; i < Pages; i++)
                list.Add(new BlockActivationCommand(PageCommand + i, "tool", i != shown));
            list.Add(new BlockActivationCommand(PinsCommand, "hand", true));
            list.Add(new BlockActivationCommand(JoinCommand, "tool", MonitorWall.HasNeighbour(pos)));
            list.Add(new BlockActivationCommand(SplitCommand, "tool", group.Joined));
            list.AddRange(base.GetBlockActivationCommands(world, value, pos, focusing));
            return list.ToArray();
        }

        // Short, because the game writes it across the very screen that the player is reading.
        public override string GetActivationText(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing) =>
            focusing is EntityPlayerLocal player
                ? string.Format(Localization.Get("rscPromptMonitor"), player.playerInput.Activate.GetBindingXuiMarkupString()
                    + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString())
                : base.GetActivationText(world, value, pos, focusing);

        public override bool OnBlockActivated(string command, WorldBase world, Vector3i pos, BlockValue value, EntityPlayerLocal player)
        {
            int page;
            if (command == PinsCommand)
            {
                UI.XUiC_RscPins.Open(player, pos);
                return true;
            }
            if (command == JoinCommand)
            {
                if (!MonitorWall.Join(pos))
                    GameManager.ShowTooltip(player, Localization.Get("rscMonitorCannotJoin"), string.Empty, "ui_denied");
                return true;
            }
            if (command == SplitCommand)
            {
                MonitorWall.Split(pos);
                return true;
            }
            if (command == NextCommand)
                page = ((int)PageOf(world.GetBlock(MonitorWall.GroupOf(pos).Leader)) + 1) % Pages;
            else if (!command.StartsWith(PageCommand, StringComparison.Ordinal) || !int.TryParse(command.Substring(PageCommand.Length), out page))
                return base.OnBlockActivated(command, world, pos, value, player);
            if (page < 0 || page >= Pages)
                return false;
            MonitorWall.Show(pos, (MonitorPage)page);
            return true;
        }
    }
}
