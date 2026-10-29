using System;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.Diagnostics
{
    // Two evidence pairs per network request, using the same durable framing:
    // 2*n-1 intent/outcome = prepare/source observed; 2*n = reply/applied observed.
    // Applied is a memory observation, NOT proof of a native player save.
    public sealed class ClientTransferEvidence
    {
        private readonly TransferRecoveryLog _log;
        private readonly string _user;
        public ClientTransferEvidence(TransferRecoveryLog log, string user)
        {
            if (log == null || string.IsNullOrEmpty(user) || log.Cursors.Any(r => r.User != user
                || !r.Operation.EndsWith((r.Id & 1) != 0 ? ".Send" : ".Deliver", StringComparison.Ordinal)))
                throw new ArgumentException("Client evidence belongs to another player.");
            _log = log; _user = user;
        }
        public bool CanBegin => _log.CanReserve(4);
        public RecoveryRecord[] Cursors => _log.Cursors.ToArray();
        public TerminalResumeCandidate ResumeCandidate(Guid epoch, byte[] currentBag) =>
            TerminalResumeCandidate.Read(Last(epoch), _log.FindIntent(_user, epoch), currentBag);
        public CabinetResumeCandidate CabinetCandidate(Guid epoch, byte[] currentBag) =>
            CabinetResumeCandidate.Read(Last(epoch), _log.FindIntent(_user, epoch), currentBag);

        private RecoveryRecord Last(Guid epoch) => _log.Find(_user, epoch);
        private static long Step(long id, bool delivery)
        {
            if (id <= 0 || id > long.MaxValue / 2) throw new ArgumentOutOfRangeException(nameof(id));
            return id * 2 - (delivery ? 0 : 1);
        }
        public bool Prepare(Guid epoch, long id, string operation, byte[] request, byte[] backpack)
        {
            var step = Step(id, false); var prior = Last(epoch);
            if (!CanBegin || (prior != null && (!prior.Outcome || (prior.Id & 1) != 0 || prior.Id >= step))) return false;
            return _log.Append(new RecoveryRecord(_user, epoch, step, false, operation + ".Send", Pair(request, backpack)));
        }
        public bool SourceObserved(Guid epoch, long id, string operation, byte[] backpack)
        {
            var step = Step(id, false); var prior = Last(epoch);
            if (prior == null || prior.Id != step || prior.Outcome || prior.Operation != operation + ".Send") return false;
            return _log.Append(new RecoveryRecord(_user, epoch, step, true, operation + ".Send", backpack));
        }
        public bool ReplyObserved(Guid epoch, long id, string operation, byte[] reply, byte[] backpack)
        {
            var step = Step(id, true); var prior = Last(epoch);
            if (prior != null && prior.Id == step && !prior.Outcome && prior.Operation == operation + ".Deliver")
                return First(prior.Evidence).SequenceEqual(reply); // Deferred/duplicate observation; never append twice.
            if (prior == null || prior.Id != step - 1 || !prior.Outcome || prior.Operation != operation + ".Send") return false;
            return _log.Append(new RecoveryRecord(_user, epoch, step, false, operation + ".Deliver", Pair(reply, backpack)));
        }
        public bool AppliedObserved(Guid epoch, long id, string operation, byte[] backpack)
        {
            var step = Step(id, true); var prior = Last(epoch);
            if (prior == null || prior.Id != step || prior.Outcome || prior.Operation != operation + ".Deliver") return false;
            return _log.Append(new RecoveryRecord(_user, epoch, step, true, operation + ".Deliver", backpack));
        }
        private static byte[] Pair(byte[] first, byte[] second)
        {
            if (first == null || second == null) throw new ArgumentNullException();
            using (var memory = new MemoryStream())
            {
                var writer = new BinaryWriter(memory); writer.Write(first.Length); writer.Write(first);
                writer.Write(second.Length); writer.Write(second); writer.Flush(); return memory.ToArray();
            }
        }
        private static byte[] First(byte[] bytes)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                int length = reader.ReadInt32();
                if (length < 0 || length > bytes.Length - 8) throw new InvalidDataException("Invalid client evidence pair.");
                return reader.ReadBytes(length);
            }
        }
    }
}
