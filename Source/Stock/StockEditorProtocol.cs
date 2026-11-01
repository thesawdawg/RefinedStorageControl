using System;
using System.IO;
using System.Linq;
using System.Text;

namespace RefinedStorageControl.Stock
{
    public enum StockEditAction { Query, SelectItem, SetTarget, SelectRecipe, Review, Confirm, Discard, Close }
    public sealed class StockEditRequest
    {
        public StockEditAction Action;
        public Guid Controller, Ticket;
        public long Revision;
        public int Target, Crafts, TargetStart, StockStart, RecipeStart, DetailPage;
        public string Search = "";
        public byte[] Encode() => StockWire.Encode(w => {
            Validate(); w.Write((byte)Action); w.Write(Controller.ToByteArray()); w.Write(Revision); w.Write(Ticket.ToByteArray());
            w.Write(Target); w.Write(Crafts); w.Write(TargetStart); w.Write(StockStart); w.Write(RecipeStart); w.Write(DetailPage); w.Write(Search);
        });
        public static StockEditRequest Read(byte[] bytes)
        {
            var q = new StockEditRequest(); StockWire.Decode(bytes, r => {
                q.Action = (StockEditAction)r.ReadByte(); q.Controller = StockWire.Guid(r); q.Revision = r.ReadInt64(); q.Ticket = StockWire.Guid(r);
                q.Target = r.ReadInt32(); q.Crafts = r.ReadInt32(); q.TargetStart = r.ReadInt32(); q.StockStart = r.ReadInt32();
                q.RecipeStart = r.ReadInt32(); q.DetailPage = r.ReadInt32(); q.Search = StockWire.Text(r, 320); q.Validate();
            }); return q;
        }
        private void Validate()
        {
            if (!Enum.IsDefined(typeof(StockEditAction), Action) || Revision < 0 || Target < 0 || Crafts < 0 || Crafts > 9999
                || TargetStart < 0 || TargetStart >= 64 || StockStart < 0 || StockStart > 1000000 || RecipeStart < 0 || RecipeStart > 100000
                || DetailPage < 0 || DetailPage >= 128 || Search == null || Search.Length > 80 || Search.Any(char.IsControl)
                || (Action != StockEditAction.Query && Action != StockEditAction.Close && Action != StockEditAction.Discard
                    && (Controller == System.Guid.Empty || Ticket == System.Guid.Empty))) throw new InvalidDataException("Invalid stock command.");
        }
    }
    public sealed class StockEditorRow
    {
        public Guid Ticket;
        public string Label = "";
        public int Target, Missing;
        public long Stored, Work;
        public bool Resolved, Warning;
        internal void Write(BinaryWriter w)
        { w.Write(Ticket.ToByteArray()); w.Write(Label); w.Write(Target); w.Write(Missing); w.Write(Stored); w.Write(Work); w.Write(Resolved); w.Write(Warning); }
        internal static StockEditorRow Read(BinaryReader r) => new StockEditorRow { Ticket = StockWire.Guid(r), Label = StockWire.Text(r, 1024),
            Target = r.ReadInt32(), Missing = r.ReadInt32(), Stored = r.ReadInt64(), Work = r.ReadInt64(), Resolved = StockWire.Bool(r), Warning = StockWire.Bool(r) };
        internal void Validate()
        {
            if (Ticket == Guid.Empty || Label == null || Label.Length > 256 || Target < 0 || Missing < 0 || Missing > Target || Stored < 0 || Work < 0)
                throw new InvalidDataException("Invalid stock row.");
        }
    }
    public sealed class StockRecipeRow
    {
        public Guid Ticket;
        public int Index, Batch, Max;
        public string Label = "";
    }
    public sealed class StockEditorView
    {
        public const int PageSize = 6;
        public bool Available, CanConfirm;
        public Guid Controller, Selection, Review;
        public long Revision;
        public string Message = "", SelectedLabel = "", Detail = "", Summary = "";
        public int SelectedTarget, Recipe = -1, TargetStart, StockStart, RecipeStart, TotalTargets, TotalStock, TotalRecipes, DetailPage, DetailPages = 1;
        public StockEditorRow[] Targets = Array.Empty<StockEditorRow>(), Stock = Array.Empty<StockEditorRow>();
        public StockRecipeRow[] Recipes = Array.Empty<StockRecipeRow>();
        public byte[] Encode() => StockWire.Encode(w => {
            Validate(); w.Write(Available); w.Write(CanConfirm); w.Write(Controller.ToByteArray()); w.Write(Selection.ToByteArray()); w.Write(Review.ToByteArray());
            w.Write(Revision); w.Write(Message); w.Write(SelectedLabel); w.Write(Detail); w.Write(Summary);
            foreach (int n in new[] { SelectedTarget, Recipe, TargetStart, StockStart, RecipeStart, TotalTargets, TotalStock, TotalRecipes, DetailPage, DetailPages }) w.Write(n);
            foreach (var rows in new[] { Targets, Stock }) { w.Write(rows.Length); foreach (var row in rows) row.Write(w); }
            w.Write(Recipes.Length); foreach (var row in Recipes) { w.Write(row.Ticket.ToByteArray()); w.Write(row.Index); w.Write(row.Batch); w.Write(row.Max); w.Write(row.Label); }
        });
        public static StockEditorView Read(byte[] bytes)
        {
            var v = new StockEditorView(); StockWire.Decode(bytes, r => {
                v.Available = StockWire.Bool(r); v.CanConfirm = StockWire.Bool(r); v.Controller = StockWire.Guid(r); v.Selection = StockWire.Guid(r); v.Review = StockWire.Guid(r);
                v.Revision = r.ReadInt64(); v.Message = StockWire.Text(r, 2048); v.SelectedLabel = StockWire.Text(r, 1024); v.Detail = StockWire.Text(r, 4096); v.Summary = StockWire.Text(r, 2048);
                v.SelectedTarget = r.ReadInt32(); v.Recipe = r.ReadInt32(); v.TargetStart = r.ReadInt32(); v.StockStart = r.ReadInt32(); v.RecipeStart = r.ReadInt32();
                v.TotalTargets = r.ReadInt32(); v.TotalStock = r.ReadInt32(); v.TotalRecipes = r.ReadInt32(); v.DetailPage = r.ReadInt32(); v.DetailPages = r.ReadInt32();
                v.Targets = Rows(r); v.Stock = Rows(r); v.Recipes = new StockRecipeRow[StockWire.Count(r, PageSize)];
                for (int i = 0; i < v.Recipes.Length; i++) v.Recipes[i] = new StockRecipeRow { Ticket = StockWire.Guid(r), Index = r.ReadInt32(), Batch = r.ReadInt32(), Max = r.ReadInt32(), Label = StockWire.Text(r, 1024) };
                v.Validate();
            }); return v;
        }
        private static StockEditorRow[] Rows(BinaryReader r)
        { var rows = new StockEditorRow[StockWire.Count(r, PageSize)]; for (int i = 0; i < rows.Length; i++) rows[i] = StockEditorRow.Read(r); return rows; }
        private void Validate()
        {
            if (Message == null || Message.Length > 512 || SelectedLabel == null || SelectedLabel.Length > 256 || Detail == null || Detail.Length > 1024
                || Summary == null || Summary.Length > 512 || Revision < 0 || SelectedTarget < 0 || Recipe < -1
                || Available && Controller == Guid.Empty || CanConfirm && (!Available || Review == Guid.Empty || Selection == Guid.Empty)
                || DetailPage < 0 || DetailPages < 1 || DetailPages > 128 || DetailPage >= DetailPages) throw new InvalidDataException("Invalid stock view.");
            Page(TargetStart, TotalTargets, 64, Targets?.Length ?? -1); Page(StockStart, TotalStock, 1000000, Stock?.Length ?? -1);
            Page(RecipeStart, TotalRecipes, 100000, Recipes?.Length ?? -1);
            foreach (var row in Targets.Concat(Stock)) { if (row == null) throw new InvalidDataException("Missing stock row."); row.Validate(); }
            if (Targets.Concat(Stock).Select(r => r.Ticket).Distinct().Count() != Targets.Length + Stock.Length
                || Recipes.Any(r => r == null || r.Ticket == Guid.Empty || r.Index < 0 || r.Batch < 1 || r.Max < 0 || r.Label == null || r.Label.Length > 256)
                || Recipes.Select(r => r.Ticket).Distinct().Count() != Recipes.Length) throw new InvalidDataException("Invalid recipe/selection page.");
        }
        private static void Page(int start, int total, int max, int count)
        { if (total < 0 || total > max || start < 0 || start > total || count != Math.Min(PageSize, total - start)) throw new InvalidDataException("Incomplete stock page."); }
    }
    public static class StockWire
    {
        public const int MaxBytes = 32 * 1024;
        public static byte[] Encode(Action<BinaryWriter> write)
        { using (var m = new MemoryStream()) { var w = new BinaryWriter(m, new UTF8Encoding(false, true)); write(w); w.Flush(); if (m.Length > MaxBytes) throw new InvalidDataException("Oversized stock frame."); return m.ToArray(); } }
        public static void Decode(byte[] bytes, Action<BinaryReader> read)
        { if (bytes == null || bytes.Length > MaxBytes) throw new InvalidDataException("Oversized stock frame."); using (var r = new BinaryReader(new MemoryStream(bytes))) { read(r); if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing stock data."); } }
        public static byte[] Bytes(BinaryReader r, int n) { var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        public static Guid Guid(BinaryReader r) => new Guid(Bytes(r, 16));
        public static int Count(BinaryReader r, int max) { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid stock count."); return n; }
        public static bool Bool(BinaryReader r) { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid stock flag."); return b == 1; }
        public static string Text(BinaryReader r, int max)
        {
            uint n = 0;
            for (int i = 0; i < 5; i++) { byte b = r.ReadByte(); if (i == 4 && b > 7) throw new InvalidDataException("Invalid stock text."); n |= (uint)(b & 127) << (i * 7);
                if ((b & 128) == 0) { if (n > max) throw new InvalidDataException("Oversized stock text."); return new UTF8Encoding(false, true).GetString(Bytes(r, (int)n)); } }
            throw new InvalidDataException("Invalid stock text.");
        }
    }
}
