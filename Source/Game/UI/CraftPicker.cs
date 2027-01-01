using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Game.Crafting;
using RefinedStorageControl.View;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The choice of a recipe and an amount, and the orders that still count down. The Craft tab and the Stations tab of a terminal both use it.
    /// </summary>
    internal sealed class CraftPicker
    {
        private const float ListSeconds = 5, SoonSeconds = 0.3f, PollSeconds = 1;
        private readonly ICraftBackend _backend;
        private float _listIn, _pollIn;
        private int _pending;

        /// <summary>Creates the choice for a window that was just opened.</summary>
        public CraftPicker(EntityPlayerLocal player, Vector3i terminal) => _backend = ConnectionManager.Instance.IsServer
            ? (ICraftBackend)new HostCraftBackend(player, terminal) : new ClientCraftBackend();

        /// <summary>Counts up with each answer.</summary>
        public int Version => _backend.Version;
        public List<CraftOption> Options => _backend.Options;
        /// <summary>The newest problem or message, or null.</summary>
        public string Status => _backend.Error ?? _backend.Status;
        public bool IsWaiting => _backend.Pending.Count > 0;
        /// <summary>The index of the chosen recipe, or -1, and how many times to make it.</summary>
        public int Recipe { get; private set; } = -1;
        public int Amount { get; private set; } = 1;
        /// <summary>The chosen recipe, or null.</summary>
        public CraftOption Chosen => Options?.Find(o => o.RecipeIndex == Recipe);

        /// <summary>The key of the only station to order from, or 0 for the best of all. Another one means another list.</summary>
        public long Station
        {
            get => _backend.Station;
            set
            {
                if (value == _backend.Station)
                    return;
                _backend.Station = value;
                Recipe = -1;
                List();
            }
        }

        /// <summary>Asks for the recipes and what there is for them.</summary>
        public void List()
        {
            _listIn = ListSeconds;
            _backend.List();
        }

        /// <summary>Asks again soon, as something was moved.</summary>
        public void ListSoon() => _listIn = Math.Min(_listIn, SoonSeconds);

        /// <summary>Keeps the list and the countdown up to date. What can be made changes with the storage and with every order.</summary>
        /// <param name="dt">Seconds since the last call.</param>
        public void Tick(float dt)
        {
            int pending = _backend.Pending.Count;
            if (pending != _pending)
                ListSoon();
            _pending = pending;
            _listIn -= dt;
            if (_listIn <= 0)
                List();
            _pollIn -= dt;
            if (pending == 0 || _pollIn > 0)
                return;
            _pollIn = PollSeconds;
            _backend.Poll();
        }

        /// <summary>Chooses a recipe.</summary>
        public void Choose(CraftOption option)
        {
            if (option.RecipeIndex == Recipe)
                return;
            Recipe = option.RecipeIndex;
            Amount = 1;
        }

        /// <summary>Sets how many times to make it, within what one order allows.</summary>
        public void SetAmount(int amount) => Amount = Math.Max(1, Math.Min(CraftService.MaxCraftsPerRequest, amount));

        /// <summary>Sets the amount to all that can be made now.</summary>
        public void SetMost() => SetAmount(Chosen?.Max ?? 1);

        /// <summary>Orders what is chosen.</summary>
        public void Order()
        {
            if (Chosen is CraftOption option)
                _backend.Request(option, Amount);
            ListSoon();
        }

        /// <summary>Takes back the last order that still counts down.</summary>
        public void Cancel()
        {
            if (_backend.Pending.LastOrDefault() is CraftPendingView last)
                _backend.Cancel(last.Id);
            ListSoon();
        }

        /// <summary>Returns what the chosen recipe needs, or what to do.</summary>
        public string Info() => Chosen is CraftOption option
            ? option.Output.ItemClass.GetLocalizedItemName() + (option.PerCraft > 1 ? " (x" + option.PerCraft + " each)" : "") + ": " + option.Info
            : Localization.Get("rscCraftPick");

        /// <summary>Returns the order that counts down, and how many more there are.</summary>
        public string Waiting()
        {
            var pending = _backend.Pending;
            var last = pending.LastOrDefault();
            return last == null ? "" : last.Crafts + "x " + last.Item + " in " + Math.Ceiling(last.SecondsLeft) + "s" + (pending.Count > 1 ? " (+" + (pending.Count - 1) + ")" : "");
        }

        /// <summary>Returns recipes as the terminal's lists sort and search them.</summary>
        public static List<ViewItem> Items(List<CraftOption> options) => (options ?? new List<CraftOption>()).Select(o =>
        {
            var kind = o.Output.ItemClass;
            return new ViewItem(kind.GetLocalizedItemName(), kind.GetItemName(), o.Max, 0, kind.Groups);
        }).ToList();
    }
}
