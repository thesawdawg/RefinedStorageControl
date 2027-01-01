using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Crafting
{
    /// <summary>A workstation or a collector beside an interface, as the Stations tab of a terminal manages it. Host only.</summary>
    internal sealed class Machine
    {
        private readonly Station _station;
        private readonly TileEntityCollector _collector;

        private Machine(Station station, TileEntityCollector collector, Vector3i position)
        {
            _station = station;
            _collector = collector;
            Position = position;
            Id = PositionKey.Pack(position.x, position.y, position.z);
        }

        public Vector3i Position { get; }
        public long Id { get; }
        public string Label => Localization.Get(_station?.BlockName ?? _collector.collector.GetBlockName());
        /// <summary>The controls of its fire, or null if it has none.</summary>
        public StationFire Fire => _station != null && _station.UsesFuel ? new StationFire(_station) : null;
        /// <summary>Whether a player has it open. That player's game then sends the whole machine when it is closed.</summary>
        public bool InUse => _station?.InUse ?? LockManager.Instance.IsLockedServer(_collector);

        /// <summary>Returns every machine beside some interfaces, each once.</summary>
        public static Machine[] Around(World world, IReadOnlyCollection<Vector3i> interfaces) =>
            Station.Around(world, interfaces, anyKind: true).Select(s => new Machine(s.station, null, s.station.Position))
                .Concat(MachineBoard.Collectors(world, interfaces).Select(c => new Machine(null, c, c.ToWorldPos()))).ToArray();

        /// <summary>Returns its line in the list.</summary>
        public StationRow Row()
        {
            var reading = _station != null ? MachineBoard.Read(_station) : MachineBoard.Read(GameManager.Instance.World, _collector);
            var row = new StationRow { Id = Id, Reading = reading };
            if (_station == null)
            {
                reading.Ends = reading.Ends == 0 ? 0 : Math.Max(1, reading.Ends - (int)Time.time);
                return row;
            }
            reading.Ends = 0;
            var fire = Fire;
            if (fire == null)
                return row;
            reading.Fuel = (int)Math.Min(MachineBoard.FuelLeft(_station), int.MaxValue / 2);
            row.HasFire = true;
            row.Burns = fire.Burns;
            row.CanSmelt = fire.CanSmelt;
            row.Smelts = fire.DoesSmelt;
            row.AutoOff = fire.AutoOff;
            return row;
        }

        /// <summary>Returns what is in it.</summary>
        /// <param name="stored">What the player sees in the storage.</param>
        public StationInside Inside(IEnumerable<TransferService.Entry> stored)
        {
            var inside = new StationInside
            {
                Id = Id, TakesOrders = _station != null && _station.TakesOrders, Fuel = Stacks(StationPart.Fuel), Raw = Stacks(StationPart.Raw),
                Output = Stacks(StationPart.Output)
            };
            if (_station == null)
                return inside;
            inside.Orders = StationBoard.Queue(_station).Take(StationInside.MaxOrders)
                .Select(j => new StationOrder { Item = j.Item, Count = j.Count, Seconds = j.Ends == 0 ? 0 : Math.Max(1, j.Ends - (int)Time.time) }).ToArray();
            inside.Stock = stored.SelectMany(e => new[] { StationPart.Fuel, StationPart.Raw }.Where(part => Takes(part, e.Sample))
                    .Select(part => new StationStack { Item = e.Key.ToArray(), Count = e.Count, Part = part }))
                .Take(StationInside.MaxStock).ToArray();
            return inside;
        }

        /// <summary>Returns whether an item may go into a part of it.</summary>
        public bool Takes(StationPart part, ItemValue item)
        {
            var kind = item?.ItemClass;
            if (_station == null || kind == null)
                return false;
            if (part == StationPart.Fuel)
                return _station.UsesFuel && ItemClass.GetFuelValue(item) > 0;
            // Some worlds have smelting turned off: raw material would only lie there.
            // The game also takes tools and weapons made of metal, and melts them to nothing. Here they stay safe.
            return part == StationPart.Raw && _station.DrawsFromStation && !XUiM_Recipes.DisableSmelter && kind.CanStack() && !kind.HasQuality && kind.GetWeight() > 0
                && kind.MadeOfMaterial != null && _station.Te.AcceptsMaterial(kind.MadeOfMaterial);
        }

        /// <summary>Returns a part of it as one side of a transfer, or null if it has no such part.</summary>
        public MachineSlots Slots(StationPart part)
        {
            if (_station == null)
                return part == StationPart.Output ? new MachineSlots(this, _collector.Items, _collector.Items.Length, () =>
                {
                    _collector.NotifyListeners();
                    _collector.SetModified();
                }) : null;
            var te = _station.Te;
            switch (part)
            {
                case StationPart.Fuel: return _station.UsesFuel ? new MachineSlots(this, te.fuel, te.fuel.Length, te.SetModified) : null;
                // Behind the places for raw material are the molten ones, which nothing can be taken from.
                case StationPart.Raw: return _station.DrawsFromStation ? new MachineSlots(this, te.input, te.InputSlotCount, te.SetModified) : null;
                default: return new MachineSlots(this, te.output, te.output.Length, te.SetModified);
            }
        }

        private StationStack[] Stacks(StationPart part)
        {
            var slots = Slots(part);
            return slots == null ? new StationStack[0] : Enumerable.Range(0, Math.Min(slots.Grid.Length, StationInside.MaxSlots))
                .Select(i => new StationStack { Item = slots.KeyAt(i)?.ToArray() ?? new byte[0], Count = slots.KeyAt(i).HasValue ? slots.Grid[i].count : 0, Part = part })
                .ToArray();
        }
    }

    /// <summary>
    /// Places of a machine as one side of a transfer. Machines keep plain arrays, so this works on a copy and writes it back in
    /// <see cref="MarkModified"/>. Use it at once: the machine goes on working.
    /// </summary>
    internal sealed class MachineSlots : GridEndpoint
    {
        private readonly Machine _machine;
        private readonly ItemStack[] _slots;
        private readonly Action _changed;

        /// <summary>Copies places of a machine.</summary>
        /// <param name="machine">The machine.</param>
        /// <param name="slots">Its own array.</param>
        /// <param name="count">How many of its first places count.</param>
        /// <param name="changed">Tells the game that the array was changed.</param>
        public MachineSlots(Machine machine, ItemStack[] slots, int count, Action changed)
        {
            _machine = machine;
            _slots = slots;
            _changed = changed;
            Grid = ItemStackGrid.Create(new Vector2i(count, 1), XUiC_ItemStack.StackLocationTypes.LootContainer, false, false, null);
            for (int i = 0; i < count; i++)
                if (!IsEmpty(slots[i]))
                    Grid[i] = slots[i].Clone();
        }

        public override ItemStackGrid Grid { get; }
        public override string Label => "the " + _machine.Label + " at " + _machine.Position;
        public override bool InUse => _machine.InUse;

        /// <summary>Always true. Who may change the machine is checked before.</summary>
        public override bool CanAccess(PlatformUserIdentifierAbs user) => true;

        public override void MarkModified()
        {
            for (int i = 0; i < Grid.Length; i++)
                _slots[i] = IsEmpty(Grid[i]) ? ItemStack.Empty.Clone() : new ItemStack(Grid[i].itemValue.Clone(), Grid[i].count);
            _changed();
        }
    }
}
