using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Logistics;

namespace RefinedStorageControl.View
{
    /// <summary>What a dock's drone is doing. Stuck needs a player, such as a full destination.</summary>
    public enum MonitorFlightState { Parked, Leaving, NoPower, Outbound, OnPad, Stuck, Returning }

    /// <summary>One dock and its drone on a monitor.</summary>
    public readonly struct MonitorFlight
    {
        public string Dock { get; }
        /// <summary>The dock it flies to. Empty for a Beacon-Pad and for a parked drone.</summary>
        public string Target { get; }
        public MonitorFlightState State { get; }
        /// <summary>Second on the host's clock at which the state ends, or 0 if that is not known.</summary>
        public int Ends { get; }
        public long Items { get; }
        /// <summary>The internal name of what it carries most of, or an empty text.</summary>
        public string Item { get; }

        /// <summary>Whether it goes no further until a player does something.</summary>
        public bool NeedsHelp => State == MonitorFlightState.Stuck || State == MonitorFlightState.NoPower;

        /// <summary>Creates a line.</summary>
        public MonitorFlight(string dock, string target, MonitorFlightState state, int ends, long items, string item)
        {
            Dock = dock;
            Target = target;
            State = state;
            Ends = ends;
            Items = items;
            Item = item;
        }

        /// <summary>Lists the docks that a player may use: those that need help first, then flights, the next to land on top.</summary>
        /// <param name="store">The world's docks.</param>
        /// <param name="player">Whose view it is.</param>
        /// <param name="now">The host's clock at the last step of the flights.</param>
        /// <param name="powered">Whether a dock can charge its drone.</param>
        public static MonitorFlight[] For(LogisticsStore store, string player, double now, Func<Dock, bool> powered) =>
            store.Docks.Where(d => d.Present && d.IsOpenTo(player)).Select(d => Of(store, d, now, powered))
                .OrderBy(f => f.NeedsHelp ? 0 : f.State == MonitorFlightState.Parked ? 2 : 1)
                .ThenBy(f => f.Ends).ThenBy(f => f.Dock, StringComparer.Ordinal).ToArray();

        private static MonitorFlight Of(LogisticsStore store, Dock dock, double now, Func<Dock, bool> powered)
        {
            var flight = store.CourierOf(dock.Id);
            var cargo = flight?.Cargo ?? dock.Staging;
            var state = flight == null ? MonitorFlightState.Parked : StateOf(flight.Phase);
            if (state == MonitorFlightState.Leaving && !powered(dock))
                state = MonitorFlightState.NoPower;
            bool timed = state == MonitorFlightState.Leaving || state == MonitorFlightState.Outbound || state == MonitorFlightState.OnPad
                || state == MonitorFlightState.Returning;
            return new MonitorFlight(dock.Label, flight == null ? "" : store.Get(flight.Route.DestinationDockId)?.Label ?? "", state,
                timed ? Math.Max(1, (int)Math.Round(now + flight.Remaining)) : 0, cargo.Units,
                cargo.Stacks.GroupBy(s => s.ItemName).OrderByDescending(g => g.Sum(s => (long)s.Count)).FirstOrDefault()?.Key ?? "");
        }

        private static MonitorFlightState StateOf(ShipmentPhase phase)
        {
            switch (phase)
            {
                case ShipmentPhase.Charging: return MonitorFlightState.Leaving;
                case ShipmentPhase.Outbound: return MonitorFlightState.Outbound;
                case ShipmentPhase.Landed: return MonitorFlightState.OnPad;
                case ShipmentPhase.Returning: return MonitorFlightState.Returning;
                default: return MonitorFlightState.Stuck; // it has arrived and cannot unload everything
            }
        }
    }

    /// <summary>What happens to one entry of a station's queue. The last three do not move on by themselves.</summary>
    public enum MonitorJobState { Running, Queued, Starting, NoFuel, InUse, Full }

    /// <summary>One entry of a station's queue on a monitor.</summary>
    public readonly struct MonitorJob
    {
        /// <summary>The internal name of what is made, and how many are still to come.</summary>
        public string Item { get; }
        public int Count { get; }
        /// <summary>The internal name of the station's block.</summary>
        public string Station { get; }
        public MonitorJobState State { get; }
        /// <summary>Second on the host's clock at which the last one is done, or 0 if the station stands still.</summary>
        public int Ends { get; }

        /// <summary>Creates a line.</summary>
        public MonitorJob(string item, int count, string station, MonitorJobState state, int ends)
        {
            Item = item;
            Count = count;
            Station = station;
            State = state;
            Ends = ends;
        }

        /// <summary>Whether a player has to do something before it goes on.</summary>
        public bool Stopped => State == MonitorJobState.NoFuel || State == MonitorJobState.InUse || State == MonitorJobState.Full;

        /// <summary>Puts jobs in the order of the screen: stopped ones first, then those that are done next.</summary>
        public static MonitorJob[] Sort(IEnumerable<MonitorJob> jobs) =>
            jobs.OrderBy(j => j.Stopped ? 0 : 1).ThenBy(j => j.Ends).ThenBy(j => j.Station, StringComparer.Ordinal)
                .ThenBy(j => j.Item, StringComparer.Ordinal).ToArray();
    }
}
