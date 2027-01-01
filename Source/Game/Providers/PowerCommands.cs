using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>Console command that tells what the Power Alerters see. It changes nothing.</summary>
    internal static class PowerCommands
    {
        public const string Usage = "rsc power list - Power Alerters, when they warn, what they watch and what is lit on them (host)\n"
            + "rsc power traps - the powered traps on the wires of each Power Alerter's sources (host)\n"
            + "rsc power panels - what each Power Panel reaches, its groups and what is on (host)";

        /// <summary>Runs the command.</summary>
        /// <param name="args">What follows "rsc power".</param>
        public static void Dispatch(List<string> args)
        {
            if (args.Count != 1 || (args[0] != "list" && args[0] != "traps" && args[0] != "panels"))
            {
                SdtdConsole.Instance.Output(Usage);
                return;
            }
            if (args[0] == "panels")
            {
                foreach (var pos in PowerSwitchboard.Panels)
                    Describe(pos, PowerSwitchboard.Run(pos, new PanelRequest(), device => false));
                return;
            }
            var alerters = PowerWatch.Alerters.ToList();
            if (args[0] == "traps")
            {
                foreach (var pos in alerters)
                {
                    var traps = TrapReading.Sort(TrapWatch.Of(new[] { pos }));
                    Say("alerter " + pos.x + " " + pos.y + " " + pos.z + " traps=" + traps.Length + ":" + string.Concat(traps.Select(Describe)));
                }
                return;
            }
            foreach (var pos in alerters)
            {
                var limits = PowerWatch.LimitsOf(pos);
                Say("alerter " + pos.x + " " + pos.y + " " + pos.z + " warns below " + limits.Percent + "% or " + limits.Minutes + " min, shows "
                    + (UI.PowerLamp.At(pos) ?? "nothing (not displayed)") + ":" + string.Concat(PowerWatch.Of(pos).Select(Describe)));
            }
            Say("total alerters=" + alerters.Count);
        }

        private static void Describe(Vector3i pos, PanelView view)
        {
            Say("panel " + pos.x + " " + pos.y + " " + pos.z + (view.Ready ? " ready, " + (view.Night ? "night" : "day") : " not ready: " + view.Message)
                + ", devices=" + view.Devices.Length + ":" + string.Concat(view.Devices.Select(d => " [" + d.Block + " | " + (d.On ? "on" : "off") + " | " + (d.Fire?.State.ToString() ?? d.State.ToString())
                    + " | group " + (view.Groups.FirstOrDefault(g => g.Id == d.Group)?.Name ?? "-") + (d.FeedsUs ? " | feeds us" : "")
                    // The game's own mark, next to what the mod worked out.
                    + (d.Fire != null ? Describe(d.Fire, new Vector3i(d.X, d.Y, d.Z)) : Topology.ServerTopology.PowerItemAt(new Vector3i(d.X, d.Y, d.Z))?.IsPowered == true ? " | live]" : " | dead]"))));
            foreach (var group in view.Groups)
                Say("group " + group.Name + " " + group.Mode + " on=" + view.Devices.Count(d => d.Group == group.Id && d.On) + "/" + view.Devices.Count(d => d.Group == group.Id));
        }

        private static string Describe(PanelFire fire, Vector3i pos)
        {
            var te = GameManager.Instance.World.GetTileEntity(pos) as TileEntityWorkstation;
            int Sum(IEnumerable<ItemStack> stacks) => stacks.Where(s => s != null && !s.IsEmpty()).Sum(s => s.count);
            return " | fuel " + fire.Fuel + (fire.CanSmelt && te != null ? " | smelting " + (fire.Smelts ? "on" : "off") + " raw " + Sum(te.Input.Take(te.InputSlotCount))
                + " melted " + Sum(te.Input.Skip(te.InputSlotCount)) : "") + " | auto-off " + (fire.AutoOff ? "on" : "off") + "]";
        }

        private static string Describe(PowerReading r) => " [" + UI.PowerText.Title(r) + " | " + r.State + " | " + r.Level + " | " + r.Percent + "% | "
            + r.Used + "/" + r.Output + " W | " + r.Minutes + " min]";

        private static string Describe(TrapReading t) => " [" + UI.TrapText.Title(t) + " | " + t.State + " | " + t.Level + " | " + t.Health + "% | "
            + t.Ammo + " shots | " + t.X + " " + t.Y + " " + t.Z + "]";

        private static void Say(string message) => SdtdConsole.Instance.Output("[RSC power] " + message);
    }
}
