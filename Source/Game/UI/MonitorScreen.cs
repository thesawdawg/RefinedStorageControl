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
        /// <summary>Half of a slow blink: urgent enough to notice, too slow to be a nuisance.</summary>
        private const float SecondsLit = 0.7f;
        private const float Left = 5, Right = 95, Wide = Right - Left;
        private static readonly Color White = new Color(0.93f, 0.96f, 1f), Grey = new Color(0.55f, 0.62f, 0.7f),
            Steel = new Color(0.45f, 0.6f, 0.75f), Line = ScreenPainter.Dim(Steel, 0.35f), Cyan = Hex(0x3FC4F0), Violet = Hex(0xD468E0), Amber = Hex(0xFFA030),
            Green = Hex(0x58E068), Red = Hex(0xFF5A48), Dark = Hex(0x14100C);
        // By the number of the page.
        private static readonly Color[] PageColors = { Cyan, Green, Amber, Violet, Red };
        private static readonly Dictionary<Vector3i, MonitorScreen> Shown = new Dictionary<Vector3i, MonitorScreen>();

        private ScreenPainter _painter;
        private Transform _screen;
        private Vector3i _pos;
        private MonitorReport _report;
        private MonitorPage _page;
        private bool _stale, _alarm, _lit;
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
            bool lit = !_alarm || (int)(Time.time / SecondsLit) % 2 == 0;
            if (!_stale && report == _report && page == _page && lit == _lit)
                return;
            _lit = lit;
            _report = report;
            _page = page;
            Paint();
            // Last: painting itself can move the letters in the font's image, and then the picture is right already.
            _stale = false;
        }

        private static string Say(string key) => Localization.Get("rscMonitor" + key);

        private void Paint()
        {
            _alarm = _report != null && (_report.State == MonitorState.NoPower || _report.State == MonitorState.Conflict || _report.AlertCount > 0);
            bool working = _report != null && (_report.State == MonitorState.Ready || _report.State == MonitorState.Partial);
            if (!working)
                Message(_report == null ? "Starting" : _report.State.ToString(), _report == null ? Grey : _alarm ? Blink(Red) : Red);
            else
            {
                Header();
                if (_page == MonitorPage.Items)
                    Items();
                else if (_page == MonitorPage.Changes)
                    Changes();
                else if (_page == MonitorPage.LowStock)
                    LowStock();
                else if (_page == MonitorPage.Alerts)
                    Alerts();
                else
                    Overview();
            }
            _painter.Finish();
        }

        private Color Blink(Color color) => _lit ? color : ScreenPainter.Dim(color, 0.45f);

        private void Message(string key, Color color, object number = null)
        {
            _painter.Box(42, 34, 16, 1.2f, color);
            _painter.Text(Say(key), 50, 43, 10, color, TextAlign.Center, Wide);
            _painter.Text(string.Format(Say(key + "Hint"), number), 50, 52, 5.5f, Grey, TextAlign.Center, Wide);
        }

        private void Header()
        {
            var color = PageColors[(int)_page];
            _painter.Text(Say("Page" + _page), Left, 7, 9, color, maxWidth: 60);
            int pages = Enum.GetValues(typeof(MonitorPage)).Length;
            for (int i = 0; i < pages; i++)
                _painter.Box(Right - (pages - i) * 4 + 1, 5.6f, 3, 2.6f, i == (int)_page ? color : Line);
            float free = Right - pages * 4 - 2;
            if (_report.AlertCount > 0)
            {
                Sign(free - 8, 2.8f, 8, Blink(_report.Alerts.Any(a => a.Urgent) ? Red : Amber));
                free -= 10;
            }
            if (_report.State == MonitorState.Partial)
                _painter.Text(Say("NotAll"), free, 7, 5, Red, TextAlign.Right, 28);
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
            int percent = MonitorReport.Percent(used, room);
            // A full store should be noticed from across the room.
            var shown = percent >= MonitorReport.NearlyFull ? Red : color;
            _painter.Text(title, Left, y, 6.5f, shown, maxWidth: 40);
            _painter.Text(room == 0 ? "-" : MonitorReport.Short(used) + " / " + MonitorReport.Short(room) + "   " + percent + "%",
                Right, y, 6.5f, White, TextAlign.Right, 55);
            _painter.Level(Left, y + 4.5f, Wide, 5, percent / 100f, shown);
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
            Icon(line.Name, Left + 1.5f, y + 0.3f, height - 0.6f);
            TwoTexts(NameOf(line.Name), Left + height + 4, 6.3f, count, Right - 1.5f, 6.8f, y + height / 2, color);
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

        private void LowStock()
        {
            const float Row = 11.6f;
            if (_report.Unmet == 0)
            {
                Message(_report.Targets == 0 ? "NoTargets" : "Stocked", _report.Targets == 0 ? Grey : Green, _report.Targets);
                return;
            }
            _painter.Text(string.Format(Say("Short"), _report.Unmet, _report.Targets), Left, 17, 5.5f, Grey, maxWidth: Wide);
            for (int i = 0; i < _report.Low.Length && i < 6; i++)
            {
                var item = _report.Low[i];
                var color = item.Stored == 0 ? Red : Amber;
                float y = 21.5f + i * Row, text = Left + Row + 1;
                Icon(item.Name, Left, y + 0.4f, Row - 2);
                TwoTexts(NameOf(item.Name), text, 6.2f, Signed(item.Stored - item.Target), Right, 6.8f, y + 3, color);
                string counts = Counts(item);
                _painter.Text(counts, Right, y + 8.3f, 4.8f, Grey, TextAlign.Right);
                _painter.Level(text, y + 7.4f, Right - text - _painter.Measure(counts, 4.8f) - 2, 1.8f, (float)item.Stored / item.Target, color);
            }
        }

        private void Alerts()
        {
            const float Row = 10;
            var alerts = _report.Alerts;
            int count = _report.AlertCount;
            if (count == 0)
            {
                Message(_report.State == MonitorState.Partial ? "Unsure" : "AllGood", _report.State == MonitorState.Partial ? Grey : Green);
                return;
            }
            // The last line tells how many there was no room for.
            int shown = count > 6 ? 5 : alerts.Length;
            _painter.Box(Left, 14.5f, Wide, 11, Blink(alerts.Any(a => a.Urgent) ? Red : Amber));
            _painter.Text(count == 1 ? Say("OneAlert") : string.Format(Say("ManyAlerts"), count), 50, 20, 8, Dark, TextAlign.Center, Wide - 4);
            for (int i = 0; i < shown; i++)
            {
                float y = 28.5f + i * Row;
                var alert = alerts[i];
                var color = alert.Urgent ? Red : Amber;
                bool stock = alert.Kind == MonitorAlertKind.OutOfStock || alert.Kind == MonitorAlertKind.LowStock;
                _painter.Box(Left, y, Wide, Row - 1.2f, ScreenPainter.Dim(color, 0.14f));
                _painter.Box(Left, y, 1, Row - 1.2f, color);
                if (stock)
                    Icon(alert.Item.Name, Left + 2.5f, y + 0.4f, Row - 2);
                else
                    Sign(Left + 3, y + 1, Row - 3.2f, color);
                TwoTexts(string.Format(Say(alert.Kind.ToString()), stock ? NameOf(alert.Item.Name) : ""), Left + Row + 2, 6,
                    stock ? Counts(alert.Item) : alert.Percent + "%", Right - 1.5f, 5.6f, y + 4.4f, color);
            }
            if (count > shown)
                _painter.Text(string.Format(Say("More"), count - shown), 50, 28.5f + shown * Row + 4.4f, 6, Grey, TextAlign.Center, Wide);
        }

        private static string Counts(MonitorShortage item) =>
            MonitorReport.Short(item.Stored, 1000) + " / " + MonitorReport.Short(item.Target, 1000);

        // A name and its number on one line. A long name gives way, because a cut number would be wrong.
        private void TwoTexts(string name, float left, float nameSize, string number, float right, float numberSize, float y, Color color)
        {
            _painter.Text(name, left, y, nameSize, White, maxWidth: right - left - _painter.Measure(number, numberSize) - 2);
            _painter.Text(number, right, y, numberSize, color, TextAlign.Right);
        }

        private static string NameOf(string item) => ItemClass.GetItemClass(item)?.GetLocalizedItemName() ?? item;

        private void Icon(string name, float x, float y, float size)
        {
            var item = ItemClass.GetItemClass(name);
            if (item != null)
                _painter.Icon(item, x, y, size);
        }

        // A warning triangle. Its two upper corners are one point.
        private void Sign(float x, float y, float size, Color color)
        {
            var top = new Vector2(x + size / 2, y);
            _painter.Shape(top, top, new Vector2(x + size, y + size), new Vector2(x, y + size), color);
            _painter.Text("!", x + size / 2, y + size * 0.65f, size * 0.85f, Dark, TextAlign.Center);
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
