using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Stock;
using static Harness;

internal static class StockEditorTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var controller = Guid.NewGuid(); var window = Guid.NewGuid(); var item = LoadoutTests.Item("ammo", 1);
        var s = new StockEditorSession(); s.Bind(world, "alice", window, controller, 0, 0);
        Guid row = s.ItemTicket(item); s.Select(row); var selection = s.Selection;
        Check(s.Selected.Equals(item) && selection != Guid.Empty && s.Recipe == -1, "Item selection is a private host reference with a new selection ticket.");
        Reject<InvalidOperationException>(() => s.AssertSelection(Guid.NewGuid()), "An uploaded arbitrary selection is not authority.");
        Reject<InvalidOperationException>(() => s.Stage(selection), "Review requires an explicitly selected recipe.");
        s.SelectRecipe(s.RecipeTicket(8)); var ticket = s.Stage(selection);
        Check(s.Recipe == 8 && s.Review == ticket, "Only a recipe from the host's page can be reviewed.");
        Reject<InvalidOperationException>(() => s.Consume(Guid.NewGuid()), "Wrong review ticket cannot consume a valid review.");
        s.Consume(ticket); Reject<InvalidOperationException>(() => s.Consume(ticket), "A craft ticket is consumed before publication and cannot replay.");
        s.Stage(selection); s.Bind(world, "alice", window, controller, 1, 1);
        Check(s.Review == Guid.Empty && s.Selection == selection, "Target revision change discards review while preserving editable selection.");
        s.BeginPage(); Reject<InvalidOperationException>(() => s.Select(row), "Old row ticket cannot silently select a different paged item.");
        Reject<InvalidOperationException>(() => s.SelectRecipe(Guid.NewGuid()), "Client recipe indices cannot bypass host page tickets.");
        s.Stage(selection); s.Close(Guid.NewGuid()); Check(s.Review != Guid.Empty, "Late close from another window cannot erase the active review.");
        s.Close(window); Check(s.Review == Guid.Empty && s.Selected == null, "Closing the active window discards selection and review.");
        s.Bind(world, "alice", window, controller, 1, 2); s.Select(s.ItemTicket(item)); s.SelectRecipe(s.RecipeTicket(8)); s.Stage(s.Selection);
        s.Bind(world, "alice", window, controller, 1, 18); Check(s.Review == Guid.Empty && s.Selected == null, "Lost-close or disconnected idle lease expires at the next request.");
        s.Select(s.ItemTicket(item)); s.SelectRecipe(s.RecipeTicket(8)); s.Stage(s.Selection);
        s.Bind(world, "alice", Guid.NewGuid(), controller, 1, 19); Check(s.Review == Guid.Empty && s.Selected == null, "Window changes cannot inherit a submitted selection/review.");
        s.Bind(world, "alice", window, controller, 1, 20); s.Select(s.ItemTicket(item));
        s.Bind(world, "alice", window, Guid.NewGuid(), 1, 21); Check(s.Selected == null, "A replacement controller discards previous tickets.");
        Reject<InvalidOperationException>(() => s.Bind(world, "bob", window, controller, 0, 22), "A connection context cannot read another actor's private selections.");
        Reject<InvalidOperationException>(() => s.Bind(Guid.NewGuid(), "alice", window, controller, 0, 22), "Old world contexts cannot migrate selections.");
        s.BeginPage(); for (int i = 0; i < 12; i++) s.ItemTicket(item);
        Reject<InvalidOperationException>(() => s.ItemTicket(item), "Host item ticket memory is bounded to the visible target/stock pages.");
        for (int i = 0; i < 6; i++) s.RecipeTicket(i);
        Reject<InvalidOperationException>(() => s.RecipeTicket(7), "Recipe tickets are bounded to the visible page.");
        foreach (StockEditAction action in Enum.GetValues(typeof(StockEditAction)))
        {
            var q = new StockEditRequest { Action = action, Controller = controller, Revision = 1, Ticket = ticket, Target = int.MaxValue,
                Crafts = 9999, TargetStart = 60, StockStart = 999996, RecipeStart = 99996, DetailPage = 127, Search = "ammo" };
            var r = StockEditRequest.Read(q.Encode());
            Check(r.Action == action && r.Ticket == ticket && r.Target == int.MaxValue && r.Search == "ammo" && r.Crafts == 9999,
                "Bounded metadata command roundtrip: " + action);
        }
        foreach (var q in new[] { new StockEditRequest { Action = (StockEditAction)255 }, new StockEditRequest { Target = -1 },
            new StockEditRequest { Crafts = 10000 }, new StockEditRequest { Search = new string('x', 81) },
            new StockEditRequest { TargetStart = 64 }, new StockEditRequest { DetailPage = 128 }, new StockEditRequest { Action = StockEditAction.Confirm } })
            Reject<InvalidDataException>(() => q.Encode(), "Malformed/unbounded commands do not reach native publication.");
        var request = new StockEditRequest().Encode();
        Reject<Exception>(() => StockEditRequest.Read(request.Take(10).ToArray()), "Truncated commands are refused.");
        Reject<InvalidDataException>(() => StockEditRequest.Read(request.Concat(new byte[] { 0 }).ToArray()), "Trailing command data cannot append item/permission claims.");
        var seen = new System.Collections.Generic.List<string>();
        for (int start = 0; start < 64; start += 6)
        {
            var v = new StockEditorView { Available = true, Controller = controller, Selection = selection, Review = ticket, CanConfirm = true,
                TotalTargets = 64, TargetStart = start, Targets = Enumerable.Range(start, Math.Min(6, 64 - start)).Select(i => new StockEditorRow {
                    Ticket = Guid.NewGuid(), Label = "target-" + i, Target = int.MaxValue, Missing = 1, Stored = long.MaxValue, Work = long.MaxValue, Resolved = true, Warning = true }).ToArray() };
            var encoded = v.Encode(); var copy = StockEditorView.Read(encoded); seen.AddRange(copy.Targets.Select(r => r.Label));
            Check(copy.CanConfirm && copy.Review == ticket && encoded.Length < StockWire.MaxBytes && copy.Targets[0].Work == long.MaxValue,
                "Complete paged target frames retain full counts and server review identity.");
        }
        Check(seen.Distinct().Count() == 64 && seen.Last() == "target-63", "All 64 targets remain reviewable including the final short page.");
        var maximum = new StockEditorView { Available = true, Controller = controller, TotalTargets = 6, TotalStock = 6, TotalRecipes = 6,
            Message = new string('\u4e00', 512), Summary = new string('\u4e00', 512), SelectedLabel = new string('\u4e00', 256), Detail = new string('\u4e00', 1024),
            Targets = Enumerable.Range(0, 6).Select(_ => new StockEditorRow { Ticket = Guid.NewGuid(), Label = new string('\u4e00', 256) }).ToArray(),
            Stock = Enumerable.Range(0, 6).Select(_ => new StockEditorRow { Ticket = Guid.NewGuid(), Label = new string('\u4e00', 256) }).ToArray(),
            Recipes = Enumerable.Range(0, 6).Select(i => new StockRecipeRow { Ticket = Guid.NewGuid(), Index = i, Batch = 10, Label = new string('\u4e00', 256) }).ToArray() };
        Check(maximum.Encode().Length < StockWire.MaxBytes && StockEditorView.Read(maximum.Encode()).Recipes.Length == 6, "Maximum Unicode target/stock/recipe pages fit bounded native framing.");
        maximum.Targets[0].Stored = -1; Reject<InvalidDataException>(() => maximum.Encode(), "Negative observed stock never reaches display.");
        Reject<InvalidDataException>(() => new StockEditorView { Available = true, Controller = controller, TotalTargets = 2 }.Encode(), "A frame cannot silently omit page entries.");
        Reject<InvalidDataException>(() => new StockEditorView { CanConfirm = true }.Encode(), "No Confirm button is enabled without available scope and review.");
        var flags = new StockEditorView().Encode(); flags[0] = 2;
        Reject<InvalidDataException>(() => StockEditorView.Read(flags), "Noncanonical response flags are rejected.");
        Reject<InvalidDataException>(() => StockEditorView.Read(new byte[StockWire.MaxBytes + 1]), "Oversized response is refused before row allocation.");
        var text = new string('a', 51) + "\ud83d\ude80" + new string('b', 4040);
        var pages = StockDetailPages.Split(text);
        Check(string.Join("", pages.Select(p => p.Replace("\n", ""))) == text && pages.All(p => p.Split('\n').Length <= 5),
            "All long recipe details remain accessible without dropping text or splitting surrogate pairs.");
        foreach (var p in pages) Check(StockEditorView.Read(new StockEditorView { Detail = p }.Encode()).Detail == p, "Every detail page is valid strict UTF8 framing.");
        var seq = new TransferRequestSequence(); var epoch = Guid.NewGuid();
        Check(seq.TryAccept(epoch, 1) && !seq.TryAccept(epoch, 1) && seq.TryAccept(epoch, 3) && !seq.TryAccept(epoch, 2)
            && !seq.TryAccept(Guid.NewGuid(), 4), "Metadata sequence rejects duplicate, reordered and epoch-switch mutations across windows.");
    }
}
