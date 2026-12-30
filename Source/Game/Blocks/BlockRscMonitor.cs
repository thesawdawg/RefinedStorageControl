using System;
using System.Collections.Generic;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>
    /// A wall screen for its network (XML: Class="RefinedStorageControl.Game.Blocks.RscMonitor, RefinedStorageControl").
    /// It only displays. The page is kept in the block's meta2 bits, which the game saves and sends to all players.
    /// </summary>
    [Preserve]
    public class BlockRscMonitor : BlockRscNode
    {
        private const string NextCommand = "rsc_page_next", PageCommand = "rsc_page";
        private static readonly int Pages = Enum.GetValues(typeof(MonitorPage)).Length;

        /// <summary>Returns the page that a monitor shows.</summary>
        internal static MonitorPage PageOf(BlockValue value) => (MonitorPage)(value.meta2 % Pages);

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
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
            base.OnBlockRemoved(world, chunk, pos, value);
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            UI.MonitorScreen.Show(data?.transform, pos);
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            var list = new List<BlockActivationCommand> { new BlockActivationCommand(NextCommand, "hand", true) };
            for (int i = 0; i < Pages; i++)
                list.Add(new BlockActivationCommand(PageCommand + i, "tool", i != (int)PageOf(value)));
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
            if (command == NextCommand)
                page = ((int)PageOf(value) + 1) % Pages;
            else if (!command.StartsWith(PageCommand, StringComparison.Ordinal) || !int.TryParse(command.Substring(PageCommand.Length), out page))
                return base.OnBlockActivated(command, world, pos, value, player);
            value.meta2 = (byte)page;
            world.SetBlockRPC(pos, value);
            return true;
        }
    }
}
