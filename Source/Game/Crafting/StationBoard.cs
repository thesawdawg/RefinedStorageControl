using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Crafting
{
    /// <summary>
    /// Lists what the stations beside a network's interfaces are making, whoever queued it and however. It only reads.
    /// </summary>
    internal static class StationBoard
    {
        /// <summary>Returns every queue entry in the order of the screen.</summary>
        /// <param name="net">A working network.</param>
        /// <param name="stations">How many stations there are, busy or not.</param>
        public static MonitorJob[] Read(TransferService.Network net, out int stations)
        {
            // Unlike terminal crafting this includes stations that a terminal cannot use, such as those of other mods.
            var around = Station.Around(GameManager.Instance.World, net.Interfaces, anyKind: true);
            stations = around.Count;
            var jobs = around.SelectMany(s => Queue(s.station)).ToList();
            foreach (var (item, count, station, seconds) in CraftService.Countdowns(net.Controller))
                jobs.Add(new MonitorJob(item, count, station, MonitorJobState.Starting, Clock(seconds)));
            return MonitorJob.Sort(jobs);
        }

        /// <summary>Returns the orders of one station, the one in progress first.</summary>
        public static IEnumerable<MonitorJob> Queue(Station station)
        {
            var queue = station.Te.Queue;
            double seconds = 0;
            bool first = true;
            var stop = MonitorJobState.Running;
            // The station works on the last slot and moves the others up.
            for (int i = queue.Length - 1; i >= 0; i--)
            {
                var entry = queue[i];
                string item = entry?.Recipe?.GetOutputItemClass()?.GetItemName();
                if (item == null || entry.Multiplier <= 0)
                    continue;
                if (first)
                    stop = station.InUse ? MonitorJobState.InUse
                        : station.UsesFuel && !station.Te.IsBurning ? MonitorJobState.NoFuel
                        // Time below zero: the item is ready, and the station has no room for it.
                        : entry.CraftingTimeLeft < 0 ? MonitorJobState.Full : MonitorJobState.Running;
                seconds += Math.Max(0, entry.CraftingTimeLeft) + Math.Max(0, entry.OneItemCraftTime) * (entry.Multiplier - 1);
                bool moves = stop == MonitorJobState.Running;
                yield return new MonitorJob(item, entry.Multiplier * entry.Recipe.count, station.BlockName,
                    !moves ? stop : first ? MonitorJobState.Running : MonitorJobState.Queued, moves ? Clock(seconds) : 0);
                first = false;
            }
        }

        private static int Clock(double seconds) => Math.Max(1, (int)Math.Round(Time.time + seconds));
    }
}
