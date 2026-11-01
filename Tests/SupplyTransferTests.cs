using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Routing;
using RefinedStorageControl.Supply;
using static Harness;

internal static class SupplyTransferTests
{
    public static void Run()
    {
        var world = Guid.NewGuid(); var controller = Guid.NewGuid(); var item = LoadoutTests.Item("wood", 1);
        var boards = new SupplyBoardStore(world); boards.CreateBoard("owner", controller);
        boards.SetMember("owner", controller, boards.Get("owner", controller).Revision, "friend", true);
        var request = boards.CreateRequest("owner", controller, boards.Get("owner", controller).Revision, "Horde repairs",
            new[] { new LoadoutLine(item, 10) }, _ => true);
        var operation = Guid.NewGuid();
        var start = boards.BeginContribution(operation, "friend", controller, request.Id, item, 100,
            boards.Get("friend", controller).Revision, request.Revision, _ => true);
        int source = 100, stored = 0, upload = Math.Min(source, start.Operation.Allowance); source -= upload;
        Check(upload == 10 && source == 90, "Explicit contribution debits only reserved request headroom; excess never leaves the source stack.");
        stored += 4; var completed = boards.CompleteContribution(operation, 4); int returned = upload - completed.Accepted;
        var epoch = Guid.NewGuid(); var guard = new TransferReplyGuard(epoch, 1, item.Key, upload, true);
        Check(guard.TryConsume(epoch, 1, item.Key, returned, upload, 4, false), "Store conservation checks bind partial accepted/returned amounts to the original uploaded count.");
        var held = new RetainedDelivery(returned); int calls = 0;
        Check(!held.TryApply(0, n => { calls++; source += n; return 0; }) && calls == 0 && held.Remaining == 6,
            "Full backpack retains the entire refused remainder without a placement callback or drop.");
        Check(held.TryApply(6, n => { source += n; return 0; }) && source == 96 && stored == 4 && source + stored == 100,
            "Later room returns only the original six items, preserving source plus accepted storage totals.");
        Check(!guard.TryConsume(epoch, 1, item.Key, returned, upload, 4, false), "Duplicate Store reply cannot deliver a second contribution return.");
        boards.CompleteContribution(operation, 4);
        Check(boards.Get("friend", controller).Requests.Single().Lines.Single().Contributed == 4,
            "Reprocessing known accepted outcome never credits the request twice.");
        var replay = boards.BeginContribution(operation, "friend", controller, request.Id, item, 100,
            boards.Get("friend", controller).Revision, boards.Get("friend", controller).Requests.Single().Revision, _ => true);
        Check(!replay.IsNew && replay.Operation.Accepted == 4, "Old operation is a retained result, never permission to route again.");
        var r = boards.Get("friend", controller).Requests.Single(); var second = Guid.NewGuid();
        var begun = boards.BeginContribution(second, "friend", controller, r.Id, item, 6, boards.Get("friend", controller).Revision, r.Revision, _ => true);
        Check(begun.Operation.Allowance == 6, "A new explicit operation can request only the actual remaining count.");
        boards.SetMember("owner", controller, boards.Get("owner", controller).Revision, "friend", false);
        Reject<InvalidOperationException>(() => boards.Get("friend", controller), "Revoked membership immediately prevents further board/project inspection.");
        boards.CompleteContribution(second, 0);
        Check(boards.Get("owner", controller).Requests.Single().Lines.Single().Reserved == 0, "Known unexecuted revoked approval settles zero without credit or inventory replay.");
        r = boards.Get("owner", controller).Requests.Single(); var last = Guid.NewGuid();
        boards.BeginContribution(last, "owner", controller, r.Id, item, 6, boards.Get("owner", controller).Revision, r.Revision, _ => true);
        boards.CompleteContribution(last, 6); stored += 6;
        Check(boards.Get("owner", controller).Requests.Single().Status == SupplyRequestStatus.Fulfilled, "Only accepted contributions fulfill every material line.");
        stored = 0;
        Check(boards.Get("owner", controller).Requests.Single().Status == SupplyRequestStatus.Fulfilled && stored == 0,
            "Withdrawing contributed materials is independent of historical fulfillment and cannot reopen a project.");
        var pendingRequest = boards.CreateRequest("owner", controller, boards.Get("owner", controller).Revision, "Interrupted",
            new[] { new LoadoutLine(item, 8) }, _ => true); var uncertain = Guid.NewGuid();
        boards.BeginContribution(uncertain, "owner", controller, pendingRequest.Id, item, 8, boards.Get("owner", controller).Revision, pendingRequest.Revision, _ => true);
        SupplyBoardStore restarted;
        using (var bytes = new System.IO.MemoryStream())
        {
            var writer = new System.IO.BinaryWriter(bytes); SupplyBoardSerializer.Write(writer, boards); writer.Flush(); bytes.Position = 0;
            restarted = SupplyBoardSerializer.Read(new System.IO.BinaryReader(bytes), world);
        }
        var waiting = restarted.Get("owner", controller).Requests.Single(p => p.Id == pendingRequest.Id);
        Check(waiting.Lines.Single().Contributed == 0 && waiting.Lines.Single().Reserved == 8 && waiting.Lines.Single().Available == 0,
            "Restarted uncertain routing stays held metadata, not guessed accepted credit or permission for another deposit.");
        Check(!restarted.BeginContribution(uncertain, "owner", controller, waiting.Id, item, 8,
            restarted.Get("owner", controller).Revision, waiting.Revision, _ => true).IsNew, "Interrupted operation ID is never republished after restart.");
        Reject<InvalidOperationException>(() => restarted.BeginContribution(Guid.NewGuid(), "owner", controller, waiting.Id, item, 1,
            restarted.Get("owner", controller).Revision, waiting.Revision, _ => true), "Uncertain held headroom cannot be overwritten by a fresh contribution.");
        var search = new SupplyEditRequest { Search = "forged iron" };
        Check(SupplyEditRequest.Read(search.Encode()).Search == search.Search, "Public material catalog search is bounded metadata, not an uploaded item reference.");
        Reject<InvalidDataException>(() => new SupplyEditRequest { Search = new string('x', 81) }.Encode(), "Catalog search length is bounded.");
    }
}
