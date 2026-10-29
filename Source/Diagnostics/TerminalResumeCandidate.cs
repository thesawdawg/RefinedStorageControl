using System;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    // Only the source-observed phase can establish that no reply was applied by this client.
    // Reply-observed/application-observed phases never qualify, even if the current bag matches.
    public sealed class TerminalResumeCandidate
    {
        public Guid Epoch { get; private set; }
        public long Id { get; private set; }
        public string Operation { get; private set; }
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Z { get; private set; }
        public int Count { get; private set; }
        public int Slot { get; private set; }
        public ItemKey Key { get; private set; }
        private byte[] _source;
        public bool Matches(byte[] bag) => bag != null && _source.SequenceEqual(bag);
        public static TerminalResumeCandidate Read(RecoveryRecord source, RecoveryRecord prepare, byte[] currentBag)
        {
            var request = SourceResumeRequest.Read(source, prepare, currentBag);
            if (request == null || !request.Key.HasValue || (request.Operation != "Store" && request.Operation != "Take")) return null;
            bool store = request.Operation == "Store";
            if (request.SourceChanged != store || (store ? request.Slot < 0 : request.Slot != -1)) return null;
            return new TerminalResumeCandidate { Epoch = request.Epoch, Id = request.Id, Operation = request.Operation,
                X = request.X, Y = request.Y, Z = request.Z, Count = request.Count, Slot = request.Slot,
                Key = request.Key.Value, _source = (byte[])currentBag.Clone() };
        }
    }
}
