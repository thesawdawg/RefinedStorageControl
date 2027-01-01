using RefinedStorageControl.Logistics;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The Beacon-Pad's window: choose a dock, pick items from its storage and call its drone. It is the dock
    /// window's logic with another layout and no tabs.
    /// </summary>
    [Preserve]
    public class XUiC_RscBeacon : XUiC_RscDock
    {
        private const string BeaconGroup = "rscBeacon";

        /// <summary>Opens the window for one pad.</summary>
        public static new void Open(EntityPlayerLocal player, Vector3i pos) => Open(player, pos, BeaconGroup);

        public override void Init()
        {
            base.Init();
            Button("callDrone", () => Send(new DockRequest { Action = DockAction.Call }));
            Button("sendHome", () => Send(new DockRequest { Action = DockAction.SendHome, Id = View.Shipment }));
            Button("openBox", () =>
            {
                var pos = Pos;
                xui.playerUI.windowManager.Close(BeaconGroup);
                Blocks.BlockRscBeacon.OpenBox(Player, pos);
            });
        }

        protected override void ClickRoute(DockRow row) => Send(ForRow(DockList.Routes, row, beacon: true));

        protected override bool IsChosen(DockRow row) => row.Marked;

        protected override string RouteText(DockRow row) => (row.Marked ? "[x] " : "[ ] ") + TwoLines(row);

        public override bool GetBindingValueInternal(ref string value, string name)
        {
            switch (name)
            {
                case "canCall": value = View.CanCall.ToString(); return true;
                case "canSendHome": value = View.CanSendHome.ToString(); return true;
                case "callText": value = Localization.Get(View[DockList.Bay].Total > 0 ? "rscBeaconCall" : "rscBeaconCallEmpty"); return true;
                case "showPad": value = View.Available.ToString(); return true;
            }
            return base.GetBindingValueInternal(ref value, name);
        }
    }
}
