using System;

namespace RefinedStorageControl.Loadouts
{
    // Correlates an admitted intent with one durable Take identity and its full applied receipt.
    public sealed class RestockReceiptBinding
    {
        private readonly RestockRun _run;
        public Guid Epoch { get; }
        public long Id { get; }
        public long Ticket { get; }
        public int Requested { get; }
        public int? Outcome { get; private set; }
        public bool Acknowledged { get; private set; }
        private bool _stop;
        private RestockLineState? _stoppedState;
        public RestockReceiptBinding(RestockRun run, Guid epoch, long id, int requested)
        {
            if (run?.Pending == null || epoch == Guid.Empty || id < 1 || requested < 1 || requested > run.Pending.Count)
                throw new ArgumentException("Invalid restock transfer binding.");
            _run = run; Epoch = epoch; Id = id; Requested = requested; Ticket = run.Pending.Sequence;
        }
        public void RecordOutcome(int moved, bool stopLine, RestockLineState? stoppedState = null)
        {
            if (moved < 0 || moved > Requested || Outcome.HasValue) throw new InvalidOperationException("Invalid restock outcome.");
            if (stoppedState.HasValue && (!stopLine || !Enum.IsDefined(typeof(RestockLineState), stoppedState.Value)
                || stoppedState == RestockLineState.Pending)) throw new ArgumentException("Invalid stopped state.");
            Outcome = moved; _stop = stopLine; _stoppedState = stoppedState;
        }
        public bool Apply(Guid run, long ticket, Guid epoch, long id, int applied)
        {
            if (Acknowledged || run != _run.Id || ticket != Ticket || epoch != Epoch || id != Id || !Outcome.HasValue || applied != Outcome.Value) return false;
            if (!_run.Complete(run, ticket, applied, _stop, _stoppedState)) return false;
            Acknowledged = true; return true;
        }
    }
}
