using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>
    /// A surveillance camera (XML: Class="RefinedStorageControl.Game.Blocks.RscCamera, RefinedStorageControl"). The
    /// monitors of its network can show its picture. The game saves and sends where it is aimed, as for a motion sensor.
    /// </summary>
    [Preserve]
    public class BlockRscCamera : BlockRscNode
    {
        private const string AimCommand = "rsc_aim";

        // Before the game looks at the model: it notes then which parts to hide when they are out of sight.
        public override void OnBlockEntityTransformBeforeActivated(WorldBase world, Vector3i pos, BlockValue value, BlockEntityData data)
        {
            UI.CameraHead.Show(data?.transform, pos);
            base.OnBlockEntityTransformBeforeActivated(world, pos, value, data);
        }

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing)
        {
            // Whoever may build here may aim it, as with the game's own sensor.
            bool allowed = world.CanPlaceBlockAt(pos, world.GetGameManager().GetPersistentLocalPlayer());
            var list = new List<BlockActivationCommand> { new BlockActivationCommand(AimCommand, "tool", allowed) };
            list.AddRange(base.GetBlockActivationCommands(world, value, pos, focusing));
            return list.ToArray();
        }

        public override string GetActivationText(WorldBase world, BlockValue value, Vector3i pos, EntityAlive focusing) =>
            focusing is EntityPlayerLocal player
                ? string.Format(Localization.Get("rscPromptCamera"), player.playerInput.Activate.GetBindingXuiMarkupString()
                    + player.playerInput.PermanentActions.Activate.GetBindingXuiMarkupString(), GetLocalizedBlockName())
                : base.GetActivationText(world, value, pos, focusing);

        public override bool OnBlockActivated(string command, WorldBase world, Vector3i pos, BlockValue value, EntityPlayerLocal player)
        {
            if (command != AimCommand)
                return base.OnBlockActivated(command, world, pos, value, player);
            if (!(world.GetTileEntity(pos) is TileEntityPowered entity))
                return false;
            if (!entity.IsPowered)
            {
                GameManager.ShowTooltip(player, Localization.Get("rscCameraNoNetwork"), string.Empty, "ui_denied");
                return true;
            }
            player.AimingGun = false;
            // The game's window for aiming a motion sensor. It opens the window named here when it closes; there is none.
            XUiC_CameraWindow.lastWindowGroup = string.Empty;
            var windows = LocalPlayerUI.GetUIForPlayer(player).windowManager;
            ((XUiC_PowerCameraWindowGroup)windows.GetWindow<XUiWindowGroup>(XUiC_PowerCameraWindowGroup.ID).Controller).TileEntity = entity;
            windows.Open(XUiC_PowerCameraWindowGroup.ID, true);
            return true;
        }
    }

    /// <summary>
    /// The game copies a block's own model for the preview before placing and for the player's hand. The camera's is empty,
    /// because the look comes from the game's sensor, so those copies get it here.
    /// </summary>
    [HarmonyPatch(typeof(BlockShapeModelEntity), nameof(BlockShapeModelEntity.CloneModel))]
    internal static class CameraCopyPatch
    {
        private static void Postfix(BlockValue _blockValue, Transform __result)
        {
            if (_blockValue.Block is BlockRscCamera)
                UI.CameraHead.Dress(__result);
        }
    }
}
