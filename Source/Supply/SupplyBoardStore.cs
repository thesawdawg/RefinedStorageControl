using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RefinedStorageControl.Loadouts;

namespace RefinedStorageControl.Supply
{
    public enum SupplyRequestStatus { Open, InProgress, Fulfilled, Cancelled }
    public enum SupplyContributionStatus { Pending, Completed }
    public sealed class SupplyLine
    {
        public LoadoutItem Item { get; }
        public int Target { get; }
        public int Contributed { get; }
        public int Reserved { get; }
        public int Outstanding => Target - Contributed;
        public int Available => Outstanding - Reserved;
        internal SupplyLine(LoadoutLine line, int contributed, int reserved)
        { Item = line.Item; Target = line.Target; Contributed = contributed; Reserved = reserved; }
    }
    public sealed class SupplyRequest
    {
        public Guid Id { get; }
        public string Requester { get; }
        public string Title { get; }
        public long Revision { get; }
        public SupplyRequestStatus Status { get; }
        public IReadOnlyList<SupplyLine> Lines { get; }
        internal SupplyRequest(SupplyBoardStore.Request r)
        { Id = r.Id; Requester = r.Actor; Title = r.Title; Revision = r.Revision; Status = r.Status;
            Lines = Array.AsReadOnly(r.Lines.Select((l, i) => new SupplyLine(l, r.Credited[i], r.Reserved[i])).ToArray()); }
    }
    public sealed class SupplyBoard
    {
        public Guid World { get; }
        public Guid Controller { get; }
        public string Owner { get; }
        public long Revision { get; }
        public bool Available { get; }
        public IReadOnlyList<string> Members { get; }
        public IReadOnlyList<SupplyRequest> Requests { get; }
        internal SupplyBoard(Guid world, SupplyBoardStore.Board b)
        { World = world; Controller = b.Controller; Owner = b.Owner; Revision = b.Revision; Available = b.Available;
            Members = Array.AsReadOnly(b.Members.OrderBy(m => m, StringComparer.Ordinal).ToArray());
            Requests = Array.AsReadOnly(b.Requests.Values.OrderBy(r => r.Id).Select(r => new SupplyRequest(r)).ToArray()); }
    }
    public sealed class SupplyContribution
    {
        public Guid OperationId { get; }
        public Guid Controller { get; }
        public Guid RequestId { get; }
        public string Actor { get; }
        public LoadoutItem Item { get; }
        public int Requested { get; }
        public int Allowance { get; }
        public int Accepted { get; }
        public SupplyContributionStatus Status { get; }
        internal SupplyContribution(SupplyBoardStore.Operation o, LoadoutItem item)
        { OperationId = o.Id; Controller = o.Controller; RequestId = o.Request; Actor = o.Actor; Item = item;
            Requested = o.Requested; Allowance = o.Allowance; Accepted = o.Accepted; Status = o.Status; }
    }
    public sealed class SupplyContributionPlan
    {
        internal SupplyBoardStore Store;
        public Guid OperationId { get; internal set; }
        public string Actor { get; internal set; }
        public Guid Controller { get; internal set; }
        public Guid RequestId { get; internal set; }
        public LoadoutItem Item { get; internal set; }
        public int Requested { get; internal set; }
        public int Allowance { get; internal set; }
        public long BoardRevision { get; internal set; }
        public long RequestRevision { get; internal set; }
        public SupplyContribution ExistingOperation { get; internal set; }
        internal SupplyContributionPlan() { }
    }
    public sealed class SupplyContributionStart
    {
        public bool IsNew { get; }
        public SupplyContribution Operation { get; }
        internal SupplyContributionStart(bool isNew, SupplyContribution operation) { IsNew = isNew; Operation = operation; }
    }

