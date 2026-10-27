using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.View
{
    public sealed class TransferReceipt
    {
        public int Requested { get; }
        public int Moved { get; }
        public string Reason { get; }
        public IReadOnlyList<TransferDestination> Routes { get; }
        public TransferReceipt(int requested, int moved, string reason, IEnumerable<TransferDestination> routes = null)
        {
            if (requested < 0 || moved < 0 || moved > requested) throw new ArgumentOutOfRangeException(nameof(moved));
            Requested = requested; Moved = moved; Reason = reason;
            var all = (routes ?? Enumerable.Empty<TransferDestination>()).ToList();
            if (all.Any(r => r == null || string.IsNullOrEmpty(r.Label) || r.Count < 0) || all.Sum(r => r.Count) > moved)
                throw new ArgumentException("Invalid receipt destination totals.", nameof(routes));
            var bounded = all.Take(8).ToList();
            long other = all.Skip(8).Sum(r => r.Count);
            if (other > 0) bounded.Add(new TransferDestination("other providers", other));
            Routes = bounded;
        }
        public TransferSummary Summary()
        { var summary = new TransferSummary(); summary.Add(0, Requested); summary.Finish(0, Moved, Reason, Routes); return summary; }
        public void Write(BinaryWriter w)
        {
            w.Write(Requested); w.Write(Moved); w.Write(Reason ?? ""); w.Write(Routes.Count);
            foreach (var route in Routes) { w.Write(route.Label); w.Write(route.Count); }
        }
        public static TransferReceipt Read(BinaryReader r)
        {
            int requested = r.ReadInt32(), moved = r.ReadInt32(); string reason = r.ReadString(); int count = r.ReadInt32();
            if (requested < 0 || moved < 0 || moved > requested || count < 0 || count > 9)
                throw new InvalidDataException("Invalid transfer receipt.");
            var routes = new List<TransferDestination>();
            for (int i = 0; i < count; i++)
            {
                string label = r.ReadString(); long quantity = r.ReadInt64();
                if (quantity < 0) throw new InvalidDataException("Invalid receipt route quantity.");
                routes.Add(new TransferDestination(label, quantity));
            }
            try { return new TransferReceipt(requested, moved, reason.Length == 0 ? null : reason, routes); }
            catch (ArgumentException e) { throw new InvalidDataException("Invalid receipt destination totals.", e); }
        }
    }
}
