using System;
using System.Collections.Generic;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// Colors the buttons of a window that stand for what is chosen now, such as the open tab. The game's own mark is hardly darker than
    /// a normal button, and greying the chosen one out makes it look as if it did not work.
    /// </summary>
    internal sealed class ChosenButtons
    {
        /// <summary>The color of whatever is chosen, for rows and cells that take it from a binding.</summary>
        public const string BackText = "40,108,172,255";
        private static readonly Color Back = new Color32(40, 108, 172, 255);
        private readonly List<(XUiV_Button Button, Func<bool> Chosen)> _buttons = new List<(XUiV_Button, Func<bool>)>();

        /// <summary>Adds a button. One that the window does not have is left out.</summary>
        /// <param name="window">The window.</param>
        /// <param name="id">The button's name.</param>
        /// <param name="chosen">Whether it stands for what is chosen now.</param>
        public void Add(XUiController window, string id, Func<bool> chosen)
        {
            if (!(window.GetChildById(id) is XUiC_SimpleButton button))
                return;
            button.Button.SelectedSpriteName = "menu_empty";
            button.Button.SelectedSpriteColor = Back;
            _buttons.Add((button.Button, chosen));
        }

        /// <summary>Brings all marks up to date. Cheap enough for every frame: a button only changes when its mark does.</summary>
        public void Refresh()
        {
            foreach (var (button, chosen) in _buttons)
                button.Selected = chosen();
        }
    }
}
