using System;
using System.IO;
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
            if (source == null || prepare == null || currentBag == null || currentBag.Length == 0
                || !source.Outcome || (source.Id & 1) == 0 || prepare.Outcome || source.Id != prepare.Id
                || source.Epoch != prepare.Epoch || source.User != prepare.User || source.Operation != prepare.Operation
                || (source.Operation != "Store.Send" && source.Operation != "Take.Send")
                || !source.Evidence.SequenceEqual(currentBag)) return null;
            try
            {
                using (var pair = new BinaryReader(new MemoryStream(prepare.Evidence)))
                {
                    int size = pair.ReadInt32();
                    if (size <= 0 || size > pair.BaseStream.Length - pair.BaseStream.Position - 4) return null;
                    byte[] request = pair.ReadBytes(size);
                    int beforeSize = pair.ReadInt32();
                    if (beforeSize <= 0 || beforeSize != pair.BaseStream.Length - pair.BaseStream.Position) return null;
                    byte[] before = pair.ReadBytes(beforeSize);
                    bool store = source.Operation == "Store.Send";
                    if (store == before.SequenceEqual(currentBag)) return null;
                    using (var r = new BinaryReader(new MemoryStream(request)))
                    {
                        if (r.ReadInt32() != 1) return null;
                        var candidate = new TerminalResumeCandidate { Epoch = source.Epoch, Id = RecoveryComparison.RequestId(source),
                            Operation = store ? "Store" : "Take", X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(), Count = r.ReadInt32(), Slot = r.ReadInt32() };
                        int length = r.ReadInt32();
                        if (length <= 0 || length > r.BaseStream.Length - r.BaseStream.Position) return null;
                        candidate.Key = new ItemKey(r.ReadBytes(length)); r.ReadString();
                        if (candidate.Count <= 0 || (store ? candidate.Slot < 0 : candidate.Slot != -1) || r.BaseStream.Position != r.BaseStream.Length) return null;
                        candidate._source = (byte[])currentBag.Clone(); return candidate;
                    }
                }
            }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
        }
    }
}
