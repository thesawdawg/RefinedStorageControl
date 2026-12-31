using System;
using RefinedStorageControl.Game.Blocks;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>What a Power Alerter watches, and when it warns.</summary>
    [Preserve]
    public class XUiC_RscPower : XUiController
    {
        private const string GroupName = "rscPower";
        private static Vector3i _pendingPos;
        private Vector3i _pos;
        private PowerReading[] _readings = new PowerReading[0];
        private PowerLimits _limits;
        private bool _mayChange;
        private float _next;

        /// <summary>Opens the window for one alerter.</summary>
        public static void Open(EntityPlayerLocal player, Vector3i pos)
        {
            _pendingPos = pos;
            LocalPlayerUI.GetUIForPlayer(player).windowManager.Open(GroupName, true);
        }

        public override void Init()
        {
            base.Init();
            Button("percentLess", limits => limits.WithPercentStep(-1));
            Button("percentMore", limits => limits.WithPercentStep(1));
            Button("timeLess", limits => limits.WithTimeStep(-1));
            Button("timeMore", limits => limits.WithTimeStep(1));
        }

        public override void OnOpen()
        {
            base.OnOpen();
            _pos = _pendingPos;
            Refresh();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (!IsOpen || Time.realtimeSinceStartup < _next)
                return;
            if (GameManager.Instance.World.GetBlock(_pos).Block is BlockRscPowerAlerter)
                Refresh();
            else
                xui.playerUI.windowManager.Close(GroupName);
        }

        private void Refresh()
        {
            _next = Time.realtimeSinceStartup + 0.5f;
            _readings = PowerFeed.Get(_pos) ?? new PowerReading[0];
            _limits = BlockRscPowerAlerter.LimitsOf(GameManager.Instance.World.GetBlock(_pos));
            _mayChange = BlockRscPowerAlerter.MayChange(_pos);
            RefreshBindings();
        }

        private void Button(string id, Func<PowerLimits, PowerLimits> change)
        {
            if (GetChildById(id) is XUiC_SimpleButton button)
                button.OnPressed += (sender, mouse) =>
                {
                    if (BlockRscPowerAlerter.MayChange(_pos))
                        BlockRscPowerAlerter.SetLimits(_pos, change(BlockRscPowerAlerter.LimitsOf(GameManager.Instance.World.GetBlock(_pos))));
                    Refresh();
                };
        }

        public override bool GetBindingValueInternal(ref string value, string name)
        {
            switch (name)
            {
                case "percent": value = _limits.Percent == 0 ? Localization.Get("rscPowerNever") : _limits.Percent + "%"; return true;
                case "time": value = _limits.Minutes == 0 ? Localization.Get("rscPowerNever") : PowerText.Time(_limits.Minutes); return true;
                case "maychange": value = _mayChange.ToString(); return true;
                case "hint": value = Localization.Get(_mayChange ? "rscPowerHint" : "rscPowerLocked"); return true;
                case "nosource": value = (_readings.Length == 0).ToString(); return true;
            }
            // source0 to source5, and so on for each part of a row
            if (name.Length > 1 && char.IsDigit(name[name.Length - 1]))
            {
                int row = name[name.Length - 1] - '0';
                bool used = row < _readings.Length;
                switch (name.Substring(0, name.Length - 1))
                {
                    case "source": value = used ? PowerText.Title(_readings[row]) : ""; return true;
                    case "left": value = used ? (PowerText.Percent(_readings[row]) + "   " + PowerText.Rest(_readings[row])).Trim() : ""; return true;
                    case "watts": value = used ? PowerText.Watts(_readings[row]) : ""; return true;
                    case "color": value = !used || _readings[row].Level == PowerLevel.Good ? "235,240,245,255" : _readings[row].Level == PowerLevel.Low ? "255,160,48,255" : "255,90,72,255"; return true;
                }
            }
            return base.GetBindingValueInternal(ref value, name);
        }
    }
}
