using System;
using System.Globalization;
using RefinedStorageControl.View;
using UnityEngine;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    // One item cell in a terminal grid (XML: controller="RefinedStorageControl.Game.UI.RscCell,
    // RefinedStorageControl"). Display only; the owning window decides what a
    // click does through the Clicked event.
    [Preserve]
    public class XUiC_RscCell : XUiController
    {
        private ItemValue _item;
        private int _count;
        private bool _locked;
        private bool _visible = true;
        private int _type;
        private bool _recipe;   // terminal craft mode: count is crafts possible, shown even at 0
        private bool _selected;
        private int _quality;
        private float _durability = -1f;

        public int Index { get; set; }

        private bool _favorite;

        public bool Favorite
        {
            get => _favorite;
            set
            {
                if (_favorite == value)
                    return;
                _favorite = value;
                IsDirty = true;
            }
        }

        /// <summary>For a list of kinds of items: the icon counts as filled without any stock, and the tooltip is only the name.</summary>
        public bool KindOnly { get; set; }

        public event Action<XUiC_RscCell, StackClick> Clicked;

        public override void Init()
        {
            base.Init();
            OnPress += (sender, button) => Clicked?.Invoke(this, StackClick.Stack);
            OnRightPress += (sender, button) => Clicked?.Invoke(this, InputUtils.ShiftKeyPressed ? StackClick.Half : StackClick.One);
            IsDirty = true;
        }

        public void Set(ItemValue item, int count, bool locked, bool visible = true, bool recipe = false, bool selected = false)
        {
            bool showMetadata = item != null && !item.IsEmpty() && count > 0 && !recipe;
            int quality = showMetadata && item.HasQuality ? item.Quality : 0;
            float durability = -1f;
            if (showMetadata && item.MaxUseTimesUI > 0)
                durability = Mathf.Clamp01((item.MaxUseTimes - item.UseTimes) / item.MaxUseTimesUI);

            if (ReferenceEquals(item, _item) && count == _count && locked == _locked && visible == _visible
                && recipe == _recipe && selected == _selected && (item == null || item.type == _type)
                && quality == _quality && durability == _durability)
                return; // unchanged; skip the binding refresh
            _type = item?.type ?? 0;
            _item = item;
            _count = count;
            _locked = locked;
            _recipe = recipe;
            _selected = selected;
            _quality = quality;
            _durability = durability;
            if (_visible != visible)
            {
                _visible = visible;
                ViewComponent.IsVisible = visible;
            }
            IsDirty = true;
        }

        public override void Update(float _dt)
        {
            if (IsDirty)
            {
                RefreshBindings();
                IsDirty = false;
            }
            base.Update(_dt);
        }

        private bool HasItem => _item != null && !_item.IsEmpty() && (_count > 0 || _recipe || KindOnly);

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "hasitem":
                    value = HasItem.ToString();
                    return true;
                case "itemicon":
                    value = HasItem ? _item.ItemClass.GetIconName() : "";
                    return true;
                case "itemiconcolor":
                    value = !HasItem ? "255,255,255,255"
                        : _recipe && _count == 0 ? "255,255,255,80"
                        : Rgba(_item.ItemClass.GetIconTint(_item));
                    return true;
                case "itemcount":
                    value = HasItem && (_count > 1 || _recipe) ? Short(_count) : "";
                    return true;
                case "hasquality":
                    value = (_quality > 0).ToString();
                    return true;
                case "itemquality":
                    value = _quality > 0 ? _quality.ToString(CultureInfo.InvariantCulture) : "";
                    return true;
                case "qualitycolor":
                    value = Rgba(QualityInfo.GetQualityColor(_quality));
                    return true;
                case "hasdurability":
                    value = (_durability >= 0f).ToString();
                    return true;
                case "durabilityfill":
                    value = Mathf.Max(0f, _durability).ToString(CultureInfo.InvariantCulture);
                    return true;
                case "locked":
                    value = _locked.ToString();
                    return true;
                case "isfavorite":
                    value = (_favorite && HasItem).ToString();
                    return true;
                case "bgcolor":
                    value = _selected ? ChosenButtons.BackText : _locked ? "60,45,30,255" : "40,40,40,255";
                    return true;
                case "tooltip":
                    value = HasItem && KindOnly ? _item.ItemClass.GetLocalizedItemName()
                        : HasItem && _recipe
                        ? _item.ItemClass.GetLocalizedItemName() + ": can craft " + _count
                        : HasItem
                        ? _item.ItemClass.GetLocalizedItemName() + " x" + _count
                          + (_quality > 0 ? " (Q" + _quality + ")" : "")
                          + (_durability >= 0f ? " · Durability " + _durability.ToString("P0", CultureInfo.CurrentCulture) : "")
                        : "";
                    return true;
            }
            return base.GetBindingValueInternal(ref value, bindingName);
        }

        private static string Rgba(Color c)
        {
            Color32 c32 = c;
            return c32.r + "," + c32.g + "," + c32.b + "," + c32.a;
        }

        private static string Short(int count) =>
            count >= 100000 ? (count / 1000) + "k" : count.ToString();
    }
}
