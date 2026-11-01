using System;
using System.IO;
using System.Linq;
using System.Text;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Supply
{
    // Metadata commands only. SupplyRequest is already the pure board-model snapshot.
    // Actor comes from the authenticated native connection; Ticket is a host-issued
    // visible-stock selection, never an uploaded item. Prepare does not move inventory.
    public enum SupplyAction : byte { Query = 0, CreateBoard = 1, SetMember = 2, CreateRequest = 3,
        SelectRequest = 4, AddLine = 5, Cancel = 6, Prepare = 7, Close = 8 }

    public sealed class SupplyEditRequest
    {
        public SupplyAction Action;
        public Guid Controller, Request, Ticket;
        public long BoardRevision, RequestRevision;
        public string Title = "", Person = "";
        public string Search = "";
        public bool Allow;
        public int Target, Line = -1, Count, RequestStart, StockStart, LineStart;

        // Wire order is fixed here; no native or custody fields belong in this frame.
        public byte[] Encode() => SupplyWire.Encode(w => {
            Validate(); w.Write((byte)Action); w.Write(Controller.ToByteArray()); w.Write(BoardRevision);
            w.Write(Request.ToByteArray()); w.Write(RequestRevision); w.Write(Ticket.ToByteArray());
            w.Write(Title); w.Write(Person); w.Write(Allow); w.Write(Target); w.Write(Line); w.Write(Count);
            w.Write(RequestStart); w.Write(StockStart); w.Write(LineStart);
            w.Write(Search);
        });
        public static SupplyEditRequest Read(byte[] bytes)
        {
            var q = new SupplyEditRequest(); SupplyWire.Decode(bytes, r => {
                q.Action = (SupplyAction)r.ReadByte(); q.Controller = SupplyWire.Guid(r); q.BoardRevision = r.ReadInt64();
                q.Request = SupplyWire.Guid(r); q.RequestRevision = r.ReadInt64(); q.Ticket = SupplyWire.Guid(r);
                q.Title = SupplyWire.Text(r, 160); q.Person = SupplyWire.Text(r, 1024); q.Allow = SupplyWire.Bool(r);
                q.Target = r.ReadInt32(); q.Line = r.ReadInt32(); q.Count = r.ReadInt32();
                q.RequestStart = r.ReadInt32(); q.StockStart = r.ReadInt32(); q.LineStart = r.ReadInt32(); q.Search = SupplyWire.Text(r, 320); q.Validate();
            }); return q;
        }
        private void Validate()
        {
            SupplyWire.CheckText(Title, 40); SupplyWire.CheckText(Person, 256);
            SupplyWire.CheckText(Search, 80);
            if (!Enum.IsDefined(typeof(SupplyAction), Action) || BoardRevision < 0 || RequestRevision < 0
                || Target < 0 || Count < 0 || Line < -1 || Line >= 16 || RequestStart < 0 || RequestStart > 128
                || StockStart < 0 || StockStart > 1000000 || LineStart < 0 || LineStart > 16)
                throw new InvalidDataException("Invalid supply command.");
            if (Action == SupplyAction.Query || Action == SupplyAction.Close) return;
            if (Controller == Guid.Empty || Action != SupplyAction.CreateBoard && BoardRevision < 1
                || Action == SupplyAction.SetMember && string.IsNullOrWhiteSpace(Person)
                || Action == SupplyAction.CreateRequest && string.IsNullOrWhiteSpace(Title))
                throw new InvalidDataException("Missing supply board or edit input.");
            if ((Action == SupplyAction.SelectRequest || Action == SupplyAction.AddLine || Action == SupplyAction.Cancel || Action == SupplyAction.Prepare)
                && (Request == Guid.Empty || RequestRevision < 1)) throw new InvalidDataException("Missing supply project selection.");
            if (Action == SupplyAction.AddLine && (Ticket == Guid.Empty || Target < 1)
                || Action == SupplyAction.Prepare && (Line < 0 || Count < 1)) throw new InvalidDataException("Missing supply item/amount selection.");
        }
    }
    public sealed class SupplyRequestRow
    {
        public Guid Id;
        public long Revision;
        public string Title = "", Requester = "", State = "";
    }
    public sealed class SupplyLineRow
    {
        public int Index, Target, Credited, Outstanding, Pending;
        public string Label = "";
    }
    public sealed class SupplyStockRow
    {
        public Guid Ticket;
        public string Label = "";
    }
    public sealed class SupplyView
    {
        public const int PageSize = 6;
        public bool Available, BoardExists, Member, Owner;
        public Guid Controller, Request, Permit;
        public long BoardRevision, RequestRevision;
        public string Message = "", OwnerName = "", ProjectTitle = "";
        public SupplyRequestRow[] Requests = Array.Empty<SupplyRequestRow>();
        public SupplyLineRow[] Lines = Array.Empty<SupplyLineRow>();
        public SupplyStockRow[] Stock = Array.Empty<SupplyStockRow>();
        public string[] Members = Array.Empty<string>();
        public int RequestStart, TotalRequests, StockStart, TotalStock, LineStart, TotalLines, ContributionCount;
        // The ONLY item reference on the wire: one exact, bounded host-selected
        // contribution reference in a response. This is not an inventory grant.
        public LoadoutItem ContributionItem;
        public byte[] Encode() => SupplyWire.Encode(w => {
            Validate(); w.Write(Available); w.Write(BoardExists); w.Write(Member); w.Write(Owner);
            w.Write(Controller.ToByteArray()); w.Write(BoardRevision); w.Write(Request.ToByteArray()); w.Write(RequestRevision);
            w.Write(Message); w.Write(OwnerName); w.Write(ProjectTitle);
            w.Write(RequestStart); w.Write(TotalRequests); w.Write(StockStart); w.Write(TotalStock); w.Write(LineStart); w.Write(TotalLines);
            w.Write(Requests.Length); foreach (var row in Requests) { w.Write(row.Id.ToByteArray()); w.Write(row.Revision); w.Write(row.Title); w.Write(row.Requester); w.Write(row.State); }
            w.Write(Lines.Length); foreach (var row in Lines) { w.Write(row.Index); w.Write(row.Label); w.Write(row.Target); w.Write(row.Credited); w.Write(row.Outstanding); w.Write(row.Pending); }
            w.Write(Stock.Length); foreach (var row in Stock) { w.Write(row.Ticket.ToByteArray()); w.Write(row.Label); }
            w.Write(Members.Length); foreach (var member in Members) w.Write(member);
            w.Write(Permit.ToByteArray()); w.Write(ContributionItem != null);
            if (ContributionItem != null) LoadoutWire.Item(w, ContributionItem);
            w.Write(ContributionCount);
        });
        public static SupplyView Read(byte[] bytes)
        {
            var v = new SupplyView(); SupplyWire.Decode(bytes, r => {
                v.Available = SupplyWire.Bool(r); v.BoardExists = SupplyWire.Bool(r); v.Member = SupplyWire.Bool(r); v.Owner = SupplyWire.Bool(r);
                v.Controller = SupplyWire.Guid(r); v.BoardRevision = r.ReadInt64(); v.Request = SupplyWire.Guid(r); v.RequestRevision = r.ReadInt64();
                v.Message = SupplyWire.Text(r, 2048); v.OwnerName = SupplyWire.Text(r, 1024); v.ProjectTitle = SupplyWire.Text(r, 160);
                v.RequestStart = r.ReadInt32(); v.TotalRequests = r.ReadInt32(); v.StockStart = r.ReadInt32(); v.TotalStock = r.ReadInt32(); v.LineStart = r.ReadInt32(); v.TotalLines = r.ReadInt32();
                v.Requests = new SupplyRequestRow[SupplyWire.Count(r, PageSize)];
                for (int i = 0; i < v.Requests.Length; i++) v.Requests[i] = new SupplyRequestRow { Id = SupplyWire.Guid(r), Revision = r.ReadInt64(),
                    Title = SupplyWire.Text(r, 160), Requester = SupplyWire.Text(r, 1024), State = SupplyWire.Text(r, 128) };
                v.Lines = new SupplyLineRow[SupplyWire.Count(r, PageSize)];
                for (int i = 0; i < v.Lines.Length; i++) v.Lines[i] = new SupplyLineRow { Index = r.ReadInt32(), Label = SupplyWire.Text(r, 1024),
                    Target = r.ReadInt32(), Credited = r.ReadInt32(), Outstanding = r.ReadInt32(), Pending = r.ReadInt32() };
                v.Stock = new SupplyStockRow[SupplyWire.Count(r, PageSize)];
                for (int i = 0; i < v.Stock.Length; i++) v.Stock[i] = new SupplyStockRow { Ticket = SupplyWire.Guid(r), Label = SupplyWire.Text(r, 1024) };
                v.Members = new string[SupplyWire.Count(r, 64)]; for (int i = 0; i < v.Members.Length; i++) v.Members[i] = SupplyWire.Text(r, 1024);
                v.Permit = SupplyWire.Guid(r); if (SupplyWire.Bool(r)) v.ContributionItem = LoadoutWire.Item(r);
                v.ContributionCount = r.ReadInt32(); v.Validate();
            }); return v;
        }
        private void Validate()
        {
            SupplyWire.CheckText(Message, 512, true); SupplyWire.CheckText(OwnerName, 256); SupplyWire.CheckText(ProjectTitle, 40);
            if (BoardRevision < 0 || RequestRevision < 0 || ContributionCount < 0 || Available && Controller == Guid.Empty
                || Member && !BoardExists || Owner && !Member || Member && BoardRevision < 1
                || Request != Guid.Empty && (!Member || RequestRevision < 1) || Request == Guid.Empty && (RequestRevision != 0 || ProjectTitle.Length != 0 || TotalLines != 0))
                throw new InvalidDataException("Invalid supply view identity.");
            Page(RequestStart, TotalRequests, 128, Requests?.Length ?? -1); Page(StockStart, TotalStock, 1000000, Stock?.Length ?? -1);
            Page(LineStart, TotalLines, 16, Lines?.Length ?? -1);
            if (Members == null || Members.Length > 64 || !Owner && Members.Length != 0 || Members.Distinct(StringComparer.Ordinal).Count() != Members.Length)
                throw new InvalidDataException("Invalid supply membership page.");
            foreach (string person in Members) { SupplyWire.CheckText(person, 256); if (string.IsNullOrWhiteSpace(person)) throw new InvalidDataException("Empty supply member."); }
            foreach (var row in Requests)
            {
                if (row == null || row.Id == Guid.Empty || row.Revision < 1) throw new InvalidDataException("Invalid supply project row.");
                SupplyWire.CheckText(row.Title, 40); SupplyWire.CheckText(row.Requester, 256); SupplyWire.CheckText(row.State, 32);
            }
            foreach (var row in Lines)
            {
                if (row == null || row.Index < LineStart || row.Index >= LineStart + Lines.Length || row.Target < 1
                    || row.Credited < 0 || row.Credited > row.Target || row.Outstanding != row.Target - row.Credited || row.Pending < 0 || row.Pending > row.Outstanding)
                    throw new InvalidDataException("Invalid supply line row.");
                SupplyWire.CheckText(row.Label, 256);
            }
            foreach (var row in Stock)
            {
                if (row == null || row.Ticket == Guid.Empty) throw new InvalidDataException("Invalid supply stock ticket.");
                SupplyWire.CheckText(row.Label, 256);
            }
            if (Requests.Select(r => r.Id).Distinct().Count() != Requests.Length || Lines.Select(r => r.Index).Distinct().Count() != Lines.Length
                || Stock.Select(r => r.Ticket).Distinct().Count() != Stock.Length) throw new InvalidDataException("Duplicate supply rows.");
            if (!Member && (OwnerName.Length != 0 || ProjectTitle.Length != 0 || Request != Guid.Empty || TotalRequests != 0 || TotalStock != 0 || TotalLines != 0 || Members.Length != 0))
                throw new InvalidDataException("Private supply content in denied view.");
            bool prepared = Permit != Guid.Empty;
            if (prepared != (ContributionItem != null) || prepared != (ContributionCount > 0)
                || prepared && (!Available || !Member || Request == Guid.Empty || ContributionItem.Key.RawBytes.Length < 1
                    || ContributionItem.Key.RawBytes.Length > LoadoutItem.MaxKeyBytes)) throw new InvalidDataException("Invalid supply preparation.");
        }
        private static void Page(int start, int total, int max, int count)
        { if (total < 0 || total > max || start < 0 || start > total || count != Math.Min(PageSize, total - start)) throw new InvalidDataException("Incomplete supply page."); }
    }
    public static class SupplyWire
    {
        public const int MaxBytes = 60 * 1024;
        public static byte[] Encode(Action<BinaryWriter> write)
        {
            using (var m = new MemoryStream()) {
                var w = new BinaryWriter(m, new UTF8Encoding(false, true)); write(w); w.Flush();
                if (m.Length > MaxBytes) throw new InvalidDataException("Oversized supply frame."); return m.ToArray();
            }
        }
        public static void Decode(byte[] bytes, Action<BinaryReader> read)
        {
            if (bytes == null || bytes.Length > MaxBytes) throw new InvalidDataException("Oversized supply frame.");
            using (var r = new BinaryReader(new MemoryStream(bytes), new UTF8Encoding(false, true))) {
                read(r); if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing supply data.");
            }
        }
        public static byte[] Bytes(BinaryReader r, int n)
        { if (n < 0 || n > MaxBytes) throw new InvalidDataException("Invalid supply byte length."); var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        public static Guid Guid(BinaryReader r) => new Guid(Bytes(r, 16));
        public static int Count(BinaryReader r, int max)
        { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid supply count."); return n; }
        public static bool Bool(BinaryReader r)
        { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid supply flag."); return b == 1; }
        public static string Text(BinaryReader r, int max)
        {
            uint n = 0;
            for (int i = 0; i < 5; i++) {
                byte b = r.ReadByte(); if (i == 4 && b > 7) throw new InvalidDataException("Invalid supply text length."); n |= (uint)(b & 127) << (i * 7);
                if ((b & 128) == 0) { if (n > max) throw new InvalidDataException("Oversized supply text."); return new UTF8Encoding(false, true).GetString(Bytes(r, (int)n)); }
            }
            throw new InvalidDataException("Invalid supply text length.");
        }
        internal static void CheckText(string text, int max, bool multiline = false)
        { if (text == null || text.Length > max || text.Any(c => char.IsControl(c) && !(multiline && (c == '\n' || c == '\r' || c == '\t')))) throw new InvalidDataException("Invalid supply text."); }
    }
}
