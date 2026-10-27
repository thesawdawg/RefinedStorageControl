using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscTransferResult : XUiController
    {
        private static string _pending = "";
        private string _details = "";
        public static void Open(EntityPlayerLocal player, string details)
        {
            _pending = details ?? "";
            LocalPlayerUI.GetUIForPlayer(player).windowManager.Open("rscTransferResult", true);
        }
        public override void OnOpen() { base.OnOpen(); _details = _pending; RefreshBindings(); }
        public override void OnClose() { _details = ""; _pending = ""; base.OnClose(); }
        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            if (bindingName == "transferresult") { value = _details; return true; }
            return base.GetBindingValueInternal(ref value, bindingName);
        }
    }
}
