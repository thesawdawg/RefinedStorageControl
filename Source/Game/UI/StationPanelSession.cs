using System;
using System.Linq;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Game.Net;
using RefinedStorageControl.View;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The Stations tab of one opened terminal. It shows what the host answers and never assumes that a click worked.
    /// </summary>
    internal sealed class StationPanelSession
    {
        /// <summary>Rows on one page of the tab.</summary>
        public const int Rows = 7;
        private const double RefreshSeconds = 1, TimeoutSeconds = 5;
        private static readonly char[] Digits = "0123456789".ToCharArray();
        private static StationPanelSession _active;
        private static Guid _epoch = Guid.NewGuid();
        private static long _next = 1;

        private readonly EntityPlayerLocal _player;
        private readonly Vector3i _pos;
        private readonly Action _changed;
        private StationView _view = new StationView();
        private StationRequest _click;
        private long _request;
        private bool _waiting, _answered;
        private double _sent;
        private string _message = "";
        private int _page;

        /// <summary>Creates the tab. It asks for nothing until it is shown.</summary>
        /// <param name="player">The player at the terminal.</param>
        /// <param name="pos">The terminal.</param>
        /// <param name="changed">Called when there is something new to show.</param>
        public StationPanelSession(EntityPlayerLocal player, Vector3i pos, Action changed)
        {
            _player = player;
            _pos = pos;
            _changed = changed;
            _active = this;
        }

        internal static void ResetSession()
        {
            _active = null;
            _epoch = Guid.NewGuid();
            _next = 1;
        }

        public void Close()
        {
            if (_active == this)
                _active = null;
        }

        /// <summary>Asks the host for the current state.</summary>
        public void Refresh() => Send(new StationRequest());

        /// <summary>Asks again about once a second while the tab is shown.</summary>
        public void Tick()
        {
            // After a lost answer only the harmless query is repeated, never the click itself.
            if (Time.realtimeSinceStartupAsDouble - _sent < (_waiting && _click.Action != StationAction.Query ? TimeoutSeconds : RefreshSeconds))
                return;
            _waiting = false;
            Refresh();
        }

        /// <summary>Changes one of the three switches of a station.</summary>
        /// <param name="row">Row on the current page.</param>
        /// <param name="action">Which switch.</param>
        public void Click(int row, StationAction action)
        {
            var station = At(row);
            if (station != null)
                Send(new StationRequest { Action = action, Station = station.Id,
                    On = !(action == StationAction.Fire ? station.Burns : action == StationAction.Smelting ? station.Smelts : station.AutoOff) });
        }

        /// <summary>Lights every fire or puts all out.</summary>
        public void SetAll(bool on) => Send(new StationRequest { Action = StationAction.AllFires, On = on });

        /// <summary>Turns the page.</summary>
        public void Move(int pages)
        {
            _page = Mathf.Clamp(_page + pages, 0, LastPage);
            _changed();
        }

        private void Send(StationRequest request)
        {
            // A click may overtake the regular refresh, but not another click.
            if (_waiting && (_click.Action != StationAction.Query || request.Action == StationAction.Query))
                return;
            if (request.Action != StationAction.Query)
                _message = "";
            _click = request;
            _sent = Time.realtimeSinceStartupAsDouble;
            _waiting = true;
            _request = _next++;
            if (ConnectionManager.Instance.IsServer)
                Accept(_epoch, _request, StationControl.Handle(_player, Platform.PlatformManager.InternalLocalUserIdentifier, _pos, request));
            else
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<NetPackageRscStationEdit>().Setup(_epoch, _request, _pos, request));
        }

        internal static void Accept(Guid epoch, long id, StationView view)
        {
            var tab = _active;
            if (tab == null || !tab._waiting || epoch != _epoch || id != tab._request)
                return;
            tab._waiting = false;
            tab._answered = true;
            // The regular refresh has no message of its own and must not wipe the last one. A network that works again must.
            if (view.Message.Length > 0 || !tab._view.Ready)
                tab._message = view.Message;
            tab._view = view;
            tab.Move(0);
        }

        private int LastPage => Math.Max(0, (_view.Stations.Length - 1) / Rows);

        private StationRow At(int row) => _view.Stations.ElementAtOrDefault(_page * Rows + row);

        /// <summary>Returns what one part of the tab shows.</summary>
        /// <param name="part">The name of its binding without "station". Parts of a row end with the row's number.</param>
        public string Text(string part)
        {
            int count = _view.Stations.Length;
            switch (part)
            {
                case "any": return (count > 0).ToString();
                case "count": return count == 0 ? "" : string.Format(Say("Burning"), _view.Stations.Count(s => s.Burns), count);
                case "message":
                    return _message.Length > 0 ? _message : _view.Ready && count == 0 ? Say("None")
                        : _view.Left > 0 ? string.Format(Say("Left"), _view.Left) : _answered ? "" : "...";
                case "paged": return (LastPage > 0).ToString();
                case "page": return LastPage == 0 ? "" : _page + 1 + " / " + (LastPage + 1);
            }
            int row = part.Length > 0 ? part[part.Length - 1] - '0' : -1;
            var station = row < 0 || row > 9 ? null : At(row);
            part = part.TrimEnd(Digits);
            if (station == null)
                return Blank(part);
            var block = Block.GetBlockByName(station.Reading.Block);
            switch (part)
            {
                case "shown": return "true";
                case "name": return MachineText.Title(station.Reading, _pos);
                case "state": return MachineText.State(station.Reading);
                case "color": return Color(station.Reading);
                case "work": return Work(station.Reading);
                case "metal": return station.Reading.Metals.Length == 0 ? "" : string.Format(Say("Molten"),
                    string.Join(", ", station.Reading.Metals.OrderByDescending(m => m.Count).Select(m => m.Count + " " + MetalOf(m.Name))));
                case "melts": return station.CanSmelt.ToString();
                case "smelt": return Say(station.Smelts ? "SmeltingOn" : "SmeltingOff");
                case "auto": return Say(station.AutoOff ? "AutoOffOn" : "AutoOffOff");
                case "fire": return Say(station.Burns ? "PutOut" : "Light");
                case "icon": return block?.GetIconName() ?? "";
                case "tint":
                    Color32 tint = block == null ? UnityEngine.Color.white : block.CustomIconTint;
                    return tint.r + "," + tint.g + "," + tint.b + "," + tint.a;
                default: return "";
            }
        }

        /// <summary>Returns what a part shows while there is nothing. The game reads the window before it opens and wants usable values.</summary>
        /// <param name="part">As for <see cref="Text"/>.</param>
        public static string Blank(string part)
        {
            part = part.TrimEnd(Digits);
            return part == "any" || part == "paged" || part == "shown" || part == "melts" ? "false" : part == "color" || part == "tint" ? "255,255,255,255" : "";
        }

        private static string Work(MachineReading reading)
        {
            string fuel = string.Format(Localization.Get("rscMonitorFuel"), MonitorReport.Clock(reading.Fuel));
            return reading.Item.Length == 0 ? fuel : fuel + "  -  " + reading.Count + " " + NameOf(reading.Item);
        }

        // As the forge's own window names it. The game has no name for the hidden item.
        private static string MetalOf(string unit)
        {
            string metal = unit.StartsWith("unit_") ? unit.Substring(5) : unit;
            return Localization.Exists("lbl" + metal) ? Localization.Get("lbl" + metal) : metal;
        }

        private static string NameOf(string item) => ItemClass.GetItemClass(item)?.GetLocalizedItemName() ?? item;

        private static string Color(MachineReading reading) =>
            reading.Level == PowerLevel.Critical ? "255,90,72,255" : reading.Level == PowerLevel.Low || reading.State == MachineState.InUse ? "255,200,64,255"
            : reading.State == MachineState.Off ? "160,170,180,255" : "88,224,104,255";

        private static string Say(string key) => Localization.Get("rscStation" + key);
    }
}
