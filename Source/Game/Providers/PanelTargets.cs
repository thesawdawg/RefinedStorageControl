using System;
using System.Collections.Generic;
using System.Linq;
using Audio;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>Something that a Power Panel can turn on and off. Host only.</summary>
    internal abstract class PanelTarget
    {
        protected static PanelBoard Board => PanelFile.Board;

        /// <summary>Where it stands.</summary>
        public abstract Vector3i Position { get; }
        /// <summary>The internal name of its block.</summary>
        public abstract string Block { get; }
        public abstract PanelKind Kind { get; }
        public abstract bool On { get; }

        /// <summary>Its position as the saved groups know it.</summary>
        public long Key => PositionKey.Pack(Position.x, Position.y, Position.z);

        /// <summary>Turns it on or off.</summary>
        /// <param name="on">Whether it should be on.</param>
        /// <param name="panel">The panel that does it.</param>
        /// <exception cref="InvalidOperationException">It cannot be done, with the reason for the player.</exception>
        public abstract void Set(bool on, long panel);

        /// <summary>Returns what the window shows.</summary>
        public virtual PanelDevice Describe() => new PanelDevice
        {
            Id = Key, Block = Block, Kind = Kind, On = On, Group = Board.GroupOf(Key)?.Id ?? 0, X = Position.x, Y = Position.y, Z = Position.z
        };
    }

    /// <summary>
    /// A block on the wires of a power source. Sources, switches and lights have a switch of their own in the game. Everything else
    /// is held off: it gets no power, while the blocks behind it still do.
    /// </summary>
    internal sealed class PoweredTarget : PanelTarget
    {
        private readonly PowerItem _item;
        private readonly TrapState _state;

        private PoweredTarget(PowerItem item, TrapState state, PanelKind kind)
        {
            _item = item;
            _state = state;
            Kind = kind;
        }

        public override Vector3i Position => _item.Position;
        public override string Block => NameOf(_item);
        public override PanelKind Kind { get; }
        public override bool On =>
            _item is PowerSource source ? source.IsOn : _item is PowerTrigger trigger ? trigger.IsTriggered
            : _item is PowerConsumerToggle toggle ? toggle.IsToggled : !PowerSwitchboard.IsHeldOff(_item);

        /// <summary>Returns what can be switched on the wires of some alerters.</summary>
        /// <param name="alerters">Positions, which may include other blocks.</param>
        public static IEnumerable<PanelTarget> Of(IEnumerable<Vector3i> alerters) =>
            TrapWatch.Wired(alerters).Select(w => (w.Item, w.State, Kind: KindOf(w.Item))).Where(w => w.Kind.HasValue)
                .Select(w => new PoweredTarget(w.Item, w.State, w.Kind.Value));

        /// <summary>Returns the internal name of a powered block.</summary>
        public static string NameOf(PowerItem item) => global::Block.list[item.BlockID].GetBlockName();

        // Null for what only passes power on, for sensors and timers, which set themselves, and for the storage network's own blocks.
        private static PanelKind? KindOf(PowerItem item)
        {
            var block = global::Block.list[item.BlockID];
            if (item is PowerSource)
                return PanelKind.Source;
            if (item is PowerTrigger trigger)
                return block is BlockSwitch && trigger.TriggerType == PowerTrigger.TriggerTypes.Switch ? PanelKind.Switch : (PanelKind?)null;
            if (block.GetType() == typeof(BlockPowered) || RscBlocks.TryGetRole(block, out _, out _))
                return null;
            return item is PowerConsumerToggle || block is BlockPoweredLight ? PanelKind.Light
                : TrapWatch.IsTrap(item) ? PanelKind.Trap
                : block is BlockPoweredDoor ? PanelKind.Door : PanelKind.Other;
        }

        public override PanelDevice Describe()
        {
            var device = base.Describe();
            device.State = _state;
            return device;
        }

        public override void Set(bool on, long panel)
        {
            if (On == on)
                return;
            if (_item is PowerSource source)
            {
                if (on && source.SlotCount == 0)
                    throw new InvalidOperationException("A power source has nothing in its slots.");
                source.IsOn = on;
            }
            else if (_item is PowerTrigger trigger)
            {
                trigger.IsTriggered = on;
                if (GameManager.Instance.World.GetChunkFromWorldPos(Position) == null)
                    Board.Await(Key, on);
                else
                    SetLever(Position, on);
            }
            else if (_item is PowerConsumerToggle toggle)
            {
                if (_item.TileEntity is TileEntityPoweredBlock light)
                    light.IsToggled = on;
                else
                    toggle.IsToggled = on;
            }
            else
            {
                if (on)
                    Board.Release(Key, PanelHold.NoPower);
                else
                    Board.Hold(Key, PanelHold.NoPower, Block, panel);
                _item.SendHasLocalChangesToRoot();
            }
            _item.TileEntity?.SetModified();
        }

        /// <summary>
        /// Moves the lever of a switch block. The game takes the state of a switch from the block whenever its area loads, so the
        /// block has to agree.
        /// </summary>
        public static void SetLever(Vector3i pos, bool on)
        {
            const int LeverBit = 2;
            var world = GameManager.Instance.World;
            var value = world.GetBlock(pos);
            if (!(value.Block is BlockSwitch) || BlockSwitch.IsSwitchOn(value.meta) == on)
                return;
            value.meta = (byte)((value.meta & ~LeverBit) | (on ? LeverBit : 0));
            world.SetBlockRPC(pos, value);
            Manager.BroadcastPlay(pos.ToVector3(), on ? "switch_up" : "switch_down");
        }
    }

    /// <summary>A station with a fire beside an interface, such as a forge. It is on while it burns.</summary>
    internal sealed class StationTarget : PanelTarget
    {
        private readonly Station _station;

        private StationTarget(Station station)
        {
            _station = station;
            Fire = new StationFire(station);
        }

        public StationFire Fire { get; }
        public override Vector3i Position => _station.Position;
        public override string Block => _station.BlockName;
        public override PanelKind Kind => PanelKind.Machine;
        public override bool On => Fire.Burns;

        /// <summary>Returns the stations beside some interfaces, as far as their area is loaded.</summary>
        public static IEnumerable<PanelTarget> Of(IEnumerable<Vector3i> interfaces) =>
            Station.Around(GameManager.Instance.World, interfaces, anyKind: true).Where(s => s.station.UsesFuel).Select(s => new StationTarget(s.station));

        /// <summary>Returns the station at a position, or null.</summary>
        public static StationTarget At(Vector3i pos) =>
            Station.TryResolve(GameManager.Instance.World, pos, out var station, anyKind: true) && station.UsesFuel && station.Position == pos
                ? new StationTarget(station) : null;

        public override void Set(bool on, long panel) => Fire.Set(on, panel);

        public override PanelDevice Describe()
        {
            var device = base.Describe();
            var reading = MachineBoard.Read(_station);
            device.Fire = new PanelFire { State = reading.State, Item = reading.Item, Count = reading.Count, Fuel = (int)Math.Min(MachineBoard.FuelLeft(_station), int.MaxValue / 2),
                CanSmelt = Fire.CanSmelt, Smelts = Fire.DoesSmelt, AutoOff = Fire.AutoOff };
            return device;
        }
    }
}
