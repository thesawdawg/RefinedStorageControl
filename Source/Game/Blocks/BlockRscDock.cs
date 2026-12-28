using System.Collections.Generic;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Topology;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    // The drone dock (XML: Class="RefinedStorageControl.Game.Blocks.RscDock, RefinedStorageControl").
    // Its cargo lives in logistics.dat, not in the block, so removing the block never deletes cargo.
    [Preserve]
    public class BlockRscDock : BlockRscNode
    {
        private const string DockCommand = "rsc_open";
        private static readonly Vector3 Deck = new Vector3(0, 0.4f, 0);

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
            BlockIdentity.Docks.Placed(chunk, pos, value);
            DockService.OnPlaced(pos, addedBy);
        }

        public override void OnBlockRemoved(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value)
        {
            BlockIdentity.Docks.Removed(chunk, pos, value);
            base.OnBlockRemoved(world, chunk, pos, value);
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            Show(data?.transform, value, animate: false);
        }

        public override void OnBlockValueChanged(WorldBase world, Chunk chunk, Vector3i pos, BlockValue oldValue, BlockValue value)
        {
            base.OnBlockValueChanged(world, chunk, pos, oldValue, value);
            Show(chunk?.GetBlockEntity(pos)?.transform, value, animate: true);
        }

        private static void Show(Transform root, BlockValue value, bool animate)
        {
            var look = (DockService.Look)value.meta2;
            bool visitor = (look & DockService.Look.Visitor) != 0;
            DockCourier.Show(root, Deck, visitor || (look & DockService.Look.CourierAway) == 0, visitor, animate);
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            var list = new List<BlockActivationCommand> { new BlockActivationCommand(DockCommand, "tool", true) };
            list.AddRange(base.GetBlockActivationCommands(world, value, pos, focusing));
            return list.ToArray();
        }

        public override string GetActivationText(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing) =>
            focusing is EntityPlayerLocal player
                ? string.Format(Localization.Get("rscPromptDock"), player.playerInput.Activate.GetBindingXuiMarkupString()
                    + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString(), GetLocalizedBlockName())
                : base.GetActivationText(world, value, pos, focusing);

        public override bool OnBlockActivated(string command, WorldBase world, Vector3i pos, BlockValue value, EntityPlayerLocal player)
        {
            if (command != DockCommand)
                return base.OnBlockActivated(command, world, pos, value, player);
            UI.XUiC_RscDock.Open(player, pos);
            return true;
        }

        // DRONE-11. Clients only know the synced flag, up to a second old. If a stale one lets a pickup
        // through, the cargo is still safe: it waits for recovery at another dock.
        public override bool takeItemWithTimerCanTake(Vector3i pos, EntityAlive player)
        {
            var store = LogisticsFile.Store;
            bool busy = store != null ? !store.IsIdle(BlockIdentity.Docks.Peek(pos))
                : (GameManager.Instance.World.GetBlock(pos).meta2 & (int)DockService.Look.Busy) != 0;
            if (!busy)
                return base.takeItemWithTimerCanTake(pos, player);
            if (player is EntityPlayerLocal local)
                GameManager.ShowTooltip(local, Localization.Get("rscDockNotEmpty"), string.Empty, "ui_denied");
            return false;
        }
    }
}
