using System;
using System.IO;
using System.Linq;
using System.Text;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Supply;
using static Harness;

internal static class SupplyProtocolTests
{
    private static SupplyEditRequest Command(SupplyAction action) => new SupplyEditRequest {
        Action = action, Controller = Guid.NewGuid(), BoardRevision = 3, Request = Guid.NewGuid(), RequestRevision = 2,
        Ticket = Guid.NewGuid(), Title = "Bridge", Person = "Steam_123", Allow = true, Target = int.MaxValue, Line = 15,
        Count = int.MaxValue, RequestStart = 126, StockStart = 999996, LineStart = 12 };
    private static SupplyView View() => new SupplyView {
        Available = true, BoardExists = true, Member = true, Owner = true, Controller = Guid.NewGuid(), BoardRevision = 3,
        Request = Guid.NewGuid(), RequestRevision = 2, OwnerName = "Owner", ProjectTitle = "Bridge", TotalRequests = 1, TotalStock = 1, TotalLines = 1,
        Requests = new[] { Project() }, Stock = new[] { new SupplyStockRow { Ticket = Guid.NewGuid(), Label = "Wood" } },
        Lines = new[] { Line(0) }, Members = new[] { "Owner", "Builder" } };
    private static SupplyRequestRow Project() => new SupplyRequestRow { Id = Guid.NewGuid(), Revision = 2, Title = "Bridge", Requester = "Builder", State = "Open" };
    private static SupplyLineRow Line(int index) => new SupplyLineRow { Index = index, Label = "Wood", Target = 30, Credited = 7, Outstanding = 23, Pending = 4 };
    private static void Prepared(SupplyView v, int keyBytes = 16384)
    { v.Permit = Guid.NewGuid(); v.ContributionCount = 5; v.ContributionItem = new LoadoutItem("resourceWood", new ItemKey(new byte[keyBytes])); }
    private static void BadRequest(Action<SupplyEditRequest> change)
    { var q = Command(SupplyAction.Query); change(q); Reject<InvalidDataException>(() => q.Encode(), "Invalid supply command rejected before encoding."); }
    private static void BadView(Action<SupplyView> change)
    { var v = View(); change(v); Reject<InvalidDataException>(() => v.Encode(), "Invalid supply view rejected before encoding."); }
    public static void Run()
    { Requests(); Frames(); Privacy(); Pages(); ReferencesAndUnicode(); FrozenRevision(); }

