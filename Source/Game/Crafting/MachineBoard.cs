using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Crafting
{
    /// <summary>Reads the machines beside a network's interfaces: stations that burn fuel, and collectors. It changes nothing.</summary>
    internal static class MachineBoard
    {
        private const float TicksPerSecond = 20;

        /// <summary>Returns every machine, in the fixed order of the interfaces.</summary>
        /// <param name="net">A working network.</param>
        public static MachineReading[] Read(TransferService.Network net)
        {
            var world = GameManager.Instance.World;
            return Station.Around(world, net.Interfaces, anyKind: true).Where(s => s.station.UsesFuel).Select(s => Read(s.station))
                .Concat(Collectors(world, net.Interfaces).Select(c => Read(world, c))).ToArray();
        }

        /// <summary>Reads a station. One without a fire never lacks fuel.</summary>
        public static MachineReading Read(Station station)
        {
            var te = station.Te;
            // The station works on the last slot and moves the others up.
            var order = te.Queue.LastOrDefault(e => e?.Recipe?.GetOutputItemClass() != null && e.Multiplier > 0);
            double fuel = FuelLeft(station);
            bool fire = station.UsesFuel;
            return new MachineReading
            {
                Block = station.BlockName, Station = true,
                State = !fire && order == null && !station.InUse ? MachineState.Idle
                    : MachineReading.OfStation(station.InUse, order != null, te.IsBurning || !fire, station.HasFuel || !fire,
                        order != null && order.CraftingTimeLeft < 0, fire && new StationFire(station).WasPutOut),
                Item = order == null ? "" : order.Recipe.GetOutputItemClass().GetItemName(),
                Count = order == null ? 0 : order.Multiplier * order.Recipe.count,
                // Only one of the two, and a moment while it burns: the report then stays the same and is not sent again and again.
                Fuel = te.IsBurning ? 0 : (int)Math.Min(fuel, int.MaxValue / 2),
                Ends = te.IsBurning ? Clock(fuel) : 0,
                Metals = station.DrawsFromStation ? Metals(te) : new MonitorLine[0],
                X = station.Position.x, Y = station.Position.y, Z = station.Position.z
            }.Judge(fire ? fuel : double.MaxValue);
        }

        /// <summary>Returns for how many seconds the fuel of a station lasts.</summary>
        public static double FuelLeft(Station station)
        {
            var te = station.Te;
            double fuel = te.BurnTotalTimeLeft;
            return te.IsBurning // it counts down only now and then
                ? Math.Max(0, fuel - Math.Max(0, (double)GameTimer.Instance.ticks - te.lastTickTime) / TicksPerSecond) : fuel;
        }

        // Behind the slots for raw material there is one for each kind that the forge melts.
        private static MonitorLine[] Metals(TileEntityWorkstation te) =>
            te.MaterialNames.Select((name, i) => (name, slot: te.InputSlotCount + i))
                .Where(m => m.slot < te.Input.Length && te.Input[m.slot] != null && te.Input[m.slot].count > 0)
                .Take(MachineReading.MaxMetals).Select(m => new MonitorLine("unit_" + m.name, te.Input[m.slot].count)).ToArray();

        /// <summary>Returns the collectors beside some interfaces, each once.</summary>
        public static IEnumerable<TileEntityCollector> Collectors(World world, IEnumerable<Vector3i> interfaces)
        {
            var seen = new HashSet<TileEntityCollector>();
            foreach (var iface in interfaces)
                foreach (var dir in Station.Neighbors)
                {
                    var pos = iface + dir;
                    var value = world.GetBlock(pos);
                    if (value.ischild)
                        pos = value.Block.multiBlockPos.GetParentPos(pos, value);
                    if (world.GetTileEntity(pos) is TileEntityCollector collector && seen.Add(collector))
                        yield return collector;
                }
        }

        /// <summary>Reads a collector.</summary>
        public static MachineReading Read(World world, TileEntityCollector te)
        {
            var block = te.collector;
            var kinds = block.OrderedSlotOutputs.Keys.ToArray();
            int full = kinds.Count(te.outputTypeIsFull);
            var reading = new MachineReading
            {
                Block = block.GetBlockName(),
                // Before its first step the game has not worked out yet what it lacks.
                State = te.productionEnabled < 0 ? MachineState.Filling : MachineReading.OfCollector(te.isBlocked || te.isUnderwater, kinds.Length, full,
                    kinds.Count(k => !te.outputTypeIsFull(k) && te.outputTypeIsOutOfFuel(k)), kinds.Any(k => te.getCurrentConvertCount(k) > 0)),
                Ready = te.Items.Count(i => i != null && !i.IsEmpty()), Places = te.Items.Length,
                X = te.ToWorldPos().x, Y = te.ToWorldPos().y, Z = te.ToWorldPos().z
            };
            if (reading.State == MachineState.Filling)
                (reading.Item, reading.Ends) = Next(world, te, kinds);
            return reading.Judge();
        }

        // What will be ready first, and when. The game counts in its own time, which a world can run faster or slower.
        private static (string Item, int Ends) Next(World world, TileEntityCollector te, BlockCollector.OutputType[] kinds)
        {
            string item = "";
            double soonest = double.MaxValue;
            foreach (var kind in kinds)
            {
                if (!te.fillDataLookup.TryGetValue(kind.Name, out var fill))
                    continue;
                double speed = te.getCurrentConvertSpeed(kind) * (te.collector.GetSandboxModifiedTime(1000) / 1000.0);
                double perSecond = speed * GameStats.GetInt(EnumGameStats.TimeOfDayIncPerSec);
                if (perSecond <= 0)
                    continue;
                double since = world.worldTime > te.worldTimeTouched ? world.worldTime - te.worldTimeTouched : 0;
                double seconds = Math.Max(0, fill.fillTimeLeft - since * speed) / perSecond;
                if (seconds >= soonest)
                    continue;
                soonest = seconds;
                item = te.HasModConvert ? kind.OutputItemModded : kind.OutputItem;
            }
            return (item, item.Length > 0 ? Clock(soonest) : 0);
        }

        private static int Clock(double seconds) => Math.Max(1, (int)Math.Round(Time.time + Math.Min(seconds, int.MaxValue / 2)));
    }
}
