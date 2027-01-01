using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Blocks;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.Supply;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Reads on the host what the Power Alerters watch. The game runs its electricity for the whole world, so a source is known
    /// also where nobody is. Only what an alerter touches and when it warns are read from its area, and are kept once seen.
    /// </summary>
    internal static class PowerWatch
    {
        /// <summary>The most sources one alerter can touch: one on each side.</summary>
        public const int MostSources = 6;
        private const float SecondsBetween = 1;
        /// <summary>How far away an alerter's lamp should still be right, in blocks.</summary>
        private const float Reach = 96;

        /// <summary>One alerter.</summary>
        private sealed class Watched
        {
            public Vector3i[] Sources = new Vector3i[0];
            public PowerLimits Limits;
            public readonly Dictionary<Vector3i, PowerLevel> Levels = new Dictionary<Vector3i, PowerLevel>();
        }

        private static readonly HashSet<Vector3i> Loaded = new HashSet<Vector3i>();
        private static readonly Dictionary<Vector3i, Watched> Known = new Dictionary<Vector3i, Watched>();
        private static readonly Dictionary<Vector3i, PowerMeter> Meters = new Dictionary<Vector3i, PowerMeter>();
        private static readonly Dictionary<Vector3i, PowerReading> Readings = new Dictionary<Vector3i, PowerReading>();
        // Per connection, so a player who rejoins gets everything again.
        private static ConditionalWeakTable<ClientInfo, Dictionary<Vector3i, byte[]>> _sent = new ConditionalWeakTable<ClientInfo, Dictionary<Vector3i, byte[]>>();
        private static float _next;
        private static string _lastFault;

        /// <summary>Every alerter that is known, loaded or not.</summary>
        public static IEnumerable<Vector3i> Alerters => Known.Keys;

        /// <summary>Forgets the current world.</summary>
        public static void Reset()
        {
            Loaded.Clear();
            Known.Clear();
            Meters.Clear();
            Readings.Clear();
            TrapWatch.Reset();
            _sent = new ConditionalWeakTable<ClientInfo, Dictionary<Vector3i, byte[]>>();
            _next = 0;
            _lastFault = null;
        }

        /// <summary>Starts to serve an alerter's lamp.</summary>
        public static void Track(Vector3i pos)
        {
            Loaded.Add(pos);
            Hurry();
        }

        /// <summary>Stops serving the lamp of an alerter that is out of reach. The monitors may still show its sources.</summary>
        public static void Unload(Vector3i pos)
        {
            Loaded.Remove(pos);
            UI.PowerFeed.Forget(pos);
            // The other games drop their readings too, so they need them again.
            foreach (var client in ConnectionManager.Instance.Clients.List)
                if (_sent.TryGetValue(client, out var sent))
                    sent.Remove(pos);
        }

        /// <summary>Forgets an alerter that was removed.</summary>
        public static void Remove(Vector3i pos)
        {
            Unload(pos);
            Known.Remove(pos);
        }

        /// <summary>Has everything read again in this frame, after a change that a player wants to see.</summary>
        public static void Hurry() => _next = 0;

        /// <summary>Reads all sources about once a second. Host only.</summary>
        public static void Tick()
        {
            if (Time.time < _next || !ConnectionMode.Ready || PowerManager.Instance == null)
                return;
            _next = Time.time + SecondsBetween;
            try
            {
                Read();
                PowerSwitchboard.Tick();
                foreach (var pos in Loaded)
                    Publish(pos);
            }
            catch (Exception e)
            {
                // A display must not stop the host's other work, nor fill the log every second.
                if (_lastFault != e.Message)
                    RscLog.Error("power alerter failed: " + e);
                _lastFault = e.Message;
            }
        }

        /// <summary>Whether an alerter and everything that it can touch is loaded, so that its sources are certain.</summary>
        public static bool IsInSight(Vector3i pos) => Sides.All(s => NetworkReach.IsLoaded(pos + s));

        /// <summary>Reads all sources and wires now. Host only.</summary>
        public static void Read()
        {
            var world = GameManager.Instance.World;
            foreach (var pos in ServerTopology.Parts.Values.Where(p => p.Kind == NodeKind.PowerAlerter).Select(p => RscBlocks.FromNodeId(p.Id)).Concat(Loaded).Distinct())
            {
                if (!Known.TryGetValue(pos, out var alerter))
                    Known[pos] = alerter = new Watched { Sources = SourcesAt(Sides.Select(s => pos + s)) };
                var value = world.GetBlock(pos);
                if (!(value.Block is BlockRscPowerAlerter) || !IsInSight(pos))
                    continue; // not loaded: keep what was seen before
                var limits = BlockRscPowerAlerter.LimitsOf(value);
                if (!limits.Equals(alerter.Limits))
                    alerter.Levels.Clear(); // a new limit counts at once
                alerter.Limits = limits;
                alerter.Sources = SourcesAt(Sides.Select(s => Base(world, pos + s)));
            }
            Readings.Clear();
            foreach (var source in Known.Values.SelectMany(a => a.Sources).Distinct())
                if (ServerTopology.PowerItemAt(source) is PowerSource item)
                    Readings[source] = Measure(source, item);
            TrapWatch.Read(Known.Select(k => (k.Key, k.Value.Sources)));
            foreach (var gone in Meters.Keys.Where(m => !Readings.ContainsKey(m)).ToArray())
                Meters.Remove(gone);
            foreach (var alerter in Known.Values)
            {
                foreach (var gone in alerter.Levels.Keys.Where(s => !Readings.ContainsKey(s)).ToArray())
                    alerter.Levels.Remove(gone);
                foreach (var source in alerter.Sources.Where(Readings.ContainsKey))
                {
                    alerter.Levels.TryGetValue(source, out var before);
                    alerter.Levels[source] = alerter.Limits.Judge(Readings[source], before);
                }
            }
        }

        private static readonly Vector3i[] Sides =
            { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 1, 0), new Vector3i(0, -1, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) };

        // A solar bank is four blocks wide; its electricity belongs to one of them.
        private static Vector3i Base(World world, Vector3i pos)
        {
            var value = world.GetBlock(pos);
            return value.ischild ? pos + value.parent : pos;
        }

        private static Vector3i[] SourcesAt(IEnumerable<Vector3i> places) =>
            places.Distinct().Where(p => ServerTopology.PowerItemAt(p) is PowerSource).OrderBy(p => RscBlocks.ToNodeId(p)).ToArray();

        private static PowerReading Measure(Vector3i pos, PowerSource source)
        {
            var state = !source.IsOn ? PowerState.Off : PowerState.Running;
            int percent = -1;
            double units = 0;
            if (source is PowerGenerator generator)
            {
                percent = PercentOf(generator.CurrentFuel, generator.MaxFuel);
                // The game burns the next fuel once there is room for all of its power, and stops at once when it burns the last.
                units = Math.Max(0, generator.CurrentPower - (generator.MaxPower - generator.OutputPerFuel))
                    + Math.Max(0, generator.CurrentFuel - 1) * (double)generator.OutputPerFuel;
            }
            else if (source is PowerBatteryBank bank)
            {
                double left = 0, most = 0;
                foreach (var battery in bank.Stacks.Where(s => !s.IsEmpty()))
                {
                    most += battery.itemValue.MaxUseTimes;
                    left += Math.Max(0, battery.itemValue.MaxUseTimes - battery.itemValue.UseTimes);
                }
                percent = PercentOf(left, most);
                units = left * bank.OutputPerCharge + bank.CurrentPower;
                // While it is fed, the power passes through and the batteries only charge.
                if (state == PowerState.Running && bank.ParentPowering)
                    state = bank.LastInputAmount > 0 ? PowerState.Charging : PowerState.Standby;
            }
            else if (source is PowerSolarPanel panel && state == PowerState.Running && !panel.HasLight)
                state = PowerState.NoSun;
            if (source.SlotCount == 0)
                state = PowerState.NoParts;
            int used = state == PowerState.Running ? source.LastPowerUsed : 0;
            if (!Meters.TryGetValue(pos, out var meter))
                Meters[pos] = meter = new PowerMeter();
            int minutes = meter.Sample(Time.time, state == PowerState.Running && percent >= 0, units, used);
            return new PowerReading(Block.list[source.BlockID].GetBlockName(), state, percent, used, source.MaxOutput, minutes);
        }

        // Rounded up, so that 0 means that there is nothing left.
        private static int PercentOf(double left, double most) => most > 0 ? (int)Math.Ceiling(Math.Min(1, left / most) * 100) : 0;

        /// <summary>Returns what one alerter sees, the most urgent first.</summary>
        public static PowerReading[] Of(Vector3i pos) => PowerReading.Sort(PowerReading.Numbered(Seen(pos).Select(s => s.Reading).ToArray()));

        /// <summary>Returns when an alerter warns, as far as that is known.</summary>
        public static PowerLimits LimitsOf(Vector3i pos) => Known.TryGetValue(pos, out var alerter) ? alerter.Limits : default;

        private static IEnumerable<(Vector3i Source, PowerReading Reading)> Seen(Vector3i pos)
        {
            if (!Known.TryGetValue(pos, out var alerter))
                yield break;
            string label = NodeConfigFile.Store.Get(RscBlocks.ToNodeId(pos).Value).Label;
            foreach (var source in alerter.Sources)
                if (Readings.TryGetValue(source, out var reading) && alerter.Levels.TryGetValue(source, out var level))
                    yield return (source, reading.SeenBy(label, alerter.Sources.Length > 1, level));
        }

        /// <summary>Returns what all alerters of a network see. A source that several touch counts once, with the most urgent opinion.</summary>
        /// <param name="members">Blocks of the network.</param>
        public static PowerReading[] ForNetwork(IEnumerable<NodeId> members) =>
            members.SelectMany(m => Seen(RscBlocks.FromNodeId(m))).GroupBy(s => s.Source).OrderBy(g => RscBlocks.ToNodeId(g.Key))
                .Select(g => g.Select(s => s.Reading).OrderByDescending(r => r.Level).ThenByDescending(r => r.Label.Length > 0).First()).ToArray();

        private static void Publish(Vector3i pos)
        {
            var readings = Of(pos);
            if (!GameManager.IsDedicatedServer)
                UI.PowerFeed.Accept(pos, readings);
            byte[] body = null;
            foreach (var client in ConnectionManager.Instance.Clients.List)
            {
                if (client.disconnecting || !(GameManager.Instance.World.GetEntity(client.entityId) is EntityPlayer player))
                    continue;
                var sent = _sent.GetOrCreateValue(client);
                if (Vector3.Distance(player.position, pos.ToVector3()) > Reach)
                {
                    sent.Remove(pos); // that player's game drops the readings when it unloads the area
                    continue;
                }
                body = body ?? SupplyWire.Encode(w => PowerReading.Write(w, readings));
                if (sent.TryGetValue(pos, out var last) && last.SequenceEqual(body))
                    continue;
                sent[pos] = body;
                client.SendPackage(NetPackageManager.GetPackage<NetPackageRscPower>().Setup(pos, body));
            }
        }
    }
}