    private static void Requests()
    {
        foreach (SupplyAction action in Enum.GetValues(typeof(SupplyAction)))
        {
            var q = Command(action); var copy = SupplyEditRequest.Read(q.Encode());
            Check(copy.Action == action && copy.Controller == q.Controller && copy.BoardRevision == q.BoardRevision && copy.Request == q.Request
                && copy.RequestRevision == q.RequestRevision && copy.Ticket == q.Ticket && copy.Title == q.Title && copy.Person == q.Person && copy.Allow
                && copy.Target == int.MaxValue && copy.Count == int.MaxValue && copy.Line == 15 && copy.RequestStart == 126 && copy.StockStart == 999996 && copy.LineStart == 12,
                "Every supply action preserves all bounded metadata and frozen revisions.");
        }
        Check(!typeof(SupplyEditRequest).GetFields().Any(f => f.FieldType == typeof(byte[]) || f.FieldType == typeof(LoadoutItem) || f.Name == "Actor"),
            "Supply commands contain neither actor identity nor item bytes/references.");
        Check(SupplyEditRequest.Read(new SupplyEditRequest().Encode()).Line == -1, "Initial query permits no project/line selection.");
        BadRequest(q => q.Action = (SupplyAction)255); BadRequest(q => q.BoardRevision = -1); BadRequest(q => q.RequestRevision = -1);
        BadRequest(q => q.Line = -2); BadRequest(q => q.Line = 16); BadRequest(q => q.Count = -1); BadRequest(q => q.Target = -1);
        BadRequest(q => q.RequestStart = 129); BadRequest(q => q.StockStart = 1000001); BadRequest(q => q.LineStart = 17);
        BadRequest(q => q.RequestStart = -1); BadRequest(q => q.StockStart = -1); BadRequest(q => q.LineStart = -1);
        BadRequest(q => q.Title = null); BadRequest(q => q.Person = null); BadRequest(q => q.Title = new string('t', 41));
        BadRequest(q => q.Person = new string('p', 257)); BadRequest(q => q.Title = "a\nb"); BadRequest(q => q.Person = "a\tb");
        foreach (SupplyAction action in new[] { SupplyAction.SelectRequest, SupplyAction.AddLine, SupplyAction.Cancel, SupplyAction.Prepare })
        {
            BadRequest(q => { q.Action = action; q.Request = Guid.Empty; });
            BadRequest(q => { q.Action = action; q.RequestRevision = 0; });
        }
        BadRequest(q => { q.Action = SupplyAction.CreateBoard; q.Controller = Guid.Empty; });
        BadRequest(q => { q.Action = SupplyAction.SetMember; q.BoardRevision = 0; });
        BadRequest(q => { q.Action = SupplyAction.SetMember; q.Person = " "; });
        BadRequest(q => { q.Action = SupplyAction.CreateRequest; q.Title = " "; });
        BadRequest(q => { q.Action = SupplyAction.AddLine; q.Ticket = Guid.Empty; });
        BadRequest(q => { q.Action = SupplyAction.AddLine; q.Target = 0; });
        BadRequest(q => { q.Action = SupplyAction.Prepare; q.Line = -1; });
        BadRequest(q => { q.Action = SupplyAction.Prepare; q.Count = 0; });
    }
    private static void Truncated(byte[] bytes, Func<byte[], object> read)
    {
        // Every byte boundary, including the one-item response, must fail closed.
        for (int length = 0; length < bytes.Length; length++)
        {
            byte[] shortened = bytes.Take(length).ToArray();
            Reject<IOException>(() => read(shortened), "A truncated supply frame cannot become a valid command/view.");
        }
        Reject<InvalidDataException>(() => read(bytes.Concat(new byte[] { 0 }).ToArray()), "Trailing supply bytes are rejected.");
    }
    private static void Frames()
    {
        Truncated(Command(SupplyAction.Prepare).Encode(), b => SupplyEditRequest.Read(b));
        var v = View(); Prepared(v, 8); Truncated(v.Encode(), b => SupplyView.Read(b));
        Reject<InvalidDataException>(() => SupplyEditRequest.Read(null), "Null supply command rejected.");
        Reject<InvalidDataException>(() => SupplyView.Read(null), "Null supply view rejected.");
        Reject<InvalidDataException>(() => SupplyEditRequest.Read(new byte[SupplyWire.MaxBytes + 1]), "Oversized supply request rejected before parsing.");
        Reject<InvalidDataException>(() => SupplyView.Read(new byte[SupplyWire.MaxBytes + 1]), "Oversized supply view rejected before parsing.");
        byte[] flag = View().Encode(); flag[0] = 2;
        Reject<InvalidDataException>(() => SupplyView.Read(flag), "Supply bool parser rejects values other than zero/one.");
        var q = Command(SupplyAction.Query); q.Title = "x"; byte[] utf8 = q.Encode(); utf8[66] = 255;
        Reject<DecoderFallbackException>(() => SupplyEditRequest.Read(utf8), "Invalid UTF-8 inside a complete command is rejected.");
        using (var reader = new BinaryReader(new MemoryStream(new byte[] { 2, 195, 40 })))
            Reject<DecoderFallbackException>(() => SupplyWire.Text(reader, 1024), "Text decoding never replaces malformed UTF-8 with a display character.");
        foreach (byte[] bad in new[] { new byte[] { 255, 255, 255, 255, 255 }, new byte[] { 128, 128, 128, 128, 8 } })
            using (var reader = new BinaryReader(new MemoryStream(bad)))
                Reject<InvalidDataException>(() => SupplyWire.Text(reader, 1024), "Malformed seven-bit text length fails closed.");
        using (var reader = new BinaryReader(new MemoryStream(BitConverter.GetBytes(7))))
            Reject<InvalidDataException>(() => SupplyWire.Count(reader, 6), "Array counts are checked before allocation.");
        using (var reader = new BinaryReader(new MemoryStream(BitConverter.GetBytes(-1))))
            Reject<InvalidDataException>(() => SupplyWire.Count(reader, 6), "Negative array count rejected.");
        Reject<InvalidDataException>(() => SupplyWire.Encode(w => w.Write(new byte[SupplyWire.MaxBytes + 1])), "Encoder enforces total frame cap.");
    }
    private static void Privacy()
    {
        var denied = new SupplyView { Available = true, Controller = Guid.NewGuid(), BoardExists = true, Message = "Access denied." };
        Check(!SupplyView.Read(denied.Encode()).Member, "Denied view needs no board revision/private metadata.");
        byte[] forgedDenied = View().Encode(); forgedDenied[2] = forgedDenied[3] = 0;
        Reject<InvalidDataException>(() => SupplyView.Read(forgedDenied), "Decoder rejects an activity frame with nonmember flags.");
        byte[] forgedMember = View().Encode(); forgedMember[3] = 0;
        Reject<InvalidDataException>(() => SupplyView.Read(forgedMember), "Decoder rejects owner member labels carried in an ordinary-member frame.");
        foreach (Action<SupplyView> leak in new Action<SupplyView>[] {
            v => v.Owner = true, v => v.OwnerName = "secret owner", v => v.ProjectTitle = "secret project",
            v => { v.Request = Guid.NewGuid(); v.RequestRevision = 1; },
            v => { v.TotalRequests = 1; v.Requests = new[] { Project() }; },
            v => { v.TotalStock = 1; v.Stock = new[] { new SupplyStockRow { Ticket = Guid.NewGuid(), Label = "secret stock" } }; },
            v => v.Members = new[] { "secret member" }, v => Prepared(v, 8) })
        {
            var v = new SupplyView { Available = true, Controller = Guid.NewGuid(), BoardExists = true }; leak(v);
            Reject<InvalidDataException>(() => v.Encode(), "A denied frame cannot carry hidden activity, membership or preparation.");
        }
        BadView(v => v.Owner = false); BadView(v => v.Members = new[] { "same", "same" });
        BadView(v => v.Members = new string[65]); BadView(v => v.Members = new[] { new string('m', 257) });
        BadView(v => v.Members = new[] { "" }); BadView(v => v.Members = new[] { "line\nbreak" });
        BadView(v => v.OwnerName = new string('o', 257)); BadView(v => v.Message = new string('m', 513));
        BadView(v => v.ProjectTitle = new string('t', 41)); BadView(v => v.Requests[0].Requester = new string('r', 257));
        BadView(v => v.Stock[0].Label = new string('s', 257)); BadView(v => v.Lines[0].Label = new string('l', 257));
        var member = View(); member.Owner = false; member.Members = Array.Empty<string>();
        Check(SupplyView.Read(member.Encode()).Requests.Length == 1, "Ordinary members see activity but not owner membership labels.");
        var held = SupplyView.Read(View().Encode()).Lines[0];
        Check(held.Credited == 7 && held.Pending == 4 && held.Outstanding == 23, "Pending holds are separate from historical credited amounts.");
        BadView(v => v.Lines[0].Pending = -1); BadView(v => v.Lines[0].Pending = 24);
        BadView(v => v.Lines[0].Credited = 31); BadView(v => v.Lines[0].Outstanding = 24); BadView(v => v.Lines[0].Index = 16);
        BadView(v => v.ContributionCount = 1); BadView(v => v.Permit = Guid.NewGuid());
    }
    private static void Pages()
    {
        var projects = Enumerable.Range(0, 128).Select(_ => Project()).ToArray(); int seenRequests = 0, seenLines = 0;
        for (int start = 0; start < 128; start += 6)
        {
            var v = View(); v.TotalRequests = 128; v.RequestStart = start; v.Requests = projects.Skip(start).Take(6).ToArray();
            var page = SupplyView.Read(v.Encode()); seenRequests += page.Requests.Length;
            Check(page.RequestStart == start && page.Requests.Select(r => r.Id).SequenceEqual(projects.Skip(start).Take(6).Select(r => r.Id)), "All 128 retained projects page without hidden/truncated rows.");
        }
        for (int start = 0; start < 16; start += 6)
        {
            var v = View(); v.TotalLines = 16; v.LineStart = start; v.Lines = Enumerable.Range(start, Math.Min(6, 16 - start)).Select(Line).ToArray();
            var page = SupplyView.Read(v.Encode()); seenLines += page.Lines.Length;
            Check(page.Lines.Select(l => l.Index).SequenceEqual(Enumerable.Range(start, Math.Min(6, 16 - start))), "Stable line indices 0..15 survive complete line pagination.");
        }
        Check(seenRequests == 128 && seenLines == 16, "Pagination covers exact request and line caps including final short pages.");
        var stock = View(); stock.TotalStock = 1000000; stock.StockStart = 999996;
        stock.Stock = Enumerable.Range(0, 4).Select(_ => new SupplyStockRow { Ticket = Guid.NewGuid(), Label = "Wood" }).ToArray();
        Check(SupplyView.Read(stock.Encode()).Stock.Length == 4, "Last visible-stock page is complete at the stock cap.");
        BadView(v => v.TotalRequests = 2); BadView(v => v.TotalStock = 2); BadView(v => v.TotalLines = 2);
        BadView(v => v.TotalRequests = 129); BadView(v => v.TotalLines = 17); BadView(v => v.TotalStock = 1000001);
        BadView(v => v.RequestStart = 2); BadView(v => v.LineStart = -1);
        BadView(v => { v.TotalRequests = 7; v.Requests = Enumerable.Range(0, 7).Select(_ => Project()).ToArray(); });
        BadView(v => { v.TotalRequests = 2; v.Requests = new[] { v.Requests[0], v.Requests[0] }; });
        BadView(v => { v.TotalLines = 2; v.Lines = new[] { v.Lines[0], v.Lines[0] }; });
        BadView(v => { v.TotalStock = 2; v.Stock = new[] { v.Stock[0], v.Stock[0] }; });
    }
    private static byte[] RawReference(int bytes)
    {
        byte[] prefix = View().Encode();
        return SupplyWire.Encode(w => {
            w.Write(prefix, 0, prefix.Length - 21); // Replace permit/has-item/count tail with an adversarial reference.
            w.Write(Guid.NewGuid().ToByteArray()); w.Write(true); w.Write("wood"); w.Write(bytes); w.Write(new byte[bytes]); w.Write(1);
        });
    }
    private static void ReferencesAndUnicode()
    {
        var v = View(); Prepared(v); var copy = SupplyView.Read(v.Encode());
        Check(copy.Permit == v.Permit && copy.ContributionItem.Equals(v.ContributionItem) && copy.ContributionItem.Key.ToArray().Length == 16384 && copy.ContributionCount == 5,
            "One exact 16 KiB contribution reference survives the response wire without normalization.");
        Reject<InvalidDataException>(() => SupplyView.Read(RawReference(16385)), "Oversized single reference rejected before reading its bytes.");
        Reject<InvalidDataException>(() => SupplyView.Read(RawReference(0)), "Empty exact reference rejected.");
        byte[] duplicate = v.Encode().Concat(v.ContributionItem.Key.ToArray()).ToArray();
        Reject<InvalidDataException>(() => SupplyView.Read(duplicate), "A second item/reference payload cannot trail the response.");
        var q = Command(SupplyAction.CreateRequest); q.Title = new string('\u754c', 40); q.Person = new string('\u754c', 256);
        var command = SupplyEditRequest.Read(q.Encode());
        Check(command.Title == q.Title && command.Person == q.Person, "Character limits permit valid Unicode without treating byte count as character count.");
        v.Members = Enumerable.Range(0, 50).Select(i => i.ToString("D3") + new string('\u754c', 253)).ToArray();
        Check(SupplyView.Read(v.Encode()).Members.Length == 50, "Bounded Unicode member labels plus the full single reference fit when under the total cap.");
        v.Members = Enumerable.Range(0, 64).Select(i => i.ToString("D3") + new string('\u754c', 253)).ToArray();
        Reject<InvalidDataException>(() => v.Encode(), "Unicode member labels plus reference enforce the complete 60 KiB frame cap.");
        v.Members = Enumerable.Range(0, 64).Select(i => i.ToString("D3") + new string('m', 253)).ToArray();
        Check(SupplyView.Read(v.Encode()).Members.Length == 64, "All 64 unique 256-character owner labels round-trip when the frame fits.");
    }
    private static void FrozenRevision()
    {
        var store = new SupplyBoardStore(Guid.NewGuid()); Guid c = Guid.NewGuid(); store.CreateBoard("owner", c);
        var request = store.CreateRequest("owner", c, store.Get("owner", c).Revision, "Bridge", Array.Empty<LoadoutLine>(), _ => true);
        var item = new LoadoutItem("wood", new ItemKey(new byte[] { 1 }));
        var edit = new SupplyEditRequest { Action = SupplyAction.AddLine, Controller = c, BoardRevision = store.Get("owner", c).Revision,
            Request = request.Id, RequestRevision = request.Revision, Ticket = Guid.NewGuid(), Target = 10 };
        byte[] typed = edit.Encode(); store.SetMember("owner", c, edit.BoardRevision, "builder", true);
        var frozen = SupplyEditRequest.Read(typed);
        Check(frozen.BoardRevision != store.Get("owner", c).Revision && frozen.RequestRevision == request.Revision, "A later refresh cannot rebase a serialized dirty edit.");
        Reject(() => store.AddLine("owner", c, frozen.BoardRevision, frozen.Request, frozen.RequestRevision, item, frozen.Target, _ => true),
            "A stale decoded edit is rejected by the pure authority instead of applying to the new board.");
        frozen.BoardRevision = store.Get("owner", c).Revision;
        store.AddLine("owner", c, frozen.BoardRevision, frozen.Request, frozen.RequestRevision, item, frozen.Target, _ => true);
        var oldRequestRevision = SupplyEditRequest.Read(frozen.Encode()); oldRequestRevision.BoardRevision = store.Get("owner", c).Revision;
        Reject(() => store.AddLine("owner", c, oldRequestRevision.BoardRevision, oldRequestRevision.Request, oldRequestRevision.RequestRevision,
            new LoadoutItem("stone", new ItemKey(new byte[] { 2 })), 1, _ => true), "Refreshing the board alone cannot silently refresh an edited project revision.");
    }
}