    // Metadata only, host serialized access. Native creation authority and exact-item eligibility are
    // trusted adapter inputs, separate from membership and ALL storage permissions. Never instantiate items.
    public sealed class SupplyBoardStore
    {
        // Retained requests include closed archive/tombstones. Nothing is evicted to satisfy quotas.
        public const int MaxBoards = 1024, MaxMembers = 64, MaxActiveRequests = 32, MaxRetainedRequests = 128;
        public const int MaxLines = 16, MaxTotalLines = 16384, MaxReceipts = 100000, MaxMetadataBytes = 24 << 20;
        internal sealed class Board
        {
            internal Guid Controller; internal string Owner; internal long Revision = 1; internal bool Available = true;
            internal readonly HashSet<string> Members = new HashSet<string>(StringComparer.Ordinal);
            internal readonly Dictionary<Guid, Request> Requests = new Dictionary<Guid, Request>();
        }
        internal sealed class Request
        {
            internal Guid Id; internal string Actor, Title; internal long Revision = 1; internal SupplyRequestStatus Status;
            internal LoadoutLine[] Lines; internal int[] Credited, Reserved;
        }
        internal sealed class Operation
        {
            internal Guid Id, Controller, Request; internal string Actor; internal int Line, Requested, Allowance, Accepted;
            internal SupplyContributionStatus Status;
        }
        internal readonly Dictionary<Guid, Board> Boards = new Dictionary<Guid, Board>();
        internal readonly Dictionary<Guid, Operation> Operations = new Dictionary<Guid, Operation>();
        internal readonly object Gate = new object();
        internal byte[] PublishedHash;
        internal string PublishedPath;
        internal int MetadataBytes, TotalLines;
        public Guid World { get; }
        public bool Dirty { get; internal set; }
        public SupplyBoardStore(Guid world)
        { Id(world); World = world; }
        internal static void Id(Guid id) { if (id == Guid.Empty) throw new ArgumentException("Missing supply identity."); }
        internal static void Actor(string actor) => LoadoutStore.Actor(actor);
        internal static string Title(string title) => LoadoutStore.Name(title);
        internal void Capacity(int bytes, int lines = 0)
        { if (bytes > MaxMetadataBytes - MetadataBytes || lines > MaxTotalLines - TotalLines) throw new InvalidOperationException("Supply metadata quota reached; nothing changed."); }
        internal static int TextSize(string text) => Encoding.UTF8.GetByteCount(text) + 4;
        internal static int BoardSize(Board b) => 64 + TextSize(b.Owner) + b.Members.Sum(TextSize);
        internal static int RequestSize(Request r) => 64 + TextSize(r.Actor) + TextSize(r.Title) + r.Lines.Sum(l => l.Item.Size + 16);
        internal static int OperationSize(Operation o) => 96 + TextSize(o.Actor);
        private Board Member(string actor, Guid controller)
        {
            Actor(actor); Id(controller);
            if (!Boards.TryGetValue(controller, out var b) || !b.Members.Contains(actor)) throw new InvalidOperationException("Supply board unavailable to this member.");
            return b;
        }
        private static void Version(Board b, long revision)
        { if (b.Revision != revision || revision == long.MaxValue) throw new InvalidOperationException("Supply board changed; refresh first."); }
        private static void Version(Request r, long revision)
        { if (r.Revision != revision || revision == long.MaxValue) throw new InvalidOperationException("Supply request changed; refresh first."); }
        private static void Available(Board b)
        { if (!b.Available) throw new InvalidOperationException("Supply controller removed; metadata is archived."); }
        private static Request Find(Board b, Guid id)
        { if (!b.Requests.TryGetValue(id, out var r)) throw new InvalidOperationException("Supply request unavailable."); return r; }
        private void Changed(Board b, Request r = null) { b.Revision++; if (r != null) r.Revision++; Dirty = true; }
        public SupplyBoard Get(string actor, Guid controller)
        { lock (Gate) return new SupplyBoard(World, Member(actor, controller)); }
        public bool Exists(Guid controller)
        { lock (Gate) return Boards.ContainsKey(controller); }
        public bool IsMember(string actor, Guid controller)
        { lock (Gate) { Actor(actor); return Boards.TryGetValue(controller, out var b) && b.Members.Contains(actor); } }
        // Caller must establish native controller-modification authority before invoking this method.
        public SupplyBoard CreateBoard(string owner, Guid controller)
        {
            lock (Gate)
            {
                Actor(owner); Id(controller);
                if (Boards.ContainsKey(controller) || Boards.Count >= MaxBoards) throw new InvalidOperationException("Supply board identity or quota conflict.");
                var b = new Board { Controller = controller, Owner = owner }; b.Members.Add(owner);
                int bytes = BoardSize(b); Capacity(bytes); Boards.Add(controller, b); MetadataBytes += bytes; Dirty = true;
                return new SupplyBoard(World, b);
            }
        }
        public SupplyBoard SetMember(string owner, Guid controller, long revision, string member, bool allowed)
        {
            lock (Gate)
            {
                var b = Member(owner, controller); Available(b); Version(b, revision); Actor(member);
                if (b.Owner != owner || member == b.Owner && !allowed) throw new InvalidOperationException("Only owner manages membership; owner cannot be revoked.");
                if (b.Members.Contains(member) == allowed) return new SupplyBoard(World, b);
                int bytes = TextSize(member);
                if (allowed) { if (b.Members.Count >= MaxMembers) throw new InvalidOperationException("Supply member quota reached."); Capacity(bytes); b.Members.Add(member); MetadataBytes += bytes; }
                else { b.Members.Remove(member); MetadataBytes -= bytes; }
                Changed(b); return new SupplyBoard(World, b);
            }
        }
        public SupplyRequest CreateRequest(string actor, Guid controller, long boardRevision, string title,
            IEnumerable<LoadoutLine> lines, Func<LoadoutItem, bool> eligible)
        {
            lock (Gate)
            {
                var b = Member(actor, controller); Available(b); Version(b, boardRevision); title = Title(title);
                if (lines == null || eligible == null) throw new ArgumentNullException();
                var rows = lines.Take(MaxLines + 1).ToArray();
                if (rows.Length > MaxLines || rows.Any(l => l == null || !eligible(l.Item))
                    || rows.Select(l => l.Item).Distinct().Count() != rows.Length) throw new ArgumentException("Invalid or ineligible exact supply lines.");
                if (b.Requests.Count >= MaxRetainedRequests || b.Requests.Values.Count(r => r.Status == SupplyRequestStatus.Open || r.Status == SupplyRequestStatus.InProgress) >= MaxActiveRequests)
                    throw new InvalidOperationException("Supply request quota reached; retained history is never evicted.");
                var r = new Request { Id = Guid.NewGuid(), Actor = actor, Title = title, Lines = rows, Credited = new int[rows.Length], Reserved = new int[rows.Length] };
                int bytes = RequestSize(r); Capacity(bytes, rows.Length); b.Requests.Add(r.Id, r); MetadataBytes += bytes; TotalLines += rows.Length;
                Changed(b); return new SupplyRequest(r);
            }
        }
        // Draft construction only. Append stable indices; no remove/reindex/edit after any operation,
        // including zero-completion tombstones, has ever been associated with this request.
        public SupplyRequest AddLine(string actor, Guid controller, long boardRevision, Guid request, long requestRevision,
            LoadoutItem item, int target, Func<LoadoutItem, bool> eligible)
        {
            lock (Gate)
            {
                var b = Member(actor, controller); Available(b); Version(b, boardRevision); var r = Find(b, request); Version(r, requestRevision);
                if (r.Actor != actor || r.Status != SupplyRequestStatus.Open || Operations.Values.Any(o => o.Controller == controller && o.Request == request))
                    throw new InvalidOperationException("Only requester may append lines to an unstarted Open draft.");
                if (item == null || target <= 0 || eligible == null || !eligible(item) || r.Lines.Any(l => l.Item.Equals(item)))
                    throw new ArgumentException("Invalid, ineligible or duplicate exact supply line.");
                if (r.Lines.Length >= MaxLines) throw new InvalidOperationException("Supply request line quota reached.");
                int bytes = item.Size + 16; Capacity(bytes, 1);
                var rows = r.Lines.Concat(new[] { new LoadoutLine(item, target) }).ToArray();
                var credited = new int[rows.Length]; var reserved = new int[rows.Length];
                Array.Copy(r.Credited, credited, r.Credited.Length); Array.Copy(r.Reserved, reserved, r.Reserved.Length);
                r.Lines = rows; r.Credited = credited; r.Reserved = reserved; MetadataBytes += bytes; TotalLines++;
                Changed(b, r); return new SupplyRequest(r);
            }
        }
        public SupplyRequest CancelRequest(string actor, Guid controller, long boardRevision, Guid request, long requestRevision)
        {
            lock (Gate)
            {
                var b = Member(actor, controller); Available(b); Version(b, boardRevision); var r = Find(b, request); Version(r, requestRevision);
                if (actor != b.Owner && actor != r.Actor) throw new InvalidOperationException("Only requester or owner may cancel.");
                if (r.Status == SupplyRequestStatus.Cancelled) return new SupplyRequest(r);
                if (r.Status == SupplyRequestStatus.Fulfilled) throw new InvalidOperationException("Fulfilled supply requests are final.");
                r.Status = SupplyRequestStatus.Cancelled; Changed(b, r); return new SupplyRequest(r);
            }
        }
        // Native removal only. Permanent tombstone: never revive/reassign this Guid to a replacement.
        public void MarkUnavailable(Guid controller, long revision)
        {
            lock (Gate)
            {
                if (!Boards.TryGetValue(controller, out var b)) throw new InvalidOperationException("Unknown supply board.");
                Version(b, revision); if (!b.Available) return; b.Available = false; Changed(b);
            }
        }
        // Trusted native lifecycle hook; safe without a member identity, including repeated removal.
        public bool Archive(Guid controller)
        {
            lock (Gate)
            {
                Id(controller);
                if (!Boards.TryGetValue(controller, out var b) || !b.Available) return false;
                Version(b, b.Revision); b.Available = false; Changed(b); return true;
            }
        }
        private SupplyContribution Snapshot(Operation o) => new SupplyContribution(o, Find(Boards[o.Controller], o.Request).Lines[o.Line].Item);
        public SupplyContribution GetContribution(string actor, Guid controller, Guid operation)
        { lock (Gate) { Member(actor, controller); return Operations.TryGetValue(operation, out var o) && o.Controller == controller ? Snapshot(o) : null; } }
        public SupplyContribution[] ListContributions(string actor, Guid controller)
        { lock (Gate) { Member(actor, controller); return Operations.Values.Where(o => o.Controller == controller).OrderBy(o => o.Id).Select(Snapshot).ToArray(); } }
        public SupplyContributionPlan PlanContribution(Guid operation, string actor, Guid controller, Guid request,
            LoadoutItem item, int requested, long boardRevision, long requestRevision, Func<LoadoutItem, bool> eligible)
        {
            lock (Gate)
            {
                Id(operation); var b = Member(actor, controller); var r = Find(b, request);
                if (item == null || requested <= 0 || eligible == null || !eligible(item)) throw new ArgumentException("Invalid supply contribution.");
                int line = Array.FindIndex(r.Lines, l => l.Item.Equals(item));
                if (line < 0) throw new ArgumentException("Contribution must exactly match a requested line.");
                var p = new SupplyContributionPlan { Store = this, OperationId = operation, Actor = actor, Controller = controller,
                    RequestId = request, Item = item, Requested = requested, BoardRevision = boardRevision, RequestRevision = requestRevision };
                if (Operations.TryGetValue(operation, out var old))
                {
                    if (old.Actor != actor || old.Controller != controller || old.Request != request || old.Line != line || old.Requested != requested)
                        throw new InvalidOperationException("Supply operation identity conflict.");
                    p.ExistingOperation = Snapshot(old); return p;
                }
                Available(b); Version(b, boardRevision); Version(r, requestRevision);
                if (r.Status == SupplyRequestStatus.Fulfilled || r.Status == SupplyRequestStatus.Cancelled) throw new InvalidOperationException("Supply request closed.");
                p.Allowance = Math.Min(requested, r.Lines[line].Target - r.Credited[line] - r.Reserved[line]);
                if (p.Allowance <= 0) throw new InvalidOperationException("Supply line has no unreserved allowance.");
                if (Operations.Count >= MaxReceipts) throw new InvalidOperationException("Supply receipt quota reached.");
                Capacity(96 + TextSize(actor)); return p;
            }
        }
        public SupplyContributionStart BeginContribution(SupplyContributionPlan plan)
        {
            lock (Gate)
            {
                if (plan == null || plan.Store != this) throw new ArgumentException("Foreign supply plan.");
                // Eligibility was captured by the trusted preflight. Native authority is revalidated by caller.
                var p = PlanContribution(plan.OperationId, plan.Actor, plan.Controller, plan.RequestId, plan.Item, plan.Requested,
                    plan.BoardRevision, plan.RequestRevision, _ => true);
                if (p.ExistingOperation != null) return new SupplyContributionStart(false, p.ExistingOperation);
                var b = Boards[p.Controller]; var r = Find(b, p.RequestId); int line = Array.FindIndex(r.Lines, l => l.Item.Equals(p.Item));
                var o = new Operation { Id = p.OperationId, Actor = p.Actor, Controller = p.Controller, Request = p.RequestId,
                    Line = line, Requested = p.Requested, Allowance = p.Allowance };
                Operations.Add(o.Id, o); MetadataBytes += OperationSize(o); r.Reserved[line] += o.Allowance; Changed(b, r);
                return new SupplyContributionStart(true, Snapshot(o));
            }
        }
        public SupplyContributionStart BeginContribution(Guid operation, string actor, Guid controller, Guid request, LoadoutItem item,
            int requested, long boardRevision, long requestRevision, Func<LoadoutItem, bool> eligible)
        { lock (Gate) return BeginContribution(PlanContribution(operation, actor, controller, request, item, requested, boardRevision, requestRevision, eligible)); }
        // TRUSTED accepted routing result only. Persist Begin BEFORE deposit, Complete AFTER deposit.
        // A pending record is never replayed, refunded, cleared, or automatically credited after restart.
        // Complete remains legal after revocation/cancellation/removal to settle already-begun routing.
        public SupplyContribution CompleteContribution(Guid operation, int accepted)
        {
            lock (Gate)
            {
                if (!Operations.TryGetValue(operation, out var o)) throw new InvalidOperationException("Supply operation was not begun.");
                if (accepted < 0 || accepted > o.Allowance) throw new ArgumentException("Accepted quantity exceeds reserved allowance.");
                if (o.Status == SupplyContributionStatus.Completed)
                { if (o.Accepted != accepted) throw new InvalidOperationException("Supply receipt result conflict."); return Snapshot(o); }
                var b = Boards[o.Controller]; var r = Find(b, o.Request); Version(b, b.Revision); Version(r, r.Revision);
                o.Accepted = accepted; o.Status = SupplyContributionStatus.Completed; r.Reserved[o.Line] -= o.Allowance; r.Credited[o.Line] += accepted;
                if (r.Status != SupplyRequestStatus.Cancelled) r.Status = r.Lines.Select((l, i) => r.Credited[i] == l.Target).All(x => x)
                    ? SupplyRequestStatus.Fulfilled : r.Credited.Any(n => n > 0) ? SupplyRequestStatus.InProgress : SupplyRequestStatus.Open;
                Changed(b, r); return Snapshot(o);
            }
        }
    }
}
