using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Logistics;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// `rsc dock ...`: the dock window as text, for the host's console and the scripted game tests. It uses
    /// the same service, reach and permission checks as the window.
    /// </summary>
    internal static class DockCommands
    {
        public const string Usage =
            "rsc dock list - all docks and flights (host only)\n" +
            "rsc dock marks - the dock waypoints on your map\n" +
            "rsc dock <x y z> show - what the dock window shows\n" +
            "rsc dock <x y z> open [send|receive|setup] - open the dock window\n" +
            "rsc dock <x y z> <stock|bay|buffer|routes|sources|people|saved> <row> [amount] - click that row\n" +
            "rsc dock <x y z> <search|rename> <text> - find stock, or name the dock\n" +
            "rsc dock <x y z> <unloadall|cancel|recall|recover> - press that button\n" +
            "Beacon-Pads take the same commands: routes <row> picks a dock, stock/bay/saved edit the order, and\n" +
            "rsc dock <x y z> <call|sendhome|take> - call the drone, end its wait, or pick the pad up";

        public static void Dispatch(List<string> args, CommandSenderInfo sender)
        {
            if (!ConnectionManager.Instance.IsServer || !sender.IsLocalGame)
            {
                Say("rejected: dock commands run on the host only");
                return;
            }
            if (args.Count == 1 && args[0] == "list")
                List();
            else if (args.Count == 1 && args[0] == "marks")
                Marks();
            else if (args.Count >= 4 && int.TryParse(args[0], out int x) && int.TryParse(args[1], out int y) && int.TryParse(args[2], out int z))
                Run(new Vector3i(x, y, z), args[3].ToLowerInvariant(), args.GetRange(4, args.Count - 4));
            else
                SdtdConsole.Instance.Output(Usage);
        }

        private static void Say(string message)
        {
            SdtdConsole.Instance.Output("[RSC dock] " + message);
            RscLog.Out("dock " + message);
        }

        private static void Marks()
        {
            var lines = UI.DockWaypoints.Describe().ToList();
            lines.ForEach(Say);
            Say("total waypoints=" + lines.Count);
        }

        private static void List()
        {
            var store = LogisticsFile.Store;
            if (store == null)
            {
                Say("not ready");
                return;
            }
            foreach (var d in store.Docks)
                Say("dock id=" + d.Id + " at " + DockService.Position(d) + " present=" + d.Present + " powered=" + DockService.Powered(d)
                    + " bay=" + d.Staging.Units + " buffer=" + d.Buffer.Units + " note=" + DockService.StoreNote(d.Id));
            foreach (var s in store.Shipments)
                Say("flight id=" + s.Id + " phase=" + s.Phase + " remaining=" + Math.Ceiling(s.Remaining) + " cargo=" + s.Cargo.Units
                    + " delivered=" + s.Delivered + "/" + s.Sent + " " + store.Waiting(s));
            foreach (var b in store.Beacons)
                Say("pad id=" + b.Id + " at " + BeaconService.Position(b) + " present=" + b.Present + " busy=" + (store.VisitorOf(b.Id) != null));
            Say("total docks=" + store.Docks.Count() + " flights=" + store.Shipments.Count());
        }

        private static DockView Ask(Vector3i pos, DockRequest request) =>
            DockEditorService.Handle(GameManager.Instance.World.GetPrimaryPlayer(), Platform.PlatformManager.InternalLocalUserIdentifier,
                pos, DiskFile.Store?.WorldId ?? Guid.Empty, request);

        private static void Run(Vector3i pos, string verb, List<string> rest)
        {
            var view = Ask(pos, new DockRequest());
            bool beacon = GameManager.Instance.World.GetBlock(pos).Block is Blocks.BlockRscBeacon;
            DockRequest request = null;
            switch (verb)
            {
                case "show": request = new DockRequest(); break;
                case "open":
                    if (beacon)
                        UI.XUiC_RscBeacon.Open(GameManager.Instance.World.GetPrimaryPlayer(), pos);
                    else
                        UI.XUiC_RscDock.Open(GameManager.Instance.World.GetPrimaryPlayer(), pos);
                    if (rest.Count > 0)
                        UI.XUiC_RscDock.SelectTab(rest[0]);
                    Say("window opened");
                    return;
                case "take" when beacon:
                    Blocks.BlockRscBeacon.PickUp(GameManager.Instance.World.GetPrimaryPlayer(), pos);
                    Say("picking up");
                    return;
                case "search": request = new DockRequest { Search = string.Join(" ", rest) }; break;
                case "rename": request = new DockRequest { Action = DockAction.Rename, Text = string.Join(" ", rest) }; break;
                case "unloadall": request = new DockRequest { Action = DockAction.UnloadAll }; break;
                case "cancel": request = new DockRequest { Action = DockAction.Cancel, Id = view.Shipment }; break;
                case "recall": request = new DockRequest { Action = DockAction.Recall, Id = view.Shipment }; break;
                case "call": request = new DockRequest { Action = DockAction.Call }; break;
                case "sendhome": request = new DockRequest { Action = DockAction.SendHome, Id = view.Shipment }; break;
                case "recover": request = new DockRequest { Action = DockAction.Recover }; break;
                default:
                    if (Enum.TryParse(verb, true, out DockList list) && rest.Count > 0 && int.TryParse(rest[0], out int row))
                    {
                        if (row < 0 || row >= view[list].Rows.Length)
                        {
                            Say("rejected: no row " + row + " in " + verb + " " + view.Message);
                            return;
                        }
                        request = UI.XUiC_RscDock.ForRow(list, view[list].Rows[row], beacon);
                        if (rest.Count > 1 && int.TryParse(rest[1], out int amount))
                            request.Count = amount;
                    }
                    break;
            }
            if (request == null)
            {
                SdtdConsole.Instance.Output(Usage);
                return;
            }
            view = Ask(pos, request);
            Say(verb + ": " + (view.Message.Length > 0 ? view.Message : "ok"));
            Say(view.Name + " | " + view.Status + " | " + view.Courier + " | " + view.Incoming);
            foreach (DockList kind in Enum.GetValues(typeof(DockList)))
                for (int i = 0; i < view[kind].Rows.Length; i++)
                    Say("  " + kind.ToString().ToLowerInvariant() + " " + i + (view[kind].Rows[i].Marked ? " [x] " : " ") + view[kind].Rows[i].Label
                        + (kind == DockList.Routes ? "  |  " + view[kind].Rows[i].Text : ""));
        }
    }
}
