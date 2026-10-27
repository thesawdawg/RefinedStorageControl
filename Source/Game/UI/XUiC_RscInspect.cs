using System;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.Game.Topology;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    [Preserve]
    public class XUiC_RscInspect : XUiController
    {
        public new const string WindowGroup = "rscInspect";
        private static Vector3i _pendingPos;
        private static XUiC_RscInspect _active;
        private static int _sequence;
        private Vector3i _pos;
        private int _request;
        private DeviceInspection _view = new DeviceInspection();
        private XUiC_TextInput _name;
        private bool _setName;
        private bool _aliases;
        private int _aliasIndex;

        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pendingPos = pos;
            LocalPlayerUI.GetUIForPlayer(player).windowManager.Open(WindowGroup, true);
        }

        public override void Init()
        {
            base.Init();
            _name = GetChildById("deviceName") as XUiC_TextInput;
            Button("btnRefresh", () => Request(0));
            Button("btnRename", () => Request(1));
            Button("btnDefaultName", () => Request(2));
            Button("btnAliasMode", () => { _aliases = !_aliases; _aliasIndex = 0; _setName = true; Request(0); });
            Button("btnAliasPrev", () => MoveAlias(-1));
            Button("btnAliasNext", () => MoveAlias(1));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _active = this; _pos = _pendingPos; _aliases = false; _aliasIndex = 0;
            _view = new DeviceInspection { Status = "Requesting device status..." };
            if (_name != null) _name.Text = "";
            _setName = true;
            Request(0);
        }

        public override void OnClose()
        {
            if (_active == this) _active = null;
            base.OnClose();
        }

        private void Request(int action)
        {
            _request = ++_sequence;
            if (action != 0) _setName = true;
            var player = xui.playerUI.entityPlayer;
            if (ConnectionManager.Instance.IsServer)
            {
                var user = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId;
                Accept(_request, _aliases ? Providers.ContainerAliasService.Build(player, user, _pos, _aliasIndex, action, _name?.Text, _view.AliasToken)
                    : DeviceInspection.Build(player, user, _pos, action, _name?.Text));
            }
            else ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscInspect>()
                .Setup(_pos, _request, action, _name?.Text, _aliases, _aliasIndex, _view.AliasToken));
        }

        internal static void Accept(int request, DeviceInspection view)
        {
            var target = _active;
            if (target == null || target._request != request) return;
            if (target._aliases && target._view.AliasToken != view.AliasToken) target._setName = true;
            target._view = view;
            if (target._setName && target._name != null)
            { target._name.Text = view.Label; target._setName = false; }
            target.RefreshBindings();
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "title": value = _view.Title; return true;
                case "devicestatus": value = _view.Status; return true;
                case "details": value = _view.Details; return true;
                case "message": value = _view.Message; return true;
                case "hasaliases": value = (_aliases || _view.AliasCount > 0).ToString(); return true;
                case "aliaspaging": value = (_aliases && _view.AliasCount > 1).ToString(); return true;
                case "aliasmodebtn": value = Localization.Get(_aliases ? "rscBackDevice" : "rscContainerAliases"); return true;
                case "canrename": value = _view.CanRename.ToString(); return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        private void MoveAlias(int delta)
        {
            int count = Math.Max(1, _view.AliasCount);
            _aliasIndex = (_aliasIndex + delta + count) % count;
            _setName = true; Request(0);
        }

        private void Button(string id, Action action)
        {
            var child = GetChildById(id);
            if (child is XUiC_SimpleButton simple) simple.OnPressed += (sender, button) => action();
            else if (child != null) child.OnPress += (sender, button) => action();
        }
    }
}
