using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>The newest readings of each Power Alerter near the local player, from the host or this very game.</summary>
    internal static class PowerFeed
    {
        private static readonly Dictionary<Vector3i, PowerReading[]> Latest = new Dictionary<Vector3i, PowerReading[]>();

        /// <summary>Keeps the readings of an alerter.</summary>
        public static void Accept(Vector3i pos, PowerReading[] readings) => Latest[pos] = readings;

        /// <summary>Drops the readings of an alerter that is gone.</summary>
        public static void Forget(Vector3i pos) => Latest.Remove(pos);

        /// <summary>Returns the newest readings, the most urgent first, or null before the first ones.</summary>
        public static PowerReading[] Get(Vector3i pos) => Latest.TryGetValue(pos, out var readings) ? readings : null;

        /// <summary>Forgets the current world.</summary>
        public static void Reset() => Latest.Clear();
    }

    /// <summary>How a reading is written for this player, on monitors, in the window and in the prompt.</summary>
    internal static class PowerText
    {
        /// <summary>Returns the name of a source: the alerter's own if it watches just this one.</summary>
        public static string Title(PowerReading reading)
        {
            string block = Localization.Get(reading.Block);
            string title = reading.Label.Length == 0 ? block : reading.Shared ? reading.Label + ": " + block : reading.Label;
            return reading.Number > 0 ? title + " " + reading.Number : title;
        }

        /// <summary>Returns how full it is, or an empty text for a source that stores nothing.</summary>
        public static string Percent(PowerReading reading) =>
            reading.Percent < 0 ? "" : reading.Percent == 0 ? Localization.Get("rscPowerEmpty") : reading.Percent + "%";

        /// <summary>Returns how long it lasts, or what it does instead of running down.</summary>
        public static string Rest(PowerReading reading) =>
            reading.State != PowerState.Running ? Localization.Get("rscPower" + reading.State)
            : reading.Minutes < 0 ? "" : string.Format(Localization.Get("rscPowerLeft"), Time(reading.Minutes));

        /// <summary>Writes a time as 25 min or 1h 05m.</summary>
        public static string Time(int minutes) => minutes < 60 ? minutes + " min" : MonitorReport.Clock(minutes * 60);

        /// <summary>Returns the watts in use and the most there can be.</summary>
        public static string Watts(PowerReading reading) => reading.Used + " / " + reading.Output + " W";

        /// <summary>Returns everything on one line.</summary>
        public static string Line(PowerReading reading) =>
            Title(reading) + ": " + string.Join(", ", new[] { Percent(reading), Rest(reading), Watts(reading) }.Where(t => t.Length > 0));
    }

    /// <summary>How a trap is written for this player.</summary>
    internal static class TrapText
    {
        private static readonly string[] Ways = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        /// <summary>Returns the name of a trap, with a number if there are several of its kind.</summary>
        public static string Title(TrapReading trap) => Localization.Get(trap.Block) + (trap.Number > 0 ? " " + trap.Number : "");

        /// <summary>Returns what it is doing.</summary>
        public static string State(TrapReading trap) => Localization.Get("rscTrap" + trap.State);

        /// <summary>Returns its health, or that nobody was near it yet.</summary>
        public static string Health(TrapReading trap) =>
            trap.Health < 0 ? Localization.Get("rscTrapUnseen") : string.Format(Localization.Get("rscTrapHealth"), trap.Health);

        /// <summary>Returns the shots it has left, or an empty text for a trap that needs none.</summary>
        public static string Ammo(TrapReading trap) =>
            trap.Ammo < 0 ? "" : string.Format(Localization.Get("rscTrapShots"), MonitorReport.Short(trap.Ammo));

        /// <summary>Returns the worst that there is to say about it, for the list of alerts.</summary>
        public static string Trouble(TrapReading trap)
        {
            if (trap.State != TrapState.Working && trap.State != TrapState.Armed && trap.State != TrapState.Off)
                return State(trap);
            return trap.Health >= 0 && trap.Health < TrapReading.LowHealth ? Health(trap) : Ammo(trap);
        }

        /// <summary>Returns how far it is from a place and which way, such as "12 m NE".</summary>
        /// <param name="trap">The trap.</param>
        /// <param name="from">Usually the monitor.</param>
        public static string Way(TrapReading trap, Vector3i from) => Way(trap.X, trap.Z, from);

        /// <summary>Returns how far a place is from another and which way.</summary>
        /// <param name="x">Its position to the east.</param>
        /// <param name="z">Its position to the north.</param>
        /// <param name="from">Usually the monitor.</param>
        public static string Way(int x, int z, Vector3i from)
        {
            int east = x - from.x, north = z - from.z, way = TrapReading.WayTo(east, north);
            return Mathf.RoundToInt(Mathf.Sqrt(east * east + north * north)) + " m" + (way < 0 ? "" : " " + Localization.Get("rscWay" + Ways[way]));
        }
    }

    /// <summary>How a machine is written for this player.</summary>
    internal static class MachineText
    {
        /// <summary>Returns the name of a machine. If there are several of its kind, a number and the way to it follow.</summary>
        /// <param name="machine">The machine.</param>
        /// <param name="from">The monitor.</param>
        public static string Title(MachineReading machine, Vector3i from)
        {
            string name = Localization.Get(machine.Block);
            return machine.Number == 0 ? name : name + " " + machine.Number + " (" + TrapText.Way(machine.X, machine.Z, from) + ")";
        }

        /// <summary>Returns what it is doing, or what it lacks.</summary>
        public static string State(MachineReading machine)
        {
            string text = Localization.Get("rscMachine" + machine.State);
            if (machine.State != MachineState.NoSupply && machine.State != MachineState.NoAnimals)
                return text;
            var block = Block.GetBlockByName(machine.Block) as BlockCollector;
            string lacks = machine.State == MachineState.NoSupply ? block?.FuelTitleText : block?.CatalystTitleText;
            return string.Format(text, string.IsNullOrEmpty(lacks) ? Localization.Get("rscMachineSupplies") : Localization.Get(lacks));
        }
    }

    /// <summary>Lights the signal light and the battery on an alerter's model.</summary>
    internal sealed class PowerLamp : MonoBehaviour
    {
        private const float SecondsBetween = 0.2f, SecondsLit = 0.5f;
        private const int Bars = 5;
        private static readonly string[] Lamps = { "lamp_good", "lamp_low", "lamp_out" }; // by PowerLevel
        private static readonly Dictionary<Vector3i, PowerLamp> Shown = new Dictionary<Vector3i, PowerLamp>();
        private GameObject[] _lamps, _bars;
        private Vector3i _pos;
        private float _next;

        /// <summary>Starts to light a model.</summary>
        /// <param name="root">The block's model, or null when it is not displayed.</param>
        /// <param name="pos">The block's position.</param>
        public static void Show(Transform root, Vector3i pos)
        {
            if (root == null || GameManager.IsDedicatedServer)
                return;
            var lamp = root.GetComponent<PowerLamp>();
            if (lamp == null)
                lamp = root.gameObject.AddComponent<PowerLamp>();
            lamp._lamps = lamp._lamps ?? Lamps.Select(lamp.Part).ToArray();
            lamp._bars = lamp._bars ?? Enumerable.Range(1, Bars).Select(i => lamp.Part("level" + i)).ToArray();
            lamp._pos = pos;
            Shown[pos] = lamp;
            lamp.Light();
        }

        /// <summary>Returns what is lit on an alerter, such as "lamp_low 2 bars", or null if its model is not displayed.</summary>
        public static string At(Vector3i pos) => !Shown.TryGetValue(pos, out var lamp) || lamp == null ? null
            : (Lamps.Where((name, i) => lamp._lamps[i].activeSelf).FirstOrDefault() ?? "dark") + " " + lamp._bars.Count(b => b.activeSelf) + " bars";

        private GameObject Part(string name) =>
            GetComponentsInChildren<Transform>(true).First(t => t.name.StartsWith(name, System.StringComparison.Ordinal)).gameObject;

        private void OnDisable()
        {
            if (Shown.TryGetValue(_pos, out var lamp) && lamp == this)
                Shown.Remove(_pos);
        }

        private void Update()
        {
            if (Time.time < _next)
                return;
            _next = Time.time + SecondsBetween;
            Light();
        }

        private void Light()
        {
            var readings = PowerFeed.Get(_pos);
            int lit = -1, bars = 0;
            if (readings != null && readings.Length > 0)
            {
                var worst = readings[0].Level;
                // An urgent one blinks, which is noticed from the corner of the eye.
                if (worst != PowerLevel.Critical || (int)(Time.time / SecondsLit) % 2 == 0)
                    lit = (int)worst;
                var stored = readings.Where(r => r.Percent >= 0 && r.State != PowerState.NoParts).ToArray();
                bars = stored.Length > 0 ? Mathf.CeilToInt(stored.Min(r => r.Percent) / 100f * Bars)
                    : readings.Any(r => r.State == PowerState.Running) ? Bars : 0;
            }
            for (int i = 0; i < _lamps.Length; i++)
                Set(_lamps[i], i == lit);
            for (int i = 0; i < _bars.Length; i++)
                Set(_bars[i], i < bars);
        }

        // The game hides models by their renderers, so the parts are switched as a whole.
        private static void Set(GameObject part, bool on)
        {
            if (part.activeSelf != on)
                part.SetActive(on);
        }
    }
}
