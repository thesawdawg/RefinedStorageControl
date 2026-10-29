using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Diagnostics
{
    // Shared decoder for the existing v1 prepare envelope. Interpretation belongs to each exchange guard.
    internal sealed class SourceResumeRequest
    {
        public Guid Epoch;
        public long Id;
        public string Operation, Detail;
        public int X, Y, Z, Count, Slot;
        public ItemKey? Key;
        public bool SourceChanged;
        public static SourceResumeRequest Read(RecoveryRecord source, RecoveryRecord prepare, byte[] currentBag)
        {
            if (source == null || prepare == null || currentBag == null || currentBag.Length == 0
                || !source.Outcome || (source.Id & 1) == 0 || prepare.Outcome || source.Id != prepare.Id
                || source.Epoch != prepare.Epoch || source.User != prepare.User || source.Operation != prepare.Operation
                || !source.Operation.EndsWith(".Send", StringComparison.Ordinal) || !source.Evidence.SequenceEqual(currentBag)) return null;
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
                    using (var r = new BinaryReader(new MemoryStream(request)))
                    {
                        if (r.ReadInt32() != 1) return null;
                        var result = new SourceResumeRequest { Epoch = source.Epoch, Id = RecoveryComparison.RequestId(source),
                            Operation = source.Operation.Substring(0, source.Operation.Length - 5),
                            X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(), Count = r.ReadInt32(), Slot = r.ReadInt32(),
                            SourceChanged = !before.SequenceEqual(currentBag) };
                        int length = r.ReadInt32();
                        if (length < 0 || length > r.BaseStream.Length - r.BaseStream.Position) return null;
                        if (length > 0) result.Key = new ItemKey(r.ReadBytes(length));
                        result.Detail = r.ReadString();
                        return result.Count > 0 && r.BaseStream.Position == r.BaseStream.Length ? result : null;
                    }
                }
            }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
        }
    }
}
