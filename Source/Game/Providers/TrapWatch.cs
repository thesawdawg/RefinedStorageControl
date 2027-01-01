using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Finds on the host every powered trap on the wires below a watched power source. Wires, power and ammo are known for the whole
    /// world. Health is only known where somebody is, so the last one seen is kept.
    /// </summary>
    internal static class TrapWatch
    {
        /// <summary>From this much health down, blade traps and electric fences stop, unless their block says otherwise.</summary>
        private const float UsualBreak = 0.25f;

        private static readonly Dictionary<Vector3i, int> Health = new Dictionary<Vector3i, int>();
        private static Dictionary<Vector3i, TrapReading> _readings = new Dictionary<Vector3i, TrapReading>();
        // The traps of each alerter, and what fed every block on its wires. Both tell a torn wire from one that a player took off.
        private static Dictionary<Vector3i, HashSet<PowerItem>> _traps = new Dictionary<Vector3i, HashSet<PowerItem>>();
        private static Dictionary<PowerItem, PowerItem> _feeders = new Dictionary<PowerItem, PowerItem>();
        // Everything on the wires of each alerter with its sources, and what the wires say about each.
        private static Dictionary<Vector3i, PowerItem[]> _wired = new Dictionary<Vector3i, PowerItem[]>();
        private static Dictionary<PowerItem, TrapState> _states = new Dictionary<PowerItem, TrapState>();

        /// <summary>Forgets the current world.</summary>
        public static void Reset()
        {
            Health.Clear();
            _readings.Clear();
            _traps.Clear();
            _feeders.Clear();
            _wired.Clear();
            _states.Clear();
        }

        /// <summary>Returns the traps that some alerters watch, each once, in an order that stays the same.</summary>
        /// <param name="alerters">Positions, which may include other blocks.</param>
        public static TrapReading[] Of(IEnumerable<Vector3i> alerters) =>
            alerters.Where(_traps.ContainsKey).SelectMany(a => _traps[a]).Select(t => t.Position).Distinct().Where(_readings.ContainsKey)
                .OrderBy(p => RscBlocks.ToNodeId(p)).Select(p => _readings[p]).ToArray();

        /// <summary>Returns every block on the wires of some alerters, their sources included, each once and with what its wires say.</summary>
        /// <param name="alerters">Positions, which may include other blocks.</param>
        public static IEnumerable<(PowerItem Item, TrapState State)> Wired(IEnumerable<Vector3i> alerters) =>
            alerters.Where(_wired.ContainsKey).SelectMany(a => _wired[a]).Distinct().Select(i => (i, _states[i]));

        /// <summary>Reads all traps again.</summary>
        /// <param name="alerters">Every alerter with the sources that it touches.</param>
        public static void Read(IEnumerable<(Vector3i Alerter, Vector3i[] Sources)> alerters)
        {
            var walk = new Walk();
            var traps = new Dictionary<Vector3i, HashSet<PowerItem>>();
            var wired = new Dictionary<Vector3i, PowerItem[]>();
            foreach (var (alerter, places) in alerters)
            {
                var all = wired[alerter] = places.Select(ServerTopology.PowerItemAt).Where(s => s != null).SelectMany(walk.From).Distinct().ToArray();
                var found = traps[alerter] = new HashSet<PowerItem>(all.Where(IsTrap));
                if (_traps.TryGetValue(alerter, out var before))
                    foreach (var trap in before.Where(t => !found.Contains(t) && Torn(t)).ToArray())
                    {
                        found.Add(trap);
                        walk.States[trap] = TrapState.CutOff;
                        for (var item = trap; item != null; item = item.Parent)
                            walk.Feeders[item] = item.Parent ?? _feeders[item];
                    }
            }
            _traps = traps;
            _wired = wired;
            _states = walk.States;
            _feeders = walk.Feeders;
            _readings = traps.Values.SelectMany(t => t).Distinct().ToDictionary(t => t.Position, t => Measure(t, walk.States[t]));
            foreach (var gone in Health.Keys.Where(p => !_readings.ContainsKey(p)).ToArray())
                Health.Remove(gone);
        }

        // A player who takes a wire off leaves both of its ends standing. If the end that fed it is gone, something destroyed it.
        private static bool Torn(PowerItem trap)
        {
            if (!Exists(trap))
                return false;
            var root = trap.GetRoot();
            return !(root is PowerSource) && _feeders.TryGetValue(root, out var feeder) && feeder != null && !Exists(feeder);
        }

        private static bool Exists(PowerItem item) => ServerTopology.PowerItemAt(item.Position) == item;

        /// <summary>Whether a powered block is a trap.</summary>
        public static bool IsTrap(PowerItem item)
        {
            var block = Block.list[item.BlockID];
            return block is BlockRanged || block is BlockLauncher || block is BlockPoweredTrap || block is BlockElectricWire;
        }

        private static TrapReading Measure(PowerItem item, TrapState supply)
        {
            var pos = item.Position;
            var block = Block.list[item.BlockID];
            var world = GameManager.Instance.World;
            if (world.GetChunkFromWorldPos(pos) != null)
            {
                var value = world.GetBlock(pos);
                if (value.type == item.BlockID)
                    Health[pos] = (int)Math.Ceiling(100.0 * Math.Max(0, block.MaxDamage - value.damage) / Math.Max(1, block.MaxDamage));
            }
            float stopsAt = 0;
            if ((block is BlockPoweredTrap || block is BlockElectricWire)
                && !(block.Properties.Values.ContainsKey("BrokenPercentage")
                    && StringParsers.TryParseFloat(block.Properties.Values["BrokenPercentage"], out stopsAt)))
                stopsAt = UsualBreak;
            var gun = item as PowerRangedTrap;
            return TrapReading.Of(block.GetBlockName(), supply, Health.TryGetValue(pos, out int health) ? health : -1, (int)(stopsAt * 100),
                gun == null ? -1 : gun.Stacks.Where(s => !s.IsEmpty()).Sum(s => s.count), gun == null || gun.IsLocked, pos.x, pos.y, pos.z);
        }

        /// <summary>
        /// Hands out the electricity once more, in the game's order. The game's own marks are not enough: they do not tell why a block
        /// has no power, and blocks that an overloaded source no longer reaches keep the mark they had.
        /// </summary>
        private sealed class Walk
        {
            private readonly HashSet<PowerItem> _done = new HashSet<PowerItem>();

            /// <summary>What the wires say about each block.</summary>
            public readonly Dictionary<PowerItem, TrapState> States = new Dictionary<PowerItem, TrapState>();
            /// <summary>What each block gets its power from.</summary>
            public readonly Dictionary<PowerItem, PowerItem> Feeders = new Dictionary<PowerItem, PowerItem>();

            /// <summary>Returns a source and everything that it feeds.</summary>
            /// <param name="source">The source. It can hang on the wires of another one.</param>
            public IEnumerable<PowerItem> From(PowerItem source)
            {
                var root = source.GetRoot();
                if (_done.Add(root))
                {
                    int none = 0;
                    Visit(root, ref none, TrapState.NoPower);
                }
                return new[] { source }.Concat(Under(source));
            }

            private static IEnumerable<PowerItem> Under(PowerItem item) => item.Children.SelectMany(c => new[] { c }.Concat(Under(c)));

            // "state" is Working while power arrives, and otherwise the reason why it does not.
            private void Visit(PowerItem item, ref int power, TrapState state)
            {
                Feeders[item] = item.Parent;
                if (item is PowerSource source && !(source is PowerBatteryBank fed && fed.ParentPowering))
                {
                    int own = source.MaxOutput;
                    States[item] = Output(source);
                    Hand(item, ref own, States[item]);
                    return;
                }
                // A Power Panel keeps the power from such a block alone: what hangs on it still gets its share.
                bool held = PowerSwitchboard.IsHeldOff(item);
                if (item is PowerBatteryBank bank)
                    power -= bank.IsOn ? Math.Min(power, bank.LastInputAmount) : 0; // it charges first and passes the rest on
                else if (state == TrapState.Working && !held)
                {
                    int taken = Math.Min(item.RequiredPower, power);
                    power -= taken;
                    if (taken < item.RequiredPower)
                        state = TrapState.NoPower;
                }
                States[item] = held || (item is PowerConsumerToggle toggle && !toggle.IsToggled) ? TrapState.Off : state;
                Hand(item, ref power, state);
            }

            private void Hand(PowerItem item, ref int power, TrapState state)
            {
                foreach (var child in item.Children)
                {
                    var given = Through(item, child, state);
                    Visit(child, ref power, given == TrapState.Working && power <= 0 ? TrapState.NoPower : given);
                }
            }

            // What a switch, timer or sensor lets through to one of its children.
            private static TrapState Through(PowerItem item, PowerItem child, TrapState state)
            {
                if (!(item is PowerTrigger trigger) || (trigger is PowerTimerRelay ? trigger.IsTriggered : trigger.IsActive))
                    return state;
                if (!IsSensor(trigger))
                    return TrapState.Off;
                // Sensors in a row all have power, so that each of them can set off the rest.
                return state == TrapState.Working && !(child is PowerTrigger next && IsSensor(next)) ? TrapState.Armed : state;
            }

            private static bool IsSensor(PowerTrigger trigger) => !(trigger is PowerTimerRelay)
                && (trigger.TriggerType == PowerTrigger.TriggerTypes.Motion || trigger.TriggerType == PowerTrigger.TriggerTypes.PressurePlate
                    || trigger.TriggerType == PowerTrigger.TriggerTypes.TripWire);

            // A generator without fuel turns itself off, which is not the same as being turned off.
            private static TrapState Output(PowerSource source)
            {
                if (source is PowerGenerator generator && source.SlotCount > 0 && generator.CurrentFuel == 0 && generator.CurrentPower == 0)
                    return TrapState.NoPower;
                if (!source.IsOn)
                    return TrapState.Off;
                bool dry = source is PowerSolarPanel panel ? !panel.HasLight
                    : source is PowerBatteryBank bank && bank.CurrentPower == 0
                        && !bank.Stacks.Any(b => !b.IsEmpty() && b.itemValue.UseTimes < b.itemValue.MaxUseTimes);
                return dry ? TrapState.NoPower : TrapState.Working;
            }
        }
    }
}
