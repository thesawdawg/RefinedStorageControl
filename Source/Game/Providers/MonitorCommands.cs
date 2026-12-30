using System.Collections.Generic;
using System.Linq;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>Console command that tells what the monitors nearby show. It changes nothing.</summary>
    internal static class MonitorCommands
    {
        public const string Usage = "rsc monitor list - loaded monitors, their page and the text on their screens, and the cameras that were shown";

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
            foreach (var feed in UI.CameraFeeds.All)
            {
                var head = UI.CameraHead.At(feed.Key);
                Say("camera " + feed.Key.x + " " + feed.Key.y + " " + feed.Key.z + (head != null ? " live yaw=" + head.GetYaw() + " pitch=" + head.GetPitch() : " away")
                    + " wanted=" + (feed.Value.WantedUntil > UnityEngine.Time.time) + " pictures=" + feed.Value.Count
                    + " size=" + feed.Value.Size.x + "x" + feed.Value.Size.y);
            }
            Say("total monitors=" + monitors.Count);
        }

        private static void Say(string message) => SdtdConsole.Instance.Output("[RSC monitor] " + message);
    }
}
