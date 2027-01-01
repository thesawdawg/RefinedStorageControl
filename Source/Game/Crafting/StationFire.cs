using System;
using System.Collections.Generic;
using System.Linq;
using Audio;
using HarmonyLib;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Crafting
{
    /// <summary>
    /// The fire and the smelting of a station, as a Power Panel controls them. Host only, except for <see cref="Smelts(BlockValue)"/>.
    /// The game has no switch for smelting. While a player has a forge open, that player's game does the melting, so the pause is
    /// kept in the block itself: the game saves it there and sends it to everybody.
    /// </summary>
    internal sealed class StationFire
    {
        /// <summary>The bit in a station's "meta2" that stops its smelting. The game does not use meta2 of stations.</summary>
        private const byte PauseBit = 1;

        private readonly Station _station;

        /// <summary>Creates the controls of a station.</summary>
        /// <param name="station">One that burns fuel.</param>
        public StationFire(Station station) => _station = station;

        private static PanelBoard Board => PanelFile.Board;
        private TileEntityWorkstation Te => _station.Te;
        private long Key => _station.SortKey;

        public bool Burns => Te.IsBurning;
        /// <summary>Whether it can melt raw material.</summary>
        public bool CanSmelt => _station.DrawsFromStation;
        /// <summary>Whether it melts raw material while it burns.</summary>
        public bool DoesSmelt => CanSmelt && Smelts(GameManager.Instance.World.GetBlock(_station.Position));
        /// <summary>Whether the fire goes out once there is nothing left to do.</summary>
        public bool AutoOff => Board.Holds(Key, PanelHold.AutoOff);
        /// <summary>Whether a player put the fire out from a panel and nobody has lit it since.</summary>
        public bool WasPutOut => !Burns && Board.Holds(Key, PanelHold.FireOut);

        /// <summary>Whether a station melts raw material while it burns.</summary>
        /// <param name="block">The station's block.</param>
        public static bool Smelts(BlockValue block) => (block.meta2 & PauseBit) == 0;

        /// <summary>Lights the fire or puts it out.</summary>
        /// <param name="on">Whether it should burn.</param>
        /// <param name="panel">The panel that does it.</param>
        /// <exception cref="InvalidOperationException">It is open, has no fuel, stands in water or would go out again at once.</exception>
        public void Set(bool on, long panel)
        {
            if (on == Burns)
                return;
            // That player's game sends the whole station when it is closed, with the old fire.
            if (_station.InUse)
                throw new InvalidOperationException(_station.Label + " is open. Try again when it is closed.");
            if (on && !_station.HasFuel)
                throw new InvalidOperationException(_station.Label + " has no fuel.");
            if (on && Te.IsByWater(GameManager.Instance.World, _station.Position))
                throw new InvalidOperationException(_station.Label + " cannot burn beside water.");
            if (on && AutoOff && !HasWork)
                throw new InvalidOperationException(_station.Label + " has nothing to do, so Auto-off would put it out at once.");
            Switch(on);
            if (!on)
                Board.Hold(Key, PanelHold.FireOut, _station.BlockName, panel);
        }

        private void Switch(bool on)
        {
            Te.ResetTickTime(); // or the time without a fire would count as burnt
            Te.IsBurning = on;
            Te.SetModified();
            Manager.BroadcastPlay(_station.Position.ToVector3(), on ? "forge_burn_fuel" : "forge_fire_die");
        }

        /// <summary>Lets raw material melt, or leaves it as it is.</summary>
        /// <param name="on">Whether to melt it.</param>
        /// <param name="panel">The panel that does it.</param>
        /// <exception cref="InvalidOperationException">It cannot melt anything.</exception>
        public void SetSmelting(bool on, long panel)
        {
            if (!CanSmelt)
                throw new InvalidOperationException(_station.Label + " does not smelt.");
            if (on)
                Board.Release(Key, PanelHold.NoSmelting);
            else
                Board.Hold(Key, PanelHold.NoSmelting, _station.BlockName, panel);
            var world = GameManager.Instance.World;
            var value = world.GetBlock(_station.Position);
            if (Smelts(value) == on)
                return;
            value.meta2 = (byte)(on ? value.meta2 & ~PauseBit : value.meta2 | PauseBit);
            world.SetBlockRPC(_station.Position, value);
        }

        /// <summary>Chooses whether the fire goes out by itself.</summary>
        /// <param name="on">Whether it does.</param>
        /// <param name="panel">The panel that does it.</param>
        public void SetAutoOff(bool on, long panel)
        {
            if (on)
                Board.Hold(Key, PanelHold.AutoOff, _station.BlockName, panel);
            else
                Board.Release(Key, PanelHold.AutoOff);
        }

        /// <summary>Puts the fire out if it should go out by itself, and forgets that it was put out once it burns again.</summary>
        public void Tick()
        {
            if (!Burns)
                return;
            Board.Release(Key, PanelHold.FireOut);
            if (AutoOff && !_station.InUse && !HasWork)
                Switch(false);
        }

        // An order that finds no room in the output is still work: the monitors warn about it.
        private bool HasWork => Te.Queue.Any(q => q?.Recipe != null && q.Multiplier > 0)
            || DoesSmelt && !XUiM_Recipes.DisableSmelter && Te.Input.Take(Te.InputSlotCount).Any(CanMelt);

        // Material of which the forge holds the most it can stays as it is, however long the fire burns.
        private bool CanMelt(ItemStack stack)
        {
            if (stack == null || stack.IsEmpty())
                return false;
            var item = ItemClass.GetForId(stack.itemValue.type);
            string kind = item?.MadeOfMaterial?.ForgeCategory;
            int slot = kind == null ? -1 : Array.FindIndex(Te.MaterialNames, n => kind.EqualsCaseInsensitive(n));
            var melted = slot < 0 ? null : ItemClass.GetItemClass("unit_" + Te.MaterialNames[slot]);
            return melted != null && (Te.Input[Te.InputSlotCount + slot]?.count ?? 0) + item.GetWeight() <= melted.MaxCount;
        }
    }

    /// <summary>Leaves raw material as it is while smelting is off. Runs wherever the game melts it, also for a player who has the forge open.</summary>
    [HarmonyPatch(typeof(TileEntityWorkstation), nameof(TileEntityWorkstation.HandleMaterialInput))]
    internal static class SmeltingPausePatch
    {
        private static bool Prefix(TileEntityWorkstation __instance) =>
            !__instance.isModuleUsed[4] || StationFire.Smelts(GameManager.Instance.World.GetBlock(__instance.ToWorldPos()));
    }

    /// <summary>Tells a player who opens a forge why its material does not melt, in the heading of that part of the window.</summary>
    [HarmonyPatch(typeof(XUiC_WorkstationMaterialInputWindow), nameof(XUiC_WorkstationMaterialInputWindow.OnOpen))]
    internal static class SmeltingPauseNotice
    {
        private static readonly Color Warning = new Color32(255, 90, 72, 255);
        // The window is used for every forge, so the heading has to get its own text and color back.
        private static XUiV_Label _heading;
        private static string _text;
        private static Color _color;

        private static void Postfix(XUiC_WorkstationMaterialInputWindow __instance)
        {
            var te = __instance.inputGrid?.WorkstationData?.TileEntity;
            if (te == null)
                return;
            bool off = !StationFire.Smelts(GameManager.Instance.World.GetBlock(te.ToWorldPos()));
            var heading = Labels(__instance).FirstOrDefault(l => l == _heading || l.Text == Localization.Get("xuiSmelting"));
            if (heading != null)
            {
                if (heading != _heading)
                    (_heading, _text, _color) = (heading, heading.Text, heading.Color);
                heading.Text = off ? Localization.Get("rscPanelSmeltingOff") : _text;
                heading.Color = off ? Warning : _color;
            }
            if (off)
                GameManager.ShowTooltip(__instance.xui.playerUI.entityPlayer, Localization.Get("rscPanelSmeltingIsOff"));
        }

        private static IEnumerable<XUiV_Label> Labels(XUiController part) =>
            part.Children.SelectMany(Labels).Concat(part.ViewComponent is XUiV_Label label ? new[] { label } : new XUiV_Label[0]);
    }
}
