using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Providers;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>The newest report for each monitor near the local player, from the host or this very game.</summary>
    internal static class MonitorFeed
    {
        private static readonly Dictionary<Vector3i, MonitorReport> Latest = new Dictionary<Vector3i, MonitorReport>();

        /// <summary>Keeps a report.</summary>
        public static void Accept(Vector3i pos, MonitorReport report) => Latest[pos] = report;

        /// <summary>Drops the report of a monitor that is gone.</summary>
        public static void Forget(Vector3i pos) => Latest.Remove(pos);

        /// <summary>Returns the newest report, or null before the first one.</summary>
        public static MonitorReport Get(Vector3i pos) => Latest.TryGetValue(pos, out var report) ? report : null;

        /// <summary>Forgets the current world.</summary>
        public static void Reset() => Latest.Clear();
    }

    /// <summary>The picture on a monitor block. Added to the block's pooled model the first time it is shown.</summary>
    internal sealed class MonitorScreen : MonoBehaviour
    {
        private const float SecondsBetween = 0.2f;
        private const float Left = 5, Right = 95, Wide = Right - Left;
        private static readonly Color White = new Color(0.93f, 0.96f, 1f), Grey = new Color(0.55f, 0.62f, 0.7f),
            Steel = new Color(0.45f, 0.6f, 0.75f), Line = ScreenPainter.Dim(Steel, 0.35f), Cyan = Hex(0x3FC4F0), Violet = Hex(0xD468E0), Amber = Hex(0xFFA030),
            Green = Hex(0x58E068), Red = Hex(0xFF5A48);
        private static readonly Dictionary<Vector3i, MonitorScreen> Shown = new Dictionary<Vector3i, MonitorScreen>();

        private ScreenPainter _painter;
        private Transform _screen;
        private Vector3i _pos;
        private MonitorReport _report;
        private MonitorPage _page;
        private bool _stale;
        private float _next;

        /// <summary>Shows a monitor's picture on its model.</summary>
        /// <param name="root">The block's model, or null when it is not displayed.</param>
        /// <param name="pos">The block's position.</param>
        public static void Show(Transform root, Vector3i pos)
        {
            var screen = root == null || GameManager.IsDedicatedServer ? null : FindScreen(root);
            if (screen == null)
                return;
            var monitor = root.GetComponent<MonitorScreen>();
            if (monitor == null)
                monitor = root.gameObject.AddComponent<MonitorScreen>();
            monitor.Take(screen, pos);
        }

        /// <summary>Returns the text on a monitor, or null if its model is not displayed.</summary>
        public static string TextAt(Vector3i pos) => Shown.TryGetValue(pos, out var screen) && screen != null ? screen._painter.Written : null;

        private static Transform FindScreen(Transform root) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Screen");

        private static Color Hex(int rgb) => new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        private void Take(Transform screen, Vector3i pos)
        {
            if (_painter == null)
            {
                _screen = screen;
                _painter = new ScreenPainter(screen);
                Font.textureRebuilt += FontChanged;
            }
            _pos = pos;
            _stale = true;
            _next = 0;
            Shown[pos] = this;
        }

        private void OnDisable()
        {
            if (Shown.TryGetValue(_pos, out var screen) && screen == this)
                Shown.Remove(_pos);
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= FontChanged;
            _painter?.Destroy();
        }

        private void FontChanged(Font font)
        {
            if (font == _painter.Font)
                _stale = true;
        }

        private void Update()
        {
            if (Time.time < _next)
                return;
            _next = Time.time + SecondsBetween;
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            bool near = player != null && Vector3.Distance(player.position, _pos.ToVector3()) < MonitorService.Reach;
            if (_screen.gameObject.activeSelf != near)
                _screen.gameObject.SetActive(near);
            if (!near)
                return;
            var report = MonitorFeed.Get(_pos);
            var page = Blocks.BlockRscMonitor.PageOf(GameManager.Instance.World.GetBlock(_pos));
            if (!_stale && report == _report && page == _page)
                return;
            _report = report;
            _page = page;
            Paint();
            // Last: painting itself can move the letters in the font's image, and then the picture is right already.
            _stale = false;
        }

        private static string Say(string key) => Localization.Get("rscMonitor" + key);

        private void Paint()
        {
            bool working = _report != null && (_report.State == MonitorState.Ready || _report.State == MonitorState.Partial);
            if (!working)
                Message(_report == null ? "Starting" : _report.State.ToString(), _report == null ? Grey : Red);
            else
            {
                Header();
                if (_page == MonitorPage.Items)
                    Items();
                else if (_page == MonitorPage.Changes)
                    Changes();
                else
                    Overview();
            }
            _painter.Finish();
        }

        private void Message(string key, Color color)
        {
            _painter.Box(42, 34, 16, 1.2f, color);
            _painter.Text(Say(key), 50, 43, 10, color, TextAlign.Center, Wide);
            _painter.Text(Say(key + "Hint"), 50, 52, 5.5f, Grey, TextAlign.Center, Wide);
        }

        private void Header()
        {
            var color = _page == MonitorPage.Items ? Green : _page == MonitorPage.Changes ? Amber : Cyan;
            _painter.Text(Say("Page" + _page), Left, 7, 9, color, maxWidth: 60);
            int pages = Enum.GetValues(typeof(MonitorPage)).Length;
            for (int i = 0; i < pages; i++)
                _painter.Box(Right - (pages - i) * 4 + 1, 5.6f, 3, 2.6f, i == (int)_page ? color : Line);
            if (_report.State == MonitorState.Partial)
                _painter.Text(Say("NotAll"), Right - pages * 4 - 1, 7, 5, Red, TextAlign.Right, 30);
            _painter.Box(Left, 12, Wide, 0.5f, Line);
        }

        private void Overview()
        {
            _painter.Text(_report.Items.ToString("#,0"), Left, 24, 20, White, maxWidth: 62);
            _painter.Text(Say("Stored"), Left, 35, 5.5f, Grey);
            _painter.Text(_report.Types.ToString("#,0"), Right, 26, 13, White, TextAlign.Right);
            _painter.Text(Say("Kinds"), Right, 35, 5.5f, Grey, TextAlign.Right);
            Capacity(45, Say("Disks") + "  " + _report.Disks, _report.DiskUsed, _report.DiskCapacity, Violet);
            Capacity(62, Say("Boxes") + "  " + _report.Boxes, _report.SlotsUsed, _report.Slots, Amber);
            var tiles = new List<(string Key, string Value, Color Color)>
            {
                ("Devices", _report.Devices.ToString(), White),
                ("Power", _report.Watts > 0 ? _report.Watts + " W" : "-", White),
                ("Locked", _report.Locked.ToString(), _report.Locked > 0 ? Red : White),
            };
            float wide = (Wide - 6) / 3;
            for (int i = 0; i < tiles.Count; i++)
            {
                float x = Left + i * (wide + 3);
                _painter.Box(x, 76, wide, 14, ScreenPainter.Dim(Steel, 0.14f));
                _painter.Text(tiles[i].Value, x + wide / 2, 81, 8, tiles[i].Color, TextAlign.Center, wide - 2);
                _painter.Text(Say(tiles[i].Key), x + wide / 2, 87, 4.5f, Grey, TextAlign.Center, wide - 2);
            }
        }

        private void Capacity(float y, string title, long used, long room, Color color)
        {
            float part = room > 0 ? (float)((double)used / room) : 0;
            // A full store should be noticed from across the room.
            var shown = part >= 0.95f ? Red : color;
            _painter.Text(title, Left, y, 6.5f, shown, maxWidth: 40);
            _painter.Text(room == 0 ? "-" : MonitorReport.Short(used) + " / " + MonitorReport.Short(room) + "   " + Mathf.FloorToInt(part * 100) + "%",
                Right, y, 6.5f, White, TextAlign.Right, 55);
            _painter.Level(Left, y + 4.5f, Wide, 5, part, shown);
        }

        private void Items()
        {
            const float Row = 9.7f;
            long most = _report.Top.Length > 0 ? Math.Max(1, _report.Top[0].Count) : 1;
            for (int i = 0; i < _report.Top.Length; i++)
            {
                float y = 14.2f + i * Row;
                _painter.Box(Left, y, Wide, Row - 1.2f, ScreenPainter.Dim(Green, 0.1f));
                _painter.Box(Left, y, Wide * _report.Top[i].Count / most, Row - 1.2f, ScreenPainter.Dim(Green, 0.34f));
                Item(_report.Top[i], y, Row - 1.2f, MonitorReport.Short(_report.Top[i].Count), White);
            }
            if (_report.Top.Length == 0)
                _painter.Text(Say("Empty"), 50, 50, 7, Grey, TextAlign.Center, Wide);
        }

        private void Item(MonitorLine line, float y, float height, string count, Color color)
        {
            var item = ItemClass.GetItemClass(line.Name);
            if (item != null)
                _painter.Icon(item, Left + 1.5f, y + 0.3f, height - 0.6f);
            _painter.Text(item?.GetLocalizedItemName() ?? line.Name, Left + height + 4, y + height / 2, 6.3f, White, maxWidth: 55);
            _painter.Text(count, Right - 1.5f, y + height / 2, 6.8f, color, TextAlign.Right, 22);
        }

        private void Changes()
        {
            const float Row = 9.4f, Top = 15, Tall = 26;
            Graph(Top, Tall);
            _painter.Text(string.Format(Say("Since"), Math.Max(1, _report.GraphMinutes)), Left, 45, 5, Grey, maxWidth: 60);
            long sum = _report.Graph.Length > 0 ? _report.Items - _report.Graph[0] : 0;
            _painter.Text(Signed(sum), Right, 45, 6, sum < 0 ? Red : sum > 0 ? Green : Grey, TextAlign.Right, 30);
            for (int i = 0; i < _report.Changes.Length && i < 4; i++)
            {
                var line = _report.Changes[i];
                Item(line, 50 + i * Row, Row - 1, Signed(line.Count), line.Count < 0 ? Red : Green);
            }
            if (_report.Changes.Length == 0)
                _painter.Text(Say("NoChange"), 50, 68, 7, Grey, TextAlign.Center, Wide);
        }

        private static string Signed(long number) => (number > 0 ? "+" : "") + MonitorReport.Short(number);

        // The scale runs from the lowest to the highest point, because a small change of a large stock is what matters.
        private void Graph(float top, float tall)
        {
            var points = _report.Graph.Length == 1 ? new[] { _report.Graph[0], _report.Graph[0] } : _report.Graph;
            _painter.Box(Left, top, Wide, tall, ScreenPainter.Dim(Amber, 0.07f));
            if (points.Length == 0)
                return;
            long low = points.Min(), high = points.Max();
            float Height(long value) => top + tall - 2 - (high == low ? 0.5f : (float)((double)(value - low) / (high - low))) * (tall - 4);
            float step = Wide / (points.Length - 1);
            for (int i = 1; i < points.Length; i++)
            {
                float x = Left + (i - 1) * step, from = Height(points[i - 1]), to = Height(points[i]);
                _painter.Shape(new Vector2(x, from), new Vector2(x + step, to), new Vector2(x + step, top + tall), new Vector2(x, top + tall),
                    ScreenPainter.Dim(Amber, 0.26f));
                _painter.Shape(new Vector2(x, from - 0.5f), new Vector2(x + step, to - 0.5f), new Vector2(x + step, to + 0.5f), new Vector2(x, from + 0.5f), Amber);
            }
        }
    }
}
