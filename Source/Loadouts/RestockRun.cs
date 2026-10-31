using System;
using System.Linq;

namespace RefinedStorageControl.Loadouts
{
    public enum RestockState { Ready, Waiting, Stopping, RecoveryRequired, Completed, Cancelled }
    public enum RestockGate { Ready, BudgetWait, Unavailable, Denied, Unresolved, NoRoom }
    public enum RestockLineState { Pending, Filled, Partial, Unavailable, Denied, Unresolved, NoRoom, Cancelled }

    // Trusted adapter observation, not authority to mutate inventory. Recheck immediately at dispatch.
    public sealed class RestockCheck
    {
        public long Held { get; }
        public long Available { get; }
        public int Room { get; }
        public int MaxBatch { get; }
        public RestockGate Gate { get; }
        public RestockCheck(long held, long available, int room, int maxBatch, RestockGate gate = RestockGate.Ready)
        {
            if (held < 0 || available < 0 || room < 0 || maxBatch < 1 || !Enum.IsDefined(typeof(RestockGate), gate))
                throw new ArgumentException("Invalid restock observation.");
            Held = held; Available = available; Room = room; MaxBatch = maxBatch; Gate = gate;
        }
    }
    public sealed class RestockAttempt
    {
        public Guid RunId { get; }
        public long Sequence { get; }
        public int Line { get; }
        public LoadoutItem Item { get; }
        public int Count { get; }
        internal RestockAttempt(Guid run, long sequence, int line, LoadoutItem item, int count)
        { RunId = run; Sequence = sequence; Line = line; Item = item; Count = count; }
    }
    public sealed class RestockLineResult
    {
        public LoadoutLine Line { get; }
        public int Delivered { get; }
        public RestockLineState State { get; }
        internal RestockLineResult(LoadoutLine line, int delivered, RestockLineState state)
        { Line = line; Delivered = delivered; State = state; }
    }

