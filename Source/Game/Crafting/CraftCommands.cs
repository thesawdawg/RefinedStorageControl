using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Game.Topology;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.Crafting
{
    // `rsc craft jobs`: what terminal crafting is doing right now (host only).
    internal static class CraftCommands
    {
        public const string Usage =
            "rsc craft jobs - terminal crafting: countdowns, queued jobs, items waiting, keepalive and banked XP\n"
            + "rsc craft stations - the machines that each terminal reaches: fire, fuel, smelting, Auto-off and finished items";

        public static void Dispatch(List<string> args)
        {
            if (!ConnectionManager.Instance.IsServer)
            {
                Say("rejected: craft commands are host/server only");
                return;
            }
            var store = CraftFile.Store;
            if (store == null)
            {
                Say("no craft job store (no game running?)");
                return;
            }
            if (args.Count == 1 && args[0].ToLowerInvariant() == "stations")
            {
                foreach (var terminal in StationControl.Terminals.ToList())
                    Say(Describe(terminal, StationControl.Run(terminal, new StationRequest(), station => false)));
                return;
            }
            if (args.Count != 1 || args[0].ToLowerInvariant() != "jobs")
            {
                Say(Usage);
                return;
            }
            foreach (string line in CraftService.Report())
                Say(line);
        }

        private static string Describe(Vector3i terminal, StationView view) =>
            "terminal " + terminal.x + " " + terminal.y + " " + terminal.z + (view.Ready ? " ready" : " not ready: " + view.Message)
            + ", stations=" + view.Stations.Length + ":" + string.Concat(view.Stations.Select(Describe));

        private static string Describe(StationRow row)
        {
            var te = GameManager.Instance.World.GetTileEntity(NetworkReach.Place(row.Id)) as TileEntityWorkstation;
            int finished = te == null ? row.Reading.Ready : Sum(te.Output);
            int Sum(IEnumerable<ItemStack> stacks) => stacks.Where(s => s != null && !s.IsEmpty()).Sum(s => s.count);
            return " [" + row.Reading.Block + " | " + (row.Burns ? "on" : "off") + " | " + row.Reading.State + " | fuel " + row.Reading.Fuel
                + (row.CanSmelt && te != null ? " | smelting " + (row.Smelts ? "on" : "off") + " raw " + Sum(te.Input.Take(te.InputSlotCount))
                    + " melted " + Sum(te.Input.Skip(te.InputSlotCount)) : "") + " | auto-off " + (row.AutoOff ? "on" : "off") + (finished > 0 ? " | finished " + finished : "") + "]";
        }

        public static string Where(long key)
        {
            PositionKey.Unpack(key, out int x, out int y, out int z);
            return x + " " + y + " " + z;
        }

        private static void Say(string line) => SdtdConsole.Instance.Output("[RSC] " + line);
    }
}
