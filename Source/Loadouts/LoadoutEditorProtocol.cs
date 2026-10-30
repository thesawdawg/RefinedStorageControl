using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RefinedStorageControl.Loadouts
{
    public enum LoadoutEditAction { Query, Create, Rename, Duplicate, Delete, SetLine, AddItem,
        BeginCapture, EditCaptureLine, ConfirmCapture, DiscardCapture }
    public sealed class LoadoutEditRequest
    {
        public LoadoutEditAction Action;
        public Guid Profile;
        public long Revision;
        public string Name = "";
        public int Line = -1, Target, LineStart, StockStart;
        public LoadoutItem Item;
        public byte[] Encode() => LoadoutWire.Encode(w =>
        {
            Validate(); w.Write((byte)Action); w.Write(Profile.ToByteArray()); w.Write(Revision); w.Write(Name);
            w.Write(Line); w.Write(Target); w.Write(LineStart); w.Write(StockStart); w.Write(Item != null);
            if (Item != null) LoadoutWire.Item(w, Item);
        });
        public static LoadoutEditRequest Read(byte[] data)
        {
            var q = new LoadoutEditRequest();
            LoadoutWire.Decode(data, r => {
                q.Action = (LoadoutEditAction)r.ReadByte(); q.Profile = new Guid(LoadoutWire.Bytes(r, 16)); q.Revision = r.ReadInt64();
                q.Name = LoadoutWire.Text(r, 160); q.Line = r.ReadInt32(); q.Target = r.ReadInt32();
                q.LineStart = r.ReadInt32(); q.StockStart = r.ReadInt32(); if (LoadoutWire.Bool(r)) q.Item = LoadoutWire.Item(r);
                q.Validate();
            });
            return q;
        }
        private void Validate()
        {
            if (Action < LoadoutEditAction.Query || Action > LoadoutEditAction.DiscardCapture || Name == null || Name.Length > 40
                || Line < -1 || Line >= LoadoutStore.HardLinesPerProfile || Target < 0 || Revision < 0
                || LineStart < 0 || LineStart >= LoadoutStore.HardLinesPerProfile || StockStart < 0 || StockStart > 1000000
                || (Action != LoadoutEditAction.Query && Action != LoadoutEditAction.Create && Action != LoadoutEditAction.BeginCapture && (Profile == Guid.Empty || Revision < 1))
                || ((Action == LoadoutEditAction.SetLine || Action == LoadoutEditAction.EditCaptureLine) && Line < 0) || (Action == LoadoutEditAction.AddItem && Item == null))
                throw new InvalidDataException("Invalid loadout edit request.");
        }
    }
    public sealed class LoadoutSummary
    {
        public Guid Id; public long Revision; public string Name; public int Lines;
    }
    public sealed class LoadoutEditorRow
    {
        public int Index, Target; public LoadoutItem Item; public string Label; public long Available; public bool Resolved;
    }
    public sealed class LoadoutEditorView
    {
        public string Message = "";
        public Guid Selected;
        public Guid DraftId;
        public long DraftRevision;
        public int LineStart, NextLine, TotalLines, StockStart, NextStock, TotalStock;
        public List<LoadoutSummary> Profiles = new List<LoadoutSummary>();
        public List<LoadoutEditorRow> Lines = new List<LoadoutEditorRow>(), Stock = new List<LoadoutEditorRow>();
        public byte[] Encode() => LoadoutWire.Encode(w =>
        {
            if (Message == null || Message.Length > 256 || Profiles.Count > LoadoutStore.HardProfilesPerPlayer || Lines.Count > 6 || Stock.Count > 6
                || Lines.Concat(Stock).Any(r => r == null || r.Label == null || r.Label.Length > 256 || r.Item == null))
                throw new InvalidDataException("Oversized loadout view.");
            w.Write(Message); w.Write(Selected.ToByteArray()); w.Write(DraftId.ToByteArray()); w.Write(DraftRevision);
            w.Write(LineStart); w.Write(NextLine); w.Write(TotalLines);
            w.Write(StockStart); w.Write(NextStock); w.Write(TotalStock); w.Write(Profiles.Count);
            foreach (var p in Profiles) { w.Write(p.Id.ToByteArray()); w.Write(p.Revision); w.Write(p.Name); w.Write(p.Lines); }
            WriteRows(w, Lines); WriteRows(w, Stock);
        });
        internal static void WriteRows(BinaryWriter w, IEnumerable<LoadoutEditorRow> rows)
        { var list = rows.ToArray(); w.Write(list.Length); foreach (var row in list) WriteRow(w, row); }
        internal static void WriteRow(BinaryWriter w, LoadoutEditorRow row)
        { w.Write(row.Index); w.Write(row.Target); w.Write(row.Label); w.Write(row.Available); w.Write(row.Resolved); LoadoutWire.Item(w, row.Item); }
        public static int RowBytes(LoadoutEditorRow row)
        { using (var s = new MemoryStream()) { var w = new BinaryWriter(s); WriteRow(w, row); return checked((int)s.Length); } }
        public static List<LoadoutEditorRow> Page(IEnumerable<LoadoutEditorRow> source)
        {
            int bytes = 0; var page = new List<LoadoutEditorRow>();
            foreach (var row in source)
            {
                int size = RowBytes(row);
                if (page.Count >= 6 || bytes + size > LoadoutWire.PageBytes) break;
                bytes += size; page.Add(row);
            }
            return page;
        }
        public static LoadoutEditorView Read(byte[] bytes)
        {
            var v = new LoadoutEditorView();
            LoadoutWire.Decode(bytes, r =>
            {
                v.Message = LoadoutWire.Text(r, 1024); v.Selected = new Guid(LoadoutWire.Bytes(r, 16));
                v.DraftId = new Guid(LoadoutWire.Bytes(r, 16)); v.DraftRevision = r.ReadInt64();
                v.LineStart = LoadoutWire.Count(r, 200); v.NextLine = LoadoutWire.Count(r, 200); v.TotalLines = LoadoutWire.Count(r, 200);
                v.StockStart = LoadoutWire.Count(r, 1000000); v.NextStock = LoadoutWire.Count(r, 1000000); v.TotalStock = LoadoutWire.Count(r, 1000000);
                int profiles = LoadoutWire.Count(r, 100); var ids = new HashSet<Guid>();
                for (int i = 0; i < profiles; i++)
                {
                    var p = new LoadoutSummary { Id = new Guid(LoadoutWire.Bytes(r, 16)), Revision = r.ReadInt64(),
                        Name = LoadoutWire.Text(r, 160), Lines = LoadoutWire.Count(r, 200) };
                    if (p.Id == Guid.Empty || p.Revision < 1 || !ids.Add(p.Id) || LoadoutStore.Name(p.Name) != p.Name)
                        throw new InvalidDataException("Invalid loadout summary.");
                    v.Profiles.Add(p);
                }
                v.Lines = ReadRows(r); v.Stock = ReadRows(r);
                if ((v.Selected != Guid.Empty && !ids.Contains(v.Selected)) || v.NextLine != v.LineStart + v.Lines.Count
                    || v.NextLine > v.TotalLines || v.NextStock != v.StockStart + v.Stock.Count || v.NextStock > v.TotalStock
                    || (v.DraftId == Guid.Empty
                        ? v.DraftRevision != 0 || (v.Selected == Guid.Empty ? v.TotalLines != 0 : v.Profiles.Single(p => p.Id == v.Selected).Lines != v.TotalLines)
                        : v.DraftRevision < 1 || ids.Contains(v.DraftId))
                    || v.Lines.Where((row, i) => row.Index != v.LineStart + i).Any()
                    || v.Stock.Where((row, i) => row.Index != v.StockStart + i).Any())
                    throw new InvalidDataException("Invalid loadout page boundaries.");
            });
            return v;
        }
        private static List<LoadoutEditorRow> ReadRows(BinaryReader r)
        {
            int count = LoadoutWire.Count(r, 6); var rows = new List<LoadoutEditorRow>();
            for (int i = 0; i < count; i++)
            {
                var row = new LoadoutEditorRow { Index = LoadoutWire.Count(r, 1000000), Target = r.ReadInt32(),
                    Label = LoadoutWire.Text(r, 1024), Available = r.ReadInt64(), Resolved = LoadoutWire.Bool(r), Item = LoadoutWire.Item(r) };
                if (row.Target < 0 || row.Available < 0) throw new InvalidDataException("Invalid loadout counts.");
                rows.Add(row);
            }
            return rows;
        }
    }
    public static class LoadoutWire
    {
        public const int MaxBytes = 60 * 1024, PageBytes = 20 * 1024;
        public static byte[] Encode(Action<BinaryWriter> write)
        {
            using (var s = new MemoryStream())
            {
                var w = new BinaryWriter(s); write(w); w.Flush();
                if (s.Length > MaxBytes) throw new InvalidDataException("Loadout message exceeds its bounded transport size.");
                return s.ToArray();
            }
        }
        public static void Decode(byte[] bytes, Action<BinaryReader> read)
        {
            if (bytes == null || bytes.Length > MaxBytes) throw new InvalidDataException("Oversized loadout message.");
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            { read(r); if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing loadout message data."); }
        }
        public static byte[] Bytes(BinaryReader r, int n)
        { var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        public static int Count(BinaryReader r, int max)
        { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid loadout message count."); return n; }
        public static bool Bool(BinaryReader r)
        { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid loadout flag."); return b == 1; }
        public static string Text(BinaryReader r, int max)
        {
            uint n = 0; int shift = 0; byte b;
            do { b = r.ReadByte(); if (shift >= 28 && b > 7) throw new InvalidDataException("Invalid loadout text length."); n |= (uint)(b & 127) << shift; shift += 7; } while ((b & 128) != 0);
            if (n > max) throw new InvalidDataException("Oversized loadout text.");
            return new UTF8Encoding(false, true).GetString(Bytes(r, (int)n));
        }
        public static void Item(BinaryWriter w, LoadoutItem item)
        { w.Write(item.ItemName); var key = item.Key.ToArray(); w.Write(key.Length); w.Write(key); }
        public static LoadoutItem Item(BinaryReader r)
        {
            string name = Text(r, 1024); int length = Count(r, LoadoutItem.MaxKeyBytes);
            if (length == 0) throw new InvalidDataException("Empty loadout item reference.");
            return new LoadoutItem(name, new Storage.ItemKey(Bytes(r, length)));
        }
    }
}