    // Volatile scheduler only: no custody, journal, retry transport, inventory or native access here.
    public sealed class RestockRun
    {
        private sealed class Row
        {
            internal LoadoutLine Line;
            internal int? InitialShortage;
            internal int Delivered;
            internal RestockLineState State;
            internal bool Done;
        }
        private readonly Row[] _rows;
        private int _cursor;
        private long _sequence;
        private bool _cancel;
        public Guid Id { get; } = Guid.NewGuid();
        public Guid ProfileId { get; }
        public long ProfileRevision { get; }
        public RestockState State { get; private set; } = RestockState.Ready;
        public RestockAttempt Pending { get; private set; }
        public RestockLineResult[] Results => _rows.Select(r => new RestockLineResult(r.Line, r.Delivered, r.State)).ToArray();
        internal RestockRun(LoadoutProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            ProfileId = profile.Id; ProfileRevision = profile.Revision;
            _rows = profile.Lines.Select(l => new Row { Line = l }).ToArray();
            if (_rows.Length == 0) State = RestockState.Completed;
        }
        public RestockAttempt Next(Func<LoadoutLine, RestockCheck> observe)
        {
            if (State != RestockState.Ready) return null;
            if (observe == null) throw new ArgumentNullException(nameof(observe));
            for (int scanned = 0; scanned < _rows.Length; scanned++)
            {
                int index = _cursor; _cursor = (_cursor + 1) % _rows.Length;
                var row = _rows[index]; if (row.Done) continue;
                RestockCheck check;
                try { check = observe(row.Line) ?? throw new InvalidOperationException("Missing restock observation."); }
                catch { Cancel(); throw; } // Observers must be read-only; no guessed dispatch after failure.
                if (State != RestockState.Ready) return null;
                if (check.Gate == RestockGate.BudgetWait) return null;
                int missing = check.Held >= row.Line.Target ? 0 : row.Line.Target - (int)check.Held;
                if (!row.InitialShortage.HasValue) row.InitialShortage = missing;
                if (missing == 0) { Finish(row, RestockLineState.Filled); continue; }
                if (check.Gate != RestockGate.Ready)
                {
                    Finish(row, Blocked(check.Gate)); continue;
                }
                int remaining = row.InitialShortage.Value - row.Delivered;
                if (remaining == 0) { Finish(row, RestockLineState.Partial); continue; }
                if (check.Available == 0) { Finish(row, RestockLineState.Unavailable); continue; }
                if (check.Room == 0) { Finish(row, RestockLineState.NoRoom); continue; }
                int count = (int)Math.Min(Math.Min((long)missing, remaining), Math.Min(check.Available, Math.Min(check.Room, check.MaxBatch)));
                if (_sequence == long.MaxValue) { Cancel(); throw new InvalidOperationException("Restock sequence exhausted."); }
                Pending = new RestockAttempt(Id, ++_sequence, index, row.Line.Item, count);
                State = RestockState.Waiting; return Pending;
            }
            State = RestockState.Completed; return null;
        }
        private static RestockLineState Blocked(RestockGate gate)
        {
            switch (gate)
            {
                case RestockGate.Denied: return RestockLineState.Denied;
                case RestockGate.Unresolved: return RestockLineState.Unresolved;
                case RestockGate.NoRoom: return RestockLineState.NoRoom;
                default: return RestockLineState.Unavailable;
            }
        }
        private static void Finish(Row row, RestockLineState state) { row.Done = true; row.State = state; }
        // Count only the adapter's confirmed delivery. Duplicate/stale receipts are inert.
        // stopLine means a final rejection/partial result; budget deferral may instead complete with zero and stopLine=false.
        public bool Complete(Guid run, long sequence, int delivered, bool stopLine = false, RestockLineState? stoppedState = null)
        {
            if (Pending == null || run != Id || sequence != Pending.Sequence) return false;
            if (delivered < 0 || delivered > Pending.Count) throw new ArgumentOutOfRangeException(nameof(delivered));
            if (stoppedState.HasValue && (!stopLine || !Enum.IsDefined(typeof(RestockLineState), stoppedState.Value)
                || stoppedState == RestockLineState.Pending)) throw new ArgumentException("Invalid stopped line state.");
            var row = _rows[Pending.Line]; row.Delivered += delivered;
            row.State = row.Delivered > 0 ? RestockLineState.Partial : RestockLineState.Pending;
            if (stopLine || delivered == 0 && _cancel) Finish(row, stoppedState ?? RestockLineState.Partial);
            Pending = null;
            if (_cancel) { State = RestockState.Cancelled; CancelRows(); }
            else State = _rows.All(r => r.Done) ? RestockState.Completed : RestockState.Ready;
            return true;
        }
        public bool MarkUncertain(Guid run, long sequence)
        {
            if (Pending == null || run != Id || sequence != Pending.Sequence) return false;
            _cancel = true; State = RestockState.RecoveryRequired; return true;
        }
        public void Cancel()
        {
            if (State == RestockState.Completed || State == RestockState.Cancelled) return;
            _cancel = true;
            if (Pending == null) { State = RestockState.Cancelled; CancelRows(); }
            else if (State != RestockState.RecoveryRequired) State = RestockState.Stopping;
        }
        private void CancelRows()
        {
            foreach (var row in _rows) if (!row.Done) Finish(row, RestockLineState.Cancelled);
        }
    }
    // The game adapter must keep one session per authenticated actor/world, not per window.
    public sealed class RestockSession
    {
        public Guid World { get; }
        public string Actor { get; }
        public RestockRun Active { get; private set; }
        public RestockSession(Guid world, string actor)
        {
            if (world == Guid.Empty) throw new ArgumentException("Missing restock world.");
            LoadoutStore.Actor(actor); World = world; Actor = actor;
        }
        public RestockRun Begin(LoadoutProfile profile)
        {
            if (Active != null && Active.State != RestockState.Completed && Active.State != RestockState.Cancelled)
                throw new InvalidOperationException("Finish or recover the pending restock first.");
            return Active = new RestockRun(profile);
        }
    }
}
