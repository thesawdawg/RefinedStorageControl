using System.Collections.Generic;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Game.Topology;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    // The Beacon-Pad (XML: Class="RefinedStorageControl.Game.Blocks.RscBeacon, RefinedStorageControl"):
    // one of the game's own lockable storage boxes, plus the call window, a landing drone and a pickup that
    // does not need a land claim. It needs no power and is never part of a storage network.
    [Preserve]
    public class BlockRscBeacon : BlockCompositeTileEntity
    {
        private const string CallCommand = "rsc_call", TakeCommand = "rsc_take", BoxCommand = "TEFeatureStorage:Search";
        private const float TakeSeconds = 2;

        public override void OnBlockAdded(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value, PlatformUserIdentifierAbs addedBy)
        {
            base.OnBlockAdded(world, chunk, pos, value, addedBy);
            BlockIdentity.Beacons.Placed(chunk, pos, value);
            // Pads stand in the open, so they start locked. The owner can unlock one or give out its code.
            if (ConnectionManager.Instance.IsServer && addedBy != null)
                Box(world, pos)?.GetFeature<TEFeatureLockable>()?.SetLocked(true);
        }

        public override void OnBlockRemoved(WorldBase world, Chunk chunk, Vector3i pos, BlockValue value)
        {
            BlockIdentity.Beacons.Removed(chunk, pos, value);
            base.OnBlockRemoved(world, chunk, pos, value);
        }

        public override void OnBlockEntityTransformBeforeActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformBeforeActivated(world, pos, value, data);
            BlockRscNode.TagModel(data?.transform);
        }

        public override void OnBlockEntityTransformAfterActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            base.OnBlockEntityTransformAfterActivated(world, pos, value, data);
            Show(data?.transform, value, animate: false);
        }

        public override void OnBlockValueChanged(WorldBase world, Chunk chunk, Vector3i pos, BlockValue oldValue, BlockValue value)
        {
            base.OnBlockValueChanged(world, chunk, pos, oldValue, value);
            if (oldValue.meta2 != value.meta2)
                Show(chunk?.GetBlockEntity(pos)?.transform, value, animate: true);
        }

        private static void Show(Transform root, BlockValue value, bool animate)
        {
            var stand = root == null ? null : root.Find("DroneStand"); // set in the model, clear of the open lid
            DockCourier.Show(root, stand == null ? Vector3.zero : stand.localPosition, Has(value, DockService.Look.Visitor), visitor: !animate, animate);
        }

        // The first command is the one a short press runs: the box while a drone is here, otherwise the call window.
        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            var list = new List<BlockActivationCommand>();
            var call = new BlockActivationCommand(CallCommand, "tool", true);
            if (!Has(value, DockService.Look.Visitor))
                list.Add(call);
            list.AddRange(base.GetBlockActivationCommands(world, value, pos, focusing));
            if (Has(value, DockService.Look.Visitor))
                list.Add(call);
            list.Add(new BlockActivationCommand(TakeCommand, "hand", Box(world, pos)?.LocalPlayerIsOwner == true));
            return list.ToArray();
        }

        public override string GetActivationText(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing) =>
            focusing is EntityPlayerLocal player && !Has(value, DockService.Look.Visitor)
                ? string.Format(Localization.Get("rscPromptDock"), player.playerInput.Activate.GetBindingXuiMarkupString()
                    + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString(), GetLocalizedBlockName())
                : base.GetActivationText(world, value, pos, focusing);

        public override bool OnBlockActivated(string command, WorldBase world, Vector3i pos, BlockValue value, EntityPlayerLocal player)
        {
            if (command == CallCommand)
            {
                UI.XUiC_RscBeacon.Open(player, pos);
                return true;
            }
            if (command != TakeCommand)
                return base.OnBlockActivated(command, world, pos, value, player);
            TakeItemWithTimer(pos, value, player, TakeSeconds, MayTake);
            return true;
        }

        /// <summary>Opens the pad's box, as the game's own Search command does.</summary>
        internal static void OpenBox(EntityPlayerLocal player, Vector3i pos) => Activate(BoxCommand, player, pos);

        /// <summary>Picks the pad up, as its own command does.</summary>
        internal static void PickUp(EntityPlayerLocal player, Vector3i pos) => Activate(TakeCommand, player, pos);

        private static void Activate(string command, EntityPlayerLocal player, Vector3i pos)
        {
            var value = player.world.GetBlock(pos);
            if (value.Block is BlockRscBeacon pad)
                pad.OnBlockActivated(command, player.world, pos, value, player);
        }

        private static bool MayTake(Vector3i pos, EntityPlayerLocal player)
        {
            var world = GameManager.Instance.World;
            var te = Box(world, pos);
            string problem = te?.LocalPlayerIsOwner != true ? "rscBeaconNotOwner"
                : te.GetFeature<TEFeatureStorage>()?.IsEmpty() != true ? "rscBeaconNotEmpty"
                : Has(world.GetBlock(pos), DockService.Look.Busy) ? "rscBeaconBusy" : null;
            if (problem != null)
                GameManager.ShowTooltip(player, Localization.Get(problem), string.Empty, "ui_denied");
            return problem == null;
        }

        private static bool Has(BlockValue value, DockService.Look look) => ((DockService.Look)value.meta2 & look) != 0;

        private static TileEntityComposite Box(WorldBase world, Vector3i pos) => world.GetTileEntity(pos) as TileEntityComposite;
    }
}
