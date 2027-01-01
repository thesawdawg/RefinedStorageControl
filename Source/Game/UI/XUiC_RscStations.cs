using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.Storage;
using RefinedStorageControl.View;
using UnityEngine.Scripting;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The Stations tab of a terminal: a list of all machines, and beside it what is inside the chosen one, its orders, its recipes and
    /// what the storage has to load into it.
    /// </summary>
    [Preserve]
    public class XUiC_RscStations : XUiController
    {
        private const int Rows = 10, MetalLines = 4;
        private const string Plain = "96,96,96,255", White = "255,255,255,255", Grey = "160,170,180,255";
        private static readonly char[] Digits = "0123456789".ToCharArray();

        private readonly ChosenButtons _chosen = new ChosenButtons();
        private readonly Dictionary<StationPart, XUiC_RscCell[]> _inside = new Dictionary<StationPart, XUiC_RscCell[]>();
        private XUiC_RscCell[] _orders, _offers;
        private XUiC_TextInput _search;
        private StationPanelSession _session;
        private CraftPicker _craft;
        private bool _loading;
        private int _page, _offerPage, _offerCount, _seenRecipes;
        private string _note = "", _seenMessage, _seenStatus;
        private Vector3i _pos;

        private StationView View => _session?.View;
        private StationRow Row => View?.Stations.FirstOrDefault(s => s.Id == _session.Shown);
        // The answer to an earlier choice may still be on its way.
        private StationInside Inside => View?.Inside != null && View.Inside.Id == _session.Shown ? View.Inside : null;
        private bool CanMake => Inside?.TakesOrders == true;
        private bool CanLoad => Inside != null && Inside.Fuel.Length + Inside.Raw.Length > 0;
        private bool Loading => CanLoad && (_loading || !CanMake);
        private int LastPage => Math.Max(0, ((View?.Stations.Length ?? 0) - 1) / Rows);

        public override void Init()
        {
            base.Init();
            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                GetChildById("stationRow" + i).OnPress += (sender, mouse) => Choose(At(row)?.Id ?? 0);
            }
            foreach (StationPart part in Enum.GetValues(typeof(StationPart)))
                _inside[part] = Cells("station" + part, (cell, click) => Collect(part, cell.Index, click));
            _orders = Cells("stationOrders", (cell, click) => { });
            _offers = Cells("stationOffers", Offer);
            _search = GetChildById("stationSearch") as XUiC_TextInput;
            if (_search != null)
                _search.OnChangeHandler += (sender, text, fromCode) => TurnOffers(-_offerPage);
            Button("btnFiresOn", () => _session.Send(new StationRequest { Action = StationAction.AllFires, On = true }));
            Button("btnFiresOff", () => _session.Send(new StationRequest { Action = StationAction.AllFires }));
            Button("btnStationPrev", () => Turn(-1));
            Button("btnStationNext", () => Turn(1));
            Button("stationFire", () => Switch(StationAction.Fire, Row?.Burns));
            Button("stationSmelt", () => Switch(StationAction.Smelting, Row?.Smelts));
            Button("stationAuto", () => Switch(StationAction.AutoOff, Row?.AutoOff));
            Button("stationCollect", () => Move(new StationRequest { Action = StationAction.CollectAll }));
            Button("stationMake", () => SelectOffers(false));
            Button("stationLoad", () => SelectOffers(true));
            _chosen.Add(this, "stationMake", () => !Loading);
            _chosen.Add(this, "stationLoad", () => Loading);
            Button("btnOfferPrev", () => TurnOffers(-1));
            Button("btnOfferNext", () => TurnOffers(1));
            Button("btnMakeLess", () => _craft.SetAmount(_craft.Amount - 1));
            Button("btnMakeMore", () => _craft.SetAmount(_craft.Amount + 1));
            Button("btnMakeMax", () => _craft.SetMost());
            Button("btnMake", () => _craft.Order());
            Button("btnMakeCancel", () => _craft.Cancel());
        }

        /// <summary>Starts anew for a terminal that was just opened.</summary>
        internal void Show(Vector3i terminal)
        {
            _pos = terminal;
            _session = new StationPanelSession(xui.playerUI.entityPlayer, terminal, Accept);
            _craft = new CraftPicker(xui.playerUI.entityPlayer, terminal);
            _page = _offerPage = _seenRecipes = 0;
            _loading = false;
            _note = "";
            _seenMessage = _seenStatus = null;
            if (_search != null)
                _search.Text = "";
            Draw();
        }

        /// <summary>Asks the host at once, as the tab was just chosen.</summary>
        internal void Refresh()
        {
            _seenStatus = _craft.Status; // an old message from the Craft tab is no news here
            _session.Refresh();
        }

        /// <summary>Lets go of the terminal.</summary>
        internal void Hide() => _session?.Close();

        /// <summary>Keeps everything up to date while the tab is open.</summary>
        internal void Tick(float dt)
        {
            _session.Tick();
            if (CanMake)
            {
                _craft.Station = _session.Shown;
                _craft.Tick(dt);
            }
            if (_craft.Version != _seenRecipes)
            {
                _seenRecipes = _craft.Version;
                DrawOffers();
            }
            Note(ref _seenMessage, _session.Message);
            Note(ref _seenStatus, _craft.Status);
            _chosen.Refresh();
            RefreshBindings();
        }

        // Two sources tell what happened. The newest word counts.
        private void Note(ref string seen, string now)
        {
            if (now == seen)
                return;
            seen = now;
            _note = now ?? "";
        }

        private void Accept()
        {
            _page = Math.Min(_page, LastPage);
            if (Row == null && View.Stations.Length > 0)
                Choose(View.Stations[0].Id);
            Draw();
        }

        private StationRow At(int row) => View?.Stations.ElementAtOrDefault(_page * Rows + row);

        private void Choose(long station)
        {
            if (station == 0 || station == _session.Shown)
                return;
            _session.Shown = station;
            _offerPage = 0;
            _session.Message = _note = ""; // it was about the other machine
            if (_search != null)
                _search.Text = "";
            _session.Refresh();
            Draw();
        }

        private void Turn(int pages)
        {
            _page = Math.Max(0, Math.Min(LastPage, _page + pages));
            RefreshBindings();
        }

        private void Switch(StationAction action, bool? on)
        {
            if (on != null)
                _session.Send(new StationRequest { Action = action, Station = _session.Shown, On = !on.Value });
        }

        private void Move(StationRequest request)
        {
            request.Station = _session.Shown;
            _session.Send(request);
            _craft.ListSoon();
        }

        private void Collect(StationPart part, int slot, StackClick click)
        {
            var stack = Places(part).ElementAtOrDefault(slot);
            if (stack != null && stack.Count > 0)
                Move(new StationRequest { Action = StationAction.Collect, Part = part, Slot = slot, Count = click.Amount(stack.Count, int.MaxValue) });
        }

        private StationStack[] Places(StationPart part) => Inside == null ? new StationStack[0]
            : part == StationPart.Fuel ? Inside.Fuel : part == StationPart.Raw ? Inside.Raw : Inside.Output;

        // ---- recipes, or what can be loaded ----

        private void SelectOffers(bool loading)
        {
            _loading = loading;
            TurnOffers(-_offerPage);
        }

        private void TurnOffers(int pages)
        {
            _offerPage = Math.Max(0, _offerPage + pages);
            DrawOffers();
            RefreshBindings();
        }

        private List<CraftOption> Recipes()
        {
            var options = _craft?.Options ?? new List<CraftOption>();
            // What can be made now comes first.
            return TerminalView.Arrange(CraftPicker.Items(options), _search?.Text, TerminalView.AllKey, SortMode.Name, Favorites.Names)
                .Select(i => options[i]).OrderBy(o => o.Max == 0).ToList();
        }

        private List<StationStack> Stock() => (Inside?.Stock ?? new StationStack[0])
            .Where(s => ItemOf(s).ItemClass.GetLocalizedItemName().IndexOf((_search?.Text ?? "").Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();

        private void Offer(XUiC_RscCell cell, StackClick click)
        {
            if (!Loading)
            {
                if (CanMake && Recipes().ElementAtOrDefault(cell.Index) is CraftOption option)
                    _craft.Choose(option);
                DrawOffers();
                return;
            }
            var stack = Stock().ElementAtOrDefault(cell.Index);
            if (stack != null)
                Move(new StationRequest { Action = StationAction.Load, Part = stack.Part, Item = stack.Item,
                    Count = click.Amount(stack.Count, ItemOf(stack).ItemClass.MaxCount) });
        }

        private static ItemValue ItemOf(StationStack stack) => ItemKeys.ToItemValue(new ItemKey(stack.Item));

        // ---- drawing ----

        private void Draw()
        {
            foreach (var part in _inside)
            {
                var places = Places(part.Key);
                Fill(part.Value, 0, places.Length, (cell, i) =>
                    cell.Set(places[i].Count > 0 ? ItemOf(places[i]) : null, places[i].Count, false));
            }
            var orders = Inside?.Orders ?? new StationOrder[0];
            Fill(_orders, 0, orders.Length, (cell, i) =>
                cell.Set(ItemClass.GetItem(orders[i].Item), orders[i].Count, false));
            DrawOffers();
            RefreshBindings();
        }

        private void DrawOffers()
        {
            if (_offers == null)
                return;
            if (Loading)
            {
                var stock = Stock();
                Pages(stock.Count);
                Fill(_offers, _offerPage * _offers.Length, stock.Count, (cell, i) => cell.Set(ItemOf(stock[i]), stock[i].Count, false));
                return;
            }
            var recipes = CanMake && _craft.Station == _session.Shown ? Recipes() : new List<CraftOption>();
            Pages(recipes.Count);
            Fill(_offers, _offerPage * _offers.Length, recipes.Count, (cell, i) =>
                cell.Set(recipes[i].Output, recipes[i].Max, false, recipe: true, selected: recipes[i].RecipeIndex == _craft.Recipe));
        }

        private void Pages(int count)
        {
            _offerCount = count;
            _offerPage = Math.Min(_offerPage, Math.Max(0, (count - 1) / _offers.Length));
        }

        // Places that the machine does not have are hidden.
        private static void Fill(XUiC_RscCell[] cells, int start, int count, Action<XUiC_RscCell, int> set)
        {
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].Index = start + i;
                if (start + i < count)
                    set(cells[i], start + i);
                else
                    cells[i].Set(null, 0, false, visible: false);
            }
        }

        private XUiC_RscCell[] Cells(string grid, Action<XUiC_RscCell, StackClick> clicked)
        {
            var cells = GetChildById(grid).GetChildrenByType<XUiC_RscCell>();
            foreach (var cell in cells)
                cell.Clicked += clicked;
            return cells;
        }

        private void Button(string id, Action run)
        {
            if (GetChildById(id) is XUiC_SimpleButton button)
                button.OnPressed += (sender, mouse) =>
                {
                    if (_session == null)
                        return;
                    run();
                    RefreshBindings();
                };
        }

        // ---- texts ----

        public override bool GetBindingValueInternal(ref string value, string name)
        {
            string text = Text(name);
            if (text == null)
                return base.GetBindingValueInternal(ref value, name);
            value = text;
            return true;
        }

        private string Text(string name)
        {
            var row = Row;
            var inside = Inside;
            switch (name)
            {
                case "stationany": return (View?.Stations.Any(s => s.HasFire) == true).ToString();
                case "stationcount":
                    int fires = View?.Stations.Count(s => s.HasFire) ?? 0;
                    return fires == 0 ? "" : string.Format(Say("Burning"), View.Stations.Count(s => s.Burns), fires);
                case "stationmessage": return Message();
                case "stationpaged": return (LastPage > 0).ToString();
                case "stationpage": return LastPage == 0 ? "" : _page + 1 + " / " + (LastPage + 1);
                case "stationname": return row == null ? "" : MachineText.Title(row.Reading, _pos);
                case "stationstate": return row == null ? "" : State(row.Reading);
                case "stationcolor": return row == null ? White : Color(row.Reading);
                case "stationhasfire": return (row?.HasFire == true).ToString();
                case "stationmelts": return (row?.CanSmelt == true).ToString();
                case "stationsmelt": return Say(row?.Smelts == true ? "SmeltingOn" : "SmeltingOff");
                case "stationauto": return Say(row?.AutoOff == true ? "AutoOffOn" : "AutoOffOff");
                case "stationfire": return Say(row?.Burns == true ? "PutOut" : "Light");
                case "stationfuel": return row == null ? "" : string.Format(Localization.Get("rscMonitorFuel"), MonitorReport.Clock(row.Reading.Fuel));
                case "stationordered": return inside == null || row.Reading.Places > 0 ? "" : Say(inside.Orders.Length > 0 ? "Orders" : "NoOrders");
                case "stationfinished": return inside == null ? "" : Say(inside.Output.Any(s => s.Count > 0) ? "Finished" : "NothingFinished");
                case "stationhasoutput": return (inside?.Output.Any(s => s.Count > 0) == true).ToString();
                case "stationmetal0": return Metals(row, 0);
                case "stationmetal1": return Metals(row, MetalLines);
                case "stationsupply": return (inside != null && CanMake && row?.CanSmelt == false).ToString();
                case "stationoffers": return (CanMake || CanLoad).ToString();
                case "stationcanmake": return CanMake.ToString();
                case "stationcanload": return CanLoad.ToString();
                case "stationmaking": return (CanMake && !Loading).ToString();
                case "stationinfo": return Loading ? Say(inside.Stock.Length == 0 ? "NothingToLoad" : "LoadHint") : CanMake ? _craft.Info() : "";
                case "stationofferpage":
                    return _offerCount == 0 ? "" : _offerPage + 1 + "/" + ((_offerCount - 1) / _offers.Length + 1) + "  (" + _offerCount + ")";
                case "stationamount": return (_craft?.Amount ?? 1).ToString();
                case "stationwaiting": return _craft?.Waiting() ?? "";
                case "stationiswaiting": return (_craft?.IsWaiting == true).ToString();
            }
            // stationrowname0 to stationrowname9 and so on
            if (!name.StartsWith("stationrow") && !name.StartsWith("stationtime"))
                return null;
            string part = name.TrimEnd(Digits);
            int index = name.Length > part.Length ? int.Parse(name.Substring(part.Length)) : 0;
            if (part == "stationtime")
            {
                var order = inside?.Orders.ElementAtOrDefault(index);
                return order == null ? "" : order.Seconds > 0 ? MonitorReport.Clock(order.Seconds) : Say("Waits");
            }
            var line = At(index);
            var block = line == null ? null : Block.GetBlockByName(line.Reading.Block);
            switch (part)
            {
                case "stationrowshown": return (line != null).ToString();
                case "stationrowname": return line == null ? "" : Localization.Get(line.Reading.Block) + (line.Reading.Number > 0 ? " " + line.Reading.Number : "");
                case "stationrowstate": return line == null ? "" : MachineText.State(line.Reading);
                case "stationrowcolor": return line == null ? White : Color(line.Reading);
                case "stationrowback": return line != null && line.Id == _session.Shown ? ChosenButtons.BackText : Plain;
                case "stationrowicon": return block?.GetIconName() ?? "";
                case "stationrowtint":
                    UnityEngine.Color32 tint = block == null ? UnityEngine.Color.white : block.CustomIconTint;
                    return tint.r + "," + tint.g + "," + tint.b + "," + tint.a;
            }
            return null;
        }

        private string Message() => _session == null ? "" : _note.Length > 0 ? _note
            : View.Ready && View.Stations.Length == 0 ? Say("None") : View.Left > 0 ? string.Format(Say("Left"), View.Left) : _session.Answered ? "" : "...";

        private static string State(MachineReading reading) => MachineText.State(reading) + (reading.Places == 0 || reading.Ends == 0 ? ""
            : "  -  " + string.Format(Say("Next"), ItemClass.GetItemClass(reading.Item)?.GetLocalizedItemName() ?? reading.Item, MonitorReport.Clock(reading.Ends)));

        private static string Metals(StationRow row, int first)
        {
            if (row == null || !row.CanSmelt)
                return "";
            var metals = row.Reading.Metals.OrderByDescending(m => m.Count).Select(m => m.Count + " " + Station.NameOf(ItemClass.GetItemClass(m.Name))).ToArray();
            return metals.Length == 0 ? first == 0 ? Say("NothingMolten") : "" : string.Join("\n", metals.Skip(first).Take(MetalLines));
        }

        private static string Color(MachineReading reading) =>
            reading.Level == PowerLevel.Critical ? "255,90,72,255" : reading.Level == PowerLevel.Low || reading.State == MachineState.InUse ? "255,200,64,255"
            : reading.State == MachineState.Off || reading.State == MachineState.Idle
                || reading.State == MachineState.NoSupply || reading.State == MachineState.NoAnimals ? Grey : "88,224,104,255";

        private static string Say(string key) => Localization.Get("rscStation" + key);
    }
}
