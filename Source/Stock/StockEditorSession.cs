using System;
using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Stock
{
    // One private connection/window. Tickets select server observations, never uploaded item state.
    public sealed class StockEditorSession
    {
        private Guid _world, _window, _controller;
        private string _actor;
        private long _revision;
        private double _expires;
        private readonly Dictionary<Guid, LoadoutItem> _items = new Dictionary<Guid, LoadoutItem>();
        private readonly Dictionary<Guid, int> _recipes = new Dictionary<Guid, int>();
        public LoadoutItem Selected { get; private set; }
        public Guid Selection { get; private set; }
        public int Recipe { get; private set; } = -1;
        public Guid Review { get; private set; }
        public void Bind(Guid world, string actor, Guid window, Guid controller, long revision, double now)
        {
            if (world == Guid.Empty || window == Guid.Empty || controller == Guid.Empty || string.IsNullOrEmpty(actor)
                || revision < 0 || double.IsNaN(now) || double.IsInfinity(now)) throw new ArgumentException("Invalid stock session.");
            if (_actor != null && (_actor != actor || _world != world)) throw new InvalidOperationException("Stock session world/player changed.");
            if (_window != window || _controller != controller || now > _expires) Clear();
            if (_revision != revision) Discard();
            _world = world; _actor = actor; _window = window; _controller = controller; _revision = revision; _expires = now + 15;
        }
        public void Close(Guid window) { if (_window == window) { Clear(); _window = Guid.Empty; } }
        public void Clear() { Selected = null; Selection = Guid.Empty; Recipe = -1; _items.Clear(); _recipes.Clear(); Discard(); }
        public void BeginPage() { _items.Clear(); _recipes.Clear(); }
        public Guid ItemTicket(LoadoutItem item)
        {
            if (item == null || _items.Count >= StockEditorView.PageSize * 2) throw new InvalidOperationException("Stock page limit.");
            var id = Guid.NewGuid(); _items.Add(id, item); return id;
        }
        public Guid RecipeTicket(int index)
        {
            if (index < 0 || _recipes.Count >= StockEditorView.PageSize) throw new InvalidOperationException("Recipe page limit.");
            var id = Guid.NewGuid(); _recipes.Add(id, index); return id;
        }
        public void Select(Guid ticket)
        {
            if (!_items.TryGetValue(ticket, out var item)) throw new InvalidOperationException("Stock page changed. Refresh and select again.");
            Selected = item; Selection = Guid.NewGuid(); Recipe = -1; Discard();
        }
        public void SelectRecipe(Guid ticket)
        {
            if (Selected == null || !_recipes.TryGetValue(ticket, out int recipe)) throw new InvalidOperationException("Recipe page changed. Select again.");
            Recipe = recipe; Discard();
        }
        public void AssertSelection(Guid selection)
        { if (Selected == null || selection == Guid.Empty || selection != Selection) throw new InvalidOperationException("Selection changed. Select again."); }
        public Guid Stage(Guid selection)
        { AssertSelection(selection); if (Recipe < 0) throw new InvalidOperationException("Select a recipe first."); return Review = Guid.NewGuid(); }
        public void Consume(Guid ticket)
        {
            if (ticket == Guid.Empty || Review != ticket) throw new InvalidOperationException("Craft review expired. Review again.");
            Discard(); // Clear before native publication, including a refused/uncertain result.
        }
        public void Discard() { Review = Guid.Empty; }
        public void DiscardRecipe() { Recipe = -1; Discard(); }
    }
    public static class StockDetailPages
    {
        public static string[] Split(string text)
        {
            var lines = new List<string>();
            foreach (var line in (text ?? "").Replace("\r", "").Split('\n'))
            {
                int at = 0;
                do { int n = Math.Min(52, line.Length - at); if (n > 0 && char.IsHighSurrogate(line[at + n - 1])) n--;
                    if (n == 0 && at < line.Length) n = Math.Min(2, line.Length - at);
                    lines.Add(line.Substring(at, n)); at += n;
                } while (at < line.Length);
            }
            return Enumerable.Range(0, (lines.Count + 4) / 5).Select(i => string.Join("\n", lines.Skip(i * 5).Take(5))).ToArray();
        }
    }
}
