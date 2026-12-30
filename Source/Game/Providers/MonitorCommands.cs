using System.Collections.Generic;
using System.Linq;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>Console command that tells what the monitors nearby show. It changes nothing.</summary>
    internal static class MonitorCommands
    {
        public const string Usage = "rsc monitor list - loaded monitors, their page and the text on their screens";

        /// <summary>Runs the command.</summary>
        /// <param name="args">What follows "rsc monitor".</param>
        public static void Dispatch(List<string> args)
        {
            if (args.Count != 1 || args[0] != "list")
            {
                SdtdConsole.Instance.Output(Usage);
                return;
            }
            var monitors = MonitorService.Monitors.ToList();
            foreach (var pos in monitors)
            {
                var group = Blocks.MonitorWall.GroupOf(pos);
                Say("monitor " + pos.x + " " + pos.y + " " + pos.z + " page=" + Blocks.BlockRscMonitor.PageOf(GameManager.Instance.World.GetBlock(pos))
                    + " state=" + (UI.MonitorFeed.Get(group)?.State.ToString() ?? "none") + (group.Joined ? " joined=" + group.Width + "x" + group.Height : "")
                    + " screen=" + (group.Leader != pos ? "drawn by " + group.Leader.x + " " + group.Leader.y + " " + group.Leader.z
                        : UI.MonitorScreen.TextAt(pos) ?? "not displayed"));
            }
            Say("total monitors=" + monitors.Count);
        }

        private static void Say(string message) => SdtdConsole.Instance.Output("[RSC monitor] " + message);
    }
}
