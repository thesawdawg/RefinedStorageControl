using HarmonyLib;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// Moves the game's "press E" text out of the way while the player looks at a monitor. The game writes it large and
    /// just above the crosshair, which is across the very screen that the player is reading. For a monitor it is small and
    /// just above the toolbelt; for everything else it stays as the game, or another mod, placed it.
    /// </summary>
    [HarmonyPatch(typeof(XUiC_InteractionPrompt), nameof(XUiC_InteractionPrompt.SetText))]
    internal static class MonitorPrompt
    {
        private const float Scale = 0.65f;
        /// <summary>Height above the lower edge of the screen, in the units of the game's windows.</summary>
        private const int AboveEdge = 116;
        private static string _lowered;
        private static XUiView _window;
        private static Vector2i _home;
        private static Vector3 _homeScale;

        /// <summary>Asks for the lower place for a text.</summary>
        /// <param name="text">The text that a monitor is about to show.</param>
        public static void Lower(string text) => _lowered = text;

        private static void Postfix(LocalPlayerUI _playerUi, string _text)
        {
            // An empty text closes the window. Moving it then would make it jump while it fades.
            if (string.IsNullOrEmpty(_text) || _playerUi == null || _playerUi.xui == null)
                return;
            var window = _playerUi.xui.FindWindowGroupByName(XUiC_InteractionPrompt.ID)?.GetChildByType<XUiC_InteractionPrompt>()?.ViewComponent;
            if (window?.UiTransform == null)
                return;
            if (window != _window)
            {
                _window = window;
                _home = window.Position;
                _homeScale = window.UiTransform.localScale;
            }
            bool lower = _text == _lowered;
            window.Position = lower ? new Vector2i(_home.x, LowerEdge(_playerUi.xui, window.UiTransform.parent) + AboveEdge) : _home;
            window.UiTransform.localScale = lower ? _homeScale * Scale : _homeScale;
            window.TryUpdatePosition();
        }

        private static int LowerEdge(XUi xui, Transform parent) =>
            Mathf.RoundToInt(parent.InverseTransformPoint(xui.GetAnchor(UIAnchor.Side.Bottom).transform.position).y);
    }
}
