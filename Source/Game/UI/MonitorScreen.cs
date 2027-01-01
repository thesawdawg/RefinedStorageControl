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
        private static float _hostAhead;

        /// <summary>The host's clock, which the times in a report are given in.</summary>
        public static float Clock => Time.time + _hostAhead;

        /// <summary>Keeps a report.</summary>
        /// <param name="pos">The monitor.</param>
        /// <param name="report">What it shows.</param>
        /// <param name="clock">The host's clock when it was made.</param>
        public static void Accept(Vector3i pos, MonitorReport report, float clock)
        {
            Latest[pos] = report;
            _hostAhead = clock - Time.time;
        }

        /// <summary>Drops the report of a monitor that is gone.</summary>
        public static void Forget(Vector3i pos) => Latest.Remove(pos);

        /// <summary>Returns the newest report, or null before the first one.</summary>
        public static MonitorReport Get(Vector3i pos) => Latest.TryGetValue(pos, out var report) ? report : null;

        /// <summary>Returns the report that a picture shows: that of its first monitor on a working network, so one wire is enough.</summary>
        public static MonitorReport Get(Blocks.MonitorGroup group) =>
            group.Panels.Select(Get).FirstOrDefault(r => r != null && (r.State == MonitorState.Ready || r.State == MonitorState.Partial)) ?? Get(group.Leader);

        /// <summary>Forgets the current world.</summary>
        public static void Reset() => Latest.Clear();
    }

    /// <summary>The picture on a monitor block. Added to the block's pooled model the first time it is shown.</summary>
    internal sealed class MonitorScreen : MonoBehaviour
    {
        private const float SecondsBetween = 0.2f;
        /// <summary>Half of a slow blink: urgent enough to notice, too slow to be a nuisance.</summary>
        private const float SecondsLit = 0.7f;
        private const float Left = 5;
        /// <summary>The least width of a column in a list, and the room between two.</summary>
        private const float Column = 90, Gap = 4;
        private static readonly Color White = new Color(0.93f, 0.96f, 1f), Grey = new Color(0.55f, 0.62f, 0.7f),
            Steel = new Color(0.45f, 0.6f, 0.75f), Line = ScreenPainter.Dim(Steel, 0.35f), Cyan = Hex(0x3FC4F0), Violet = Hex(0xD468E0), Amber = Hex(0xFFA030),
            Green = Hex(0x58E068), Red = Hex(0xFF5A48), Dark = Hex(0x14100C),
            Teal = Hex(0x4FE0C0), Blue = Hex(0x86A6FF), Yellow = Hex(0xF4D84A),
            Silver = Hex(0xC9D6E4), Lime = Hex(0xB4F03C), Pink = Hex(0xFF8FC4), Copper = Hex(0xE8935A);
        // By the number of the page.
        private static readonly Color[] PageColors = { Cyan, Green, Amber, Violet, Red, Teal, Blue, Yellow, Silver, Lime, Pink, Copper };
        private static readonly Dictionary<Vector3i, MonitorScreen> Shown = new Dictionary<Vector3i, MonitorScreen>();

        private ScreenPainter _painter;
        private Transform _screen;
        private Vector3i _pos;
        private MonitorReport _report;
        private MonitorPage _page;
        private Blocks.MonitorGroup _group;
        private bool _stale, _alarm, _lit, _timed;
        private int _second;
        private CameraFeed _feed;
        private RenderTexture _shot;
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

        private float Right => _painter.Width - Left;
        private float Wide => Right - Left;
        private float Middle => _painter.Width / 2;
        /// <summary>Room below the content of a single screen, which only a large and tall picture has.</summary>
        private float Spare => _painter.Height - ScreenPainter.PanelHeight;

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
            _group = default;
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
            CameraFeeds.Tick();
            if (Time.time < _next)
                return;
            _next = Time.time + SecondsBetween;
            var player = GameManager.Instance.World?.GetPrimaryPlayer();
            bool near = player != null && Vector3.Distance(player.position, _pos.ToVector3()) < MonitorService.Reach;
            var group = near ? Blocks.MonitorWall.GroupOf(_pos) : _group;
            bool draws = near && group.Leader == _pos; // the others are behind its picture
            if (_screen.gameObject.activeSelf != draws)
                _screen.gameObject.SetActive(draws);
            if (!draws)
                return;
            if (!group.Same(_group))
            {
                _group = group;
                _painter.Spread(group.Width, group.Height);
                _stale = true;
            }
            var report = MonitorFeed.Get(group);
            var page = Blocks.BlockRscMonitor.PageOf(GameManager.Instance.World.GetBlock(_pos));
            bool lit = !_alarm || (int)(Time.time / SecondsLit) % 2 == 0;
            int second = (int)MonitorFeed.Clock;
            if (page != MonitorPage.Camera)
                _feed = null;
            else if (_feed != null && Watched())
                CameraFeeds.Want(_feed, FilmSize);
            _stale |= _feed != null && _feed.Picture != _shot;
            if (!_stale && report == _report && page == _page && lit == _lit && !(_timed && second != _second))
                return;
            _lit = lit;
            _second = second;
            _timed = false;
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
            _painter.Begin();
            bool working = _report != null && (_report.State == MonitorState.Ready || _report.State == MonitorState.Partial);
            if (_report != null && _report.State == MonitorState.NoPower && _report.Power.Any(p => p.Level == PowerLevel.Critical))
                Message("NoPower", Blink(Red), hint: PowerText.Line(_report.Power[0]));
            else if (!working)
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
                else if (_page == MonitorPage.Pinned)
                    Pinned();
                else if (_page == MonitorPage.Drones)
                    Drones();
                else if (_page == MonitorPage.Crafting)
                    Crafting();
                else if (_page == MonitorPage.Camera)
                    Film();
                else if (_page == MonitorPage.Power)
                    Power();
                else if (_page == MonitorPage.Traps)
                    Traps();
                else if (_page == MonitorPage.Machines)
                    Machines();
                else
                    Overview();
            }
            _painter.Finish();
        }

        private Color Blink(Color color) => _lit ? color : ScreenPainter.Dim(color, 0.45f);

        private void Message(string key, Color color, object number = null, string hint = null)
        {
            float middle = _painter.Height * 0.465f;
            _painter.Box(Middle - 8, middle - 9, 16, 1.2f, color);
            _painter.Text(Say(key), Middle, middle, 10, color, TextAlign.Center, Wide);
            _painter.Text(hint ?? string.Format(Say(key + "Hint"), number), Middle, middle + 9, 5.5f, Grey, TextAlign.Center, Wide);
        }

        private void Header()
        {
            const float Step = 2.6f;
            var color = PageColors[(int)_page];
            for (int i = 0; i < PageColors.Length; i++)
                _painter.Box(Right - (PageColors.Length - i) * Step + 0.8f, 5.6f, Step - 0.8f, 2.2f, i == (int)_page ? color : Line);
            float free = Right - PageColors.Length * Step - 2;
            if (_report.AlertCount > 0)
            {
                Sign(free - 8, 2.8f, 8, Blink(_report.Alerts.Any(a => a.Urgent) ? Red : Amber));
                free -= 10;
            }
            string title = Say("Page" + _page);
            _painter.Text(title, Left, 7, 9, color, maxWidth: free - Left);
            float room = free - Left - _painter.Measure(title, 9) - 3;
            if (_report.State == MonitorState.Partial && room > 8)
                _painter.Text(Say("NotAll"), free, 7, 5, Red, TextAlign.Right, room);
            _painter.Box(Left, 12, Wide, 0.5f, Line);
        }

        /// <summary>Where the rows of a list go. The first column is filled first, and a short list has only one.</summary>
        private readonly struct Rows
        {
            private readonly float _left, _top, _row, _step;
            private readonly int _perColumn;

            /// <summary>How many rows there is room for.</summary>
            public int Room { get; }
            /// <summary>Size of one row.</summary>
            public float Wide { get; }
            public float Tall { get; }

            /// <summary>Places a list.</summary>
            /// <param name="screen">The screen to fill down to its bottom.</param>
            /// <param name="count">Rows there are to show.</param>
            /// <param name="top">Where the first one starts.</param>
            /// <param name="tall">Height of a row.</param>
            /// <param name="gap">Room between two rows.</param>
            public Rows(MonitorScreen screen, int count, float top, float tall, float gap)
            {
                _left = Left;
                _top = top;
                _row = tall + gap;
                _perColumn = Mathf.Max(1, (int)((screen._painter.Height - 0.5f - top + gap) / _row));
                int columns = Mathf.Clamp((count + _perColumn - 1) / _perColumn, 1, screen.MostColumns);
                Room = columns * _perColumn;
                Wide = (screen.Wide - (columns - 1) * Gap) / columns;
                Tall = tall;
                _step = Wide + Gap;
            }

            /// <summary>Returns the corner of a row.</summary>
            public (float X, float Y) At(int index) => (_left + index / _perColumn * _step, _top + index % _perColumn * _row);
        }

        private int MostColumns => Mathf.Max(1, (int)((Wide + Gap) / (Column + Gap)));

        /// <summary>Returns how many rows to draw, and says in the place of the last one how many are missing.</summary>
        private int Shorten(Rows rows, int sent, int total)
        {
            if (total <= rows.Room && sent >= total)
                return total;
            int shown = Mathf.Min(sent, rows.Room - 1);
            var (x, y) = rows.At(shown);
            _painter.Text(string.Format(Say("More"), total - shown), x + rows.Wide / 2, y + rows.Tall / 2, 6, Grey, TextAlign.Center, rows.Wide);
            return shown;
        }

        private void Overview()
        {
            _painter.Text(_report.Items.ToString("#,0"), Left, 24, 20, White, maxWidth: Wide - 28);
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
            if (Spare > 25)
                Items(95);
        }

        private void Capacity(float y, string title, long used, long room, Color color)
        {
            int percent = MonitorReport.Percent(used, room);
            // A full store should be noticed from across the room.
            var shown = percent >= MonitorReport.NearlyFull ? Red : color;
            _painter.Text(title, Left, y, 6.5f, shown, maxWidth: 40);
            _painter.Text(room == 0 ? "-" : MonitorReport.Short(used) + " / " + MonitorReport.Short(room) + "   " + percent + "%",
                Right, y, 6.5f, White, TextAlign.Right, Wide - 42);
            _painter.Level(Left, y + 4.5f, Wide, 5, percent / 100f, shown);
        }

        private void Items(float top = 14.2f)
        {
            var rows = new Rows(this, _report.Top.Length, top, 8.5f, 1.2f);
            long most = _report.Top.Length > 0 ? Math.Max(1, _report.Top[0].Count) : 1;
            for (int i = 0; i < _report.Top.Length && i < rows.Room; i++)
            {
                var (x, y) = rows.At(i);
                _painter.Box(x, y, rows.Wide, rows.Tall, ScreenPainter.Dim(Green, 0.1f));
                _painter.Box(x, y, rows.Wide * _report.Top[i].Count / most, rows.Tall, ScreenPainter.Dim(Green, 0.34f));
                Item(_report.Top[i], x, y, rows.Wide, rows.Tall, MonitorReport.Short(_report.Top[i].Count), White);
            }
            if (_report.Top.Length == 0)
                _painter.Text(Say("Empty"), Middle, (top + _painter.Height) / 2, 7, Grey, TextAlign.Center, Wide);
        }

        private void Item(MonitorLine line, float x, float y, float wide, float height, string count, Color color)
        {
            Icon(line.Name, x + 1.5f, y + 0.3f, height - 0.6f);
            // Letters grow with the row, up to what a name of usual length has room for.
            float size = Mathf.Min(9, height * 0.74f);
            TwoTexts(NameOf(line.Name), x + height + 4, size, count, x + wide - 1.5f, size * 1.08f, y + height / 2, color);
        }

        private void Changes()
        {
            const float Top = 15;
            float tall = 26 + Spare * 0.35f, below = Top + tall + 4;
            Graph(Top, tall);
            _painter.Text(string.Format(Say("Since"), Math.Max(1, _report.GraphMinutes)), Left, below, 5, Grey, maxWidth: Wide - 32);
            long sum = _report.Graph.Length > 0 ? _report.Items - _report.Graph[0] : 0;
            _painter.Text(Signed(sum), Right, below, 6, sum < 0 ? Red : sum > 0 ? Green : Grey, TextAlign.Right, 30);
            var rows = new Rows(this, _report.Changes.Length, below + 5, 8.4f, 1);
            for (int i = 0; i < _report.Changes.Length && i < rows.Room; i++)
            {
                var line = _report.Changes[i];
                var (x, y) = rows.At(i);
                Item(line, x, y, rows.Wide, rows.Tall, Signed(line.Count), line.Count < 0 ? Red : Green);
            }
            if (_report.Changes.Length == 0)
                _painter.Text(Say("NoChange"), Middle, below + 23, 7, Grey, TextAlign.Center, Wide);
        }

        private void LowStock()
        {
            const float Tall = 10;
            if (_report.Unmet == 0)
            {
                Message(_report.Targets == 0 ? "NoTargets" : "Stocked", _report.Targets == 0 ? Grey : Green, _report.Targets);
                return;
            }
            _painter.Text(string.Format(Say("Short"), _report.Unmet, _report.Targets), Left, 17, 5.5f, Grey, maxWidth: Wide);
            var rows = new Rows(this, _report.Unmet, 21.5f, Tall, 1.6f);
            int shown = Shorten(rows, _report.Low.Length, _report.Unmet);
            for (int i = 0; i < shown; i++)
            {
                var item = _report.Low[i];
                var color = item.Stored == 0 ? Red : Amber;
                var (x, y) = rows.At(i);
                float text = x + Tall + 2.6f, end = x + rows.Wide;
                Icon(item.Name, x, y + 0.4f, Tall - 0.4f);
                TwoTexts(NameOf(item.Name), text, 6.2f, Signed(item.Stored - item.Target), end, 6.8f, y + 3, color);
                string counts = Counts(item);
                _painter.Text(counts, end, y + 8.3f, 4.8f, Grey, TextAlign.Right);
                _painter.Level(text, y + 7.4f, end - text - _painter.Measure(counts, 4.8f) - 2, 1.8f, (float)item.Stored / item.Target, color);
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
            _painter.Box(Left, 14.5f, Wide, 11, Blink(alerts.Any(a => a.Urgent) ? Red : Amber));
            _painter.Text(count == 1 ? Say("OneAlert") : string.Format(Say("ManyAlerts"), count), Middle, 20, 8, Dark, TextAlign.Center, Wide - 4);
            var rows = new Rows(this, count, 28.5f, Row - 1.2f, 1.2f);
            int shown = Shorten(rows, alerts.Length, count);
            for (int i = 0; i < shown; i++)
            {
                var (x, y) = rows.At(i);
                var alert = alerts[i];
                var color = alert.Urgent ? Red : Amber;
                bool stock = alert.Kind == MonitorAlertKind.OutOfStock || alert.Kind == MonitorAlertKind.LowStock;
                Bar(x, y, rows.Wide, rows.Tall, color);
                if (alert.Kind == MonitorAlertKind.PowerOut || alert.Kind == MonitorAlertKind.PowerLow)
                {
                    Icon(alert.Power.Block, x + 2.5f, y + 0.4f, Row - 2);
                    string left = alert.Power.Minutes < 0 ? "" : "  " + PowerText.Time(alert.Power.Minutes);
                    TwoTexts(PowerText.Title(alert.Power), x + Row + 2, 6, PowerText.Percent(alert.Power) + left, x + rows.Wide - 1.5f, 5.6f, y + 4.4f, color);
                    continue;
                }
                if (alert.Kind == MonitorAlertKind.TrapsDark)
                {
                    Sign(x + 3, y + 1, Row - 3.2f, color);
                    _painter.Text(alert.Count == 1 ? Say("OneTrapDark") : string.Format(Say("TrapsDark"), alert.Count), x + Row + 2, y + 4.4f, 6, White,
                        maxWidth: rows.Wide - Row - 3.5f);
                    continue;
                }
                if (alert.Kind == MonitorAlertKind.TrapDown || alert.Kind == MonitorAlertKind.TrapWorn)
                {
                    Icon(alert.Trap.Block, x + 2.5f, y + 0.4f, Row - 2);
                    TwoTexts(TrapText.Title(alert.Trap), x + Row + 2, 6, TrapText.Trouble(alert.Trap), x + rows.Wide - 1.5f, 5.6f, y + 4.4f, color);
                    continue;
                }
                if (alert.Machine != null)
                {
                    Icon(alert.Machine.Block, x + 2.5f, y + 0.4f, Row - 2);
                    TwoTexts(MachineText.Title(alert.Machine, _pos), x + Row + 2, 6,
                        alert.Kind == MonitorAlertKind.FuelLow ? string.Format(Say("Fuel"), TimeTo(alert.Machine.Ends)) : MachineText.State(alert.Machine),
                        x + rows.Wide - 1.5f, 5.6f, y + 4.4f, color);
                    continue;
                }
                if (alert.Flight is MonitorFlight flight)
                {
                    Icon(flight.Item.Length > 0 ? flight.Item : "rscDroneDock", x + 2.5f, y + 0.4f, Row - 2);
                    TwoTexts(string.Format(Say("DroneOf"), flight.Dock), x + Row + 2, 6, Say("Drone" + flight.State), x + rows.Wide - 1.5f, 5.6f, y + 4.4f, color);
                    continue;
                }
                if (stock)
                    Icon(alert.Item.Name, x + 2.5f, y + 0.4f, Row - 2);
                else
                    Sign(x + 3, y + 1, Row - 3.2f, color);
                TwoTexts(string.Format(Say(alert.Kind.ToString()), stock ? NameOf(alert.Item.Name) : ""), x + Row + 2, 6,
                    stock ? Counts(alert.Item) : alert.Percent + "%", x + rows.Wide - 1.5f, 5.6f, y + 4.4f, color);
            }
        }

        // The background of a row that has a state, with the state's colour at its left edge.
        private void Bar(float x, float y, float wide, float tall, Color color)
        {
            _painter.Box(x, y, wide, tall, ScreenPainter.Dim(color, 0.14f));
            _painter.Box(x, y, 1, tall, color);
        }

        private void Pinned()
        {
            const float Top = 14.2f, Between = 1.2f, Least = 9.7f, Most = 19.5f;
            var pins = _report.Pinned;
            if (pins.Length == 0)
            {
                Message("NoPins", Grey);
                return;
            }
            // Few items get large rows that can be read from the other side of the room.
            float room = _painter.Height - 0.5f - Top + Between;
            int lines = pins.Length * Least <= room ? pins.Length : (pins.Length + MostColumns - 1) / MostColumns;
            var rows = new Rows(this, pins.Length, Top, Mathf.Clamp(room / lines, Least, Most) - Between, Between);
            int shown = Shorten(rows, pins.Length, pins.Length);
            for (int i = 0; i < shown; i++)
            {
                var (x, y) = rows.At(i);
                var color = pins[i].Count == 0 ? Red : Teal;
                _painter.Box(x, y, rows.Wide, rows.Tall, ScreenPainter.Dim(color, 0.14f));
                Item(pins[i], x, y, rows.Wide, rows.Tall, MonitorReport.Short(pins[i].Count), pins[i].Count == 0 ? Red : White);
            }
        }

        private void Drones()
        {
            if (_report.Docks == 0)
            {
                Message("NoDocks", Grey);
                return;
            }
            int flying = _report.Flights.Count(f => f.State != MonitorFlightState.Parked);
            _painter.Text(string.Format(Say("DockCount"), _report.Docks, flying), Left, 17, 5.5f, Grey, maxWidth: Wide);
            var rows = new Rows(this, _report.Docks, 21.5f, 12.6f, 1.4f);
            int shown = Shorten(rows, _report.Flights.Length, _report.Docks);
            for (int i = 0; i < shown; i++)
            {
                var flight = _report.Flights[i];
                var (x, y) = rows.At(i);
                bool parked = flight.State == MonitorFlightState.Parked, help = flight.NeedsHelp;
                var color = help ? Red : parked ? Steel : flight.State == MonitorFlightState.Outbound || flight.State == MonitorFlightState.Returning ? Blue : Amber;
                string cargo = flight.Items == 0 ? Say("NoCargo") : string.Format(Say("Cargo"), MonitorReport.Short(flight.Items));
                string way = parked ? cargo : string.Format(Say("Way"), flight.Target.Length > 0 ? flight.Target : Say("Pad"), cargo);
                TwoLines(x, y, rows.Wide, rows.Tall, color, flight.Item, flight.Dock, string.Format(Say("Drone" + flight.State), TimeTo(flight.Ends)), way, "");
            }
        }

        private void Crafting()
        {
            if (_report.JobCount == 0)
            {
                Message(_report.Stations == 0 ? "NoStations" : "Idle", Grey, _report.Stations);
                return;
            }
            _painter.Text(string.Format(Say("StationCount"), _report.Stations, _report.JobCount), Left, 17, 5.5f, Grey, maxWidth: Wide);
            var rows = new Rows(this, _report.JobCount, 21.5f, 12.6f, 1.4f);
            int shown = Shorten(rows, _report.Jobs.Length, _report.JobCount);
            for (int i = 0; i < shown; i++)
            {
                var job = _report.Jobs[i];
                var (x, y) = rows.At(i);
                var color = job.Stopped ? Red : job.State == MonitorJobState.Running ? Yellow : Steel;
                TwoLines(x, y, rows.Wide, rows.Tall, color, job.Item, MonitorReport.Short(job.Count) + " " + NameOf(job.Item),
                    job.Ends > 0 ? TimeTo(job.Ends) : Say("Job" + job.State), Localization.Get(job.Station), job.Ends > 0 ? Say("Job" + job.State) : "");
            }
        }

        private void Power()
        {
            const float Tall = 15;
            if (_report.Sources == 0)
            {
                Message("NoSources", Grey);
                return;
            }
            var running = _report.Power.Where(p => p.State == PowerState.Running).ToArray();
            _painter.Text(string.Format(Say("SourceCount"), _report.Sources, running.Sum(p => p.Used), running.Sum(p => p.Output)), Left, 17, 5.5f, Grey, maxWidth: Wide);
            var rows = new Rows(this, _report.Sources, 21.5f, Tall, 1.6f);
            int shown = Shorten(rows, _report.Power.Length, _report.Sources);
            for (int i = 0; i < shown; i++)
            {
                var source = _report.Power[i];
                var (x, y) = rows.At(i);
                var color = source.Level == PowerLevel.Critical ? Red : source.Level == PowerLevel.Low ? Amber
                    : source.State == PowerState.Running || source.State == PowerState.Charging ? Lime : Steel;
                Bar(x, y, rows.Wide, Tall, color);
                Icon(source.Block, x + 2.2f, y + 1.5f, Tall - 3);
                float text = x + Tall + 1.5f, end = x + rows.Wide - 1.5f;
                TwoTexts(PowerText.Title(source), text, 6, PowerText.Percent(source), end, 6.8f, y + 3.6f, color == Steel ? Grey : color);
                if (source.Percent >= 0)
                    _painter.Level(text, y + 7.2f, end - text, 2, source.Percent / 100f, color);
                string rest = PowerText.Rest(source);
                _painter.Text(PowerText.Watts(source), text, y + 12, 4.8f, Grey, maxWidth: end - text - _painter.Measure(rest, 4.8f) - 2);
                _painter.Text(rest, end, y + 12, 4.8f, White, TextAlign.Right);
            }
        }

        private void Traps()
        {
            if (_report.TrapCount == 0)
            {
                Message(_report.Sources == 0 ? "NoSources" : "NoTraps", Grey);
                return;
            }
            int bad = _report.TrapsDark + _report.TrapsBad;
            _painter.Text(string.Format(Say(bad == 0 ? "TrapsFine" : "TrapCount"), _report.TrapCount, bad), Left, 17, 5.5f, Grey, maxWidth: Wide);
            var rows = new Rows(this, _report.TrapCount, 21.5f, 12.6f, 1.4f);
            int shown = Shorten(rows, _report.Traps.Length, _report.TrapCount);
            for (int i = 0; i < shown; i++)
            {
                var trap = _report.Traps[i];
                var (x, y) = rows.At(i);
                var color = trap.Level == PowerLevel.Critical ? Red : trap.Level == PowerLevel.Low ? Amber : trap.State == TrapState.Off ? Steel : Green;
                string ammo = TrapText.Ammo(trap);
                TwoLines(x, y, rows.Wide, rows.Tall, color, trap.Block, TrapText.Title(trap), TrapText.State(trap),
                    TrapText.Health(trap) + (ammo.Length > 0 ? ", " + ammo : ""), TrapText.Way(trap, _pos));
            }
        }

        private void Machines()
        {
            // A full bar is an hour of fuel or more: full slots would last for days, and then the bar would always look empty.
            const float FullBar = 3600, Top = 21.5f, Between = 1.2f;
            if (_report.MachineCount == 0)
            {
                Message("NoMachines", Grey);
                return;
            }
            _painter.Text(string.Format(Say(_report.MachinesBad == 0 ? "MachinesFine" : "MachineCount"), _report.MachineCount, _report.MachinesBad),
                Left, 17, 5.5f, Grey, maxWidth: Wide);
            // Only a forge with something molten needs the higher row, so this list cannot use Rows.
            var heights = _report.Machines.Select(m => m.Metals.Length > 0 ? 20.5f : 15).ToArray();
            int columns = 1;
            var places = Flow(heights, columns, Top, Between);
            while (places.Count < heights.Length && columns < MostColumns)
                places = Flow(heights, ++columns, Top, Between);
            float wide = (Wide - (columns - 1) * Gap) / columns, bottom = _painter.Height - 0.5f;
            int shown = places.Count;
            if (shown < _report.MachineCount)
            {
                const float More = 7;
                float under = Top;
                for (; shown > 0; shown--)
                {
                    var (column, start) = places[shown - 1];
                    under = column < columns - 1 ? Top : start + heights[shown - 1] + Between;
                    if (under + More <= bottom)
                        break;
                }
                _painter.Text(string.Format(Say("More"), _report.MachineCount - shown), Left + (columns - 1) * (wide + Gap) + wide / 2, under + More / 2, 6, Grey,
                    TextAlign.Center, wide);
            }
            for (int i = 0; i < shown; i++)
            {
                var machine = _report.Machines[i];
                float tall = heights[i], x = Left + places[i].Column * (wide + Gap), y = places[i].Y;
                bool active = machine.State == MachineState.Working || machine.State == MachineState.Burning || machine.State == MachineState.Filling;
                var color = machine.Level == PowerLevel.Critical ? Red : machine.Level == PowerLevel.Low ? Amber : active ? Copper : Steel;
                Bar(x, y, wide, tall, color);
                Icon(machine.Block, x + 2.2f, y + 1.5f, 12);
                float text = x + 16.5f, end = x + wide - 1.5f;
                TwoTexts(MachineText.Title(machine, _pos), text, 6, MachineText.State(machine), end, 5.8f, y + 3.6f, color == Steel ? Grey : color);
                float left = machine.Ends > 0 ? Mathf.Max(0, machine.Ends - _second) : machine.Fuel;
                _painter.Level(text, y + 7.2f, end - text, 2, machine.Station ? Mathf.Min(1, left / FullBar) : (float)machine.Ready / Mathf.Max(1, machine.Places), color);
                string time = machine.Ends > 0 ? TimeTo(machine.Ends) : MonitorReport.Clock(machine.Fuel);
                string rest = machine.Station ? string.Format(Say("Fuel"), time) : machine.Ends > 0 ? string.Format(Say("NextIn"), time) : "";
                string detail = !machine.Station ? string.Format(Say("Ready"), machine.Ready, machine.Places)
                    : machine.Item.Length > 0 ? MonitorReport.Short(machine.Count) + " " + NameOf(machine.Item) : "";
                _painter.Text(detail, text, y + 12, 4.8f, Grey, maxWidth: end - text - _painter.Measure(rest, 4.8f) - 2);
                _painter.Text(rest, end, y + 12, 4.8f, White, TextAlign.Right);
                Metals(machine, text, y + 17.2f, end);
            }
        }

        // Places rows of different heights below each other, column by column, until one finds no room.
        private List<(int Column, float Y)> Flow(float[] heights, int columns, float top, float between)
        {
            var places = new List<(int, float)>();
            int column = 0;
            float y = top;
            foreach (float height in heights)
            {
                if (y + height > _painter.Height - 0.5f)
                {
                    if (++column == columns)
                        break;
                    y = top;
                }
                places.Add((column, y));
                y += height + between;
            }
            return places;
        }

        // What is molten in a forge, as pictures with amounts. What has no room is left out.
        private void Metals(MachineReading machine, float x, float y, float end)
        {
            const float Size = 4.8f;
            foreach (var metal in machine.Metals.OrderByDescending(m => m.Count))
            {
                string amount = MonitorReport.Short(metal.Count, 1000);
                float wide = Size + 0.8f + _painter.Measure(amount, 4.6f);
                if (x + wide > end)
                    return;
                Icon(metal.Name, x, y - Size / 2, Size);
                _painter.Text(amount, x + Size + 0.8f, y, 4.6f, White);
                x += wide + 2.5f;
            }
        }

        // The time until a moment on the host's clock. A page that shows one is painted again every second.
        private string TimeTo(int ends)
        {
            if (ends <= 0)
                return "";
            _timed = true;
            return MonitorReport.Clock(ends - _second);
        }

        private void TwoLines(float x, float y, float wide, float tall, Color color, string icon, string title, string state, string detail, string note)
        {
            Bar(x, y, wide, tall, color);
            float text = x + tall + 3, end = x + wide - 1.5f;
            if (icon.Length > 0)
                Icon(icon, x + 2.2f, y + 0.8f, tall - 1.6f);
            TwoTexts(title, text, 6.2f, state, end, 6.2f, y + tall * 0.32f, color == Steel ? Grey : color);
            _painter.Text(detail, text, y + tall * 0.75f, 4.8f, Grey, maxWidth: end - text - _painter.Measure(note, 4.8f) - 2);
            _painter.Text(note, end, y + tall * 0.75f, 4.8f, Grey, TextAlign.Right);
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

        private const float FilmTop = 14.5f, FilmFoot = 9.5f;

        /// <summary>Size of a camera's picture in pixels, in the shape of this screen.</summary>
        private Vector2Int FilmSize
        {
            get
            {
                int tall = _group.Joined ? 540 : 360;
                return new Vector2Int(Mathf.RoundToInt(tall * Wide / (_painter.Height - FilmTop - FilmFoot)), tall);
            }
        }

        // Nobody needs a new picture on a screen that is behind the player or turned away.
        private bool Watched()
        {
            var eye = GameManager.Instance.World.GetPrimaryPlayer()?.playerCamera;
            if (eye == null || Vector3.Dot(eye.transform.position - _screen.position, _screen.forward) > 0)
                return false;
            var middle = _screen.position + _screen.rotation * new Vector3(_group.Width / 2f, -_group.Height / 2f, 0);
            var size = Vector3.one * Mathf.Max(_group.Width, _group.Height);
            return GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(eye), new Bounds(middle, size));
        }

        private void Film()
        {
            int index = _report.CameraAt((int)MonitorFeed.Clock);
            _feed = null;
            if (index < 0)
            {
                Message("NoCameras", Grey);
                return;
            }
            _timed = true; // the age of the picture, and whose turn it is
            var camera = _report.Cameras[index];
            var pos = Topology.RscBlocks.FromNodeId(new Core.NodeId(camera.Position));
            _feed = CameraFeeds.Get(pos);
            _shot = _feed.Picture;
            bool live = CameraHead.At(pos) != null;
            if (_shot != null)
                _painter.Picture(_shot, Left, FilmTop, Wide, _painter.Height - FilmTop - FilmFoot, live ? 1 : 0.4f);
            else if (!live)
                Message("CameraAway", Red);

            float line = _painter.Height - 5;
            string state = live ? Say("CameraLive") : _shot == null ? "" : Ago(Time.time - _feed.Taken);
            var color = live ? Red : Amber;
            if (state.Length > 0)
                _painter.Box(Left, line - 1.4f, 2.8f, 2.8f, live && _second % 2 == 0 ? ScreenPainter.Dim(color, 0.45f) : color);
            _painter.Text(state, Left + 4.5f, line, 5.5f, live ? White : color);
            float used = 6.5f + _painter.Measure(state, 5.5f);
            string name = camera.Name.Length > 0 ? camera.Name : string.Format(Say("CameraNumber"), index + 1);
            if (_report.Cameras.Length > 1)
                name += "   " + (index + 1) + " / " + _report.Cameras.Length;
            _painter.Text(name, Right, line, 5.5f, White, TextAlign.Right, Wide - used);
        }

        private static string Ago(float seconds) => seconds < 60
            ? string.Format(Say("SecondsAgo"), (int)seconds) : string.Format(Say("MinutesAgo"), (int)(seconds / 60));
    }
}
