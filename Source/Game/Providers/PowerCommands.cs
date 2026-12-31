using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>Console command that tells what the Power Alerters see. It changes nothing.</summary>
    internal static class PowerCommands
    {
        public const string Usage = "rsc power list - Power Alerters, when they warn, what they watch and what is lit on them (host)";

        /// <summary>Runs the command.</summary>
        /// <param name="args">What follows "rsc power".</param>
        public static void Dispatch(List<string> args)
        {
            if (args.Count != 1 || args[0] != "list")
            {
                SdtdConsole.Instance.Output(Usage);
                return;
            }
            var alerters = PowerWatch.Alerters.ToList();
            foreach (var pos in alerters)
            {
                var limits = PowerWatch.LimitsOf(pos);
                Say("alerter " + pos.x + " " + pos.y + " " + pos.z + " warns below " + limits.Percent + "% or " + limits.Minutes + " min, shows "
                    + (UI.PowerLamp.At(pos) ?? "nothing (not displayed)") + ":" + string.Concat(PowerWatch.Of(pos).Select(Describe)));
            }
            Say("total alerters=" + alerters.Count);
        }

        private static string Describe(PowerReading r) => " [" + UI.PowerText.Title(r) + " | " + r.State + " | " + r.Level + " | " + r.Percent + "% | "
            + r.Used + "/" + r.Output + " W | " + r.Minutes + " min]";

        private static void Say(string message) => SdtdConsole.Instance.Output("[RSC power] " + message);
    }
}
