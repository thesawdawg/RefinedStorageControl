using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RefinedStorageControl.Loadouts;
using RefinedStorageControl.Storage;

namespace RefinedStorageControl.Supply
{
    // RSCB v1: whole-world metadata, including ALL pending reservations and completed receipts.
    public static class SupplyBoardSerializer
    {
        public const int Version = 1, MaxFileBytes = 32 << 20;
        private static readonly byte[] Magic = { 82, 83, 67, 66 };
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        public static void Write(BinaryWriter writer, SupplyBoardStore store)
        {
            if (writer == null || store == null) throw new ArgumentNullException();
            lock (store.Gate)
            using (var memory = new MemoryStream())
            {
                using (var w = new BinaryWriter(memory, Utf8, true))
                {
                    w.Write(store.World.ToByteArray()); w.Write(store.Boards.Count);
                    foreach (var b in store.Boards.Values.OrderBy(b => b.Controller))
                    {
                        w.Write(b.Controller.ToByteArray()); Text(w, b.Owner); w.Write(b.Revision); w.Write(b.Available);
                        w.Write(b.Members.Count); foreach (var m in b.Members.OrderBy(m => m, StringComparer.Ordinal)) Text(w, m);
                        w.Write(b.Requests.Count);
                        foreach (var r in b.Requests.Values.OrderBy(r => r.Id))
                        {
                            w.Write(r.Id.ToByteArray()); Text(w, r.Actor); Text(w, r.Title); w.Write(r.Revision); w.Write((byte)r.Status);
                            w.Write(r.Lines.Length);
                            foreach (var l in r.Lines)
                            { Text(w, l.Item.ItemName); var key = l.Item.Key.ToArray(); w.Write(key.Length); w.Write(key); w.Write(l.Target); }
                        }
                    }
                    w.Write(store.Operations.Count);
                    foreach (var o in store.Operations.Values.OrderBy(o => o.Id))
                    {
                        w.Write(o.Id.ToByteArray()); w.Write(o.Controller.ToByteArray()); w.Write(o.Request.ToByteArray()); Text(w, o.Actor);
                        w.Write(o.Line); w.Write(o.Requested); w.Write(o.Allowance); w.Write(o.Accepted); w.Write((byte)o.Status);
                    }
                }
                if (memory.Length > MaxFileBytes - 44) throw new InvalidOperationException("Supply file byte quota exceeded.");
                byte[] payload = memory.ToArray(); writer.Write(Magic); writer.Write(Version); writer.Write(payload.Length); writer.Write(payload);
                using (var sha = SHA256.Create()) writer.Write(sha.ComputeHash(payload));
            }
        }
        public static SupplyBoardStore Read(BinaryReader reader, Guid world)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader)); SupplyBoardStore.Id(world);
            var bytes = reader.ReadBytes(MaxFileBytes + 1);
            if (bytes.Length > MaxFileBytes) throw new InvalidDataException("Oversized supply metadata.");
            try
            {
                using (var envelope = new BinaryReader(new MemoryStream(bytes), Utf8))
                {
                    if (!Exact(envelope, 4).SequenceEqual(Magic) || envelope.ReadInt32() != Version) throw new InvalidDataException("Unknown supply metadata format.");
                    byte[] payload = Exact(envelope, Count(envelope, MaxFileBytes - 44)); byte[] digest = Exact(envelope, 32);
                    using (var sha = SHA256.Create()) if (!sha.ComputeHash(payload).SequenceEqual(digest)) throw new InvalidDataException("Supply metadata checksum mismatch.");
                    if (envelope.BaseStream.Position != envelope.BaseStream.Length) throw new InvalidDataException("Trailing supply metadata.");
                    using (var r = new BinaryReader(new MemoryStream(payload), Utf8)) return ReadPayload(r, world);
                }
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is InvalidOperationException || e is OverflowException)
            { throw new InvalidDataException("Invalid supply metadata; preserve all files.", e); }
        }
        private static SupplyBoardStore ReadPayload(BinaryReader r, Guid world)
        {
            if (Guid(r) != world) throw new InvalidDataException("Wrong-world supply metadata.");
            var store = new SupplyBoardStore(world); var requestIds = new System.Collections.Generic.HashSet<Guid>();
            int boards = Count(r, SupplyBoardStore.MaxBoards);
            for (int i = 0; i < boards; i++)
            {
                var b = new SupplyBoardStore.Board { Controller = Guid(r), Owner = Text(r, 1024), Revision = Revision(r), Available = Boolean(r) };
                SupplyBoardStore.Actor(b.Owner); int members = Count(r, SupplyBoardStore.MaxMembers);
                for (int j = 0; j < members; j++)
                { string member = Text(r, 1024); SupplyBoardStore.Actor(member); if (!b.Members.Add(member)) throw new InvalidDataException("Duplicate supply member."); }
                if (!b.Members.Contains(b.Owner)) throw new InvalidDataException("Supply board owner must remain a member.");
                int requests = Count(r, SupplyBoardStore.MaxRetainedRequests);
                for (int j = 0; j < requests; j++)
                {
                    var q = new SupplyBoardStore.Request { Id = Guid(r), Actor = Text(r, 1024), Title = Text(r, 160), Revision = Revision(r), Status = (SupplyRequestStatus)r.ReadByte() };
                    SupplyBoardStore.Actor(q.Actor);
                    if (SupplyBoardStore.Title(q.Title) != q.Title || !Enum.IsDefined(typeof(SupplyRequestStatus), q.Status)
                        || q.Revision > b.Revision || !requestIds.Add(q.Id)) throw new InvalidDataException("Invalid supply request identity/state.");
                    int n = Count(r, SupplyBoardStore.MaxLines);
                    q.Lines = new LoadoutLine[n]; q.Credited = new int[n]; q.Reserved = new int[n];
                    for (int k = 0; k < n; k++)
                    {
                        string name = Text(r, 1024); var key = new ItemKey(Exact(r, Count(r, LoadoutItem.MaxKeyBytes)));
                        q.Lines[k] = new LoadoutLine(new LoadoutItem(name, key), r.ReadInt32());
                    }
                    if (q.Lines.Select(l => l.Item).Distinct().Count() != n) throw new InvalidDataException("Duplicate exact supply line.");
                    int size = SupplyBoardStore.RequestSize(q); store.Capacity(size, n); store.MetadataBytes += size; store.TotalLines += n;
                    b.Requests.Add(q.Id, q);
                }
                if (b.Requests.Values.Count(q => q.Status == SupplyRequestStatus.Open || q.Status == SupplyRequestStatus.InProgress) > SupplyBoardStore.MaxActiveRequests)
                    throw new InvalidDataException("Supply active request quota exceeded.");
                int boardSize = SupplyBoardStore.BoardSize(b); store.Capacity(boardSize); store.MetadataBytes += boardSize; store.Boards.Add(b.Controller, b);
            }
            int operations = Count(r, SupplyBoardStore.MaxReceipts);
            for (int i = 0; i < operations; i++)
            {
                var o = new SupplyBoardStore.Operation { Id = Guid(r), Controller = Guid(r), Request = Guid(r), Actor = Text(r, 1024),
                    Line = r.ReadInt32(), Requested = r.ReadInt32(), Allowance = r.ReadInt32(), Accepted = r.ReadInt32(), Status = (SupplyContributionStatus)r.ReadByte() };
                SupplyBoardStore.Actor(o.Actor);
                if (!store.Boards.TryGetValue(o.Controller, out var b) || !b.Requests.TryGetValue(o.Request, out var q)
                    || o.Line < 0 || o.Line >= q.Lines.Length || o.Requested <= 0 || o.Allowance <= 0 || o.Allowance > o.Requested
                    || o.Allowance > q.Lines[o.Line].Target || o.Accepted < 0 || o.Accepted > o.Allowance
                    || !Enum.IsDefined(typeof(SupplyContributionStatus), o.Status) || o.Status == SupplyContributionStatus.Pending && o.Accepted != 0)
                    throw new InvalidDataException("Invalid supply contribution receipt.");
                if (o.Status == SupplyContributionStatus.Pending) q.Reserved[o.Line] = checked(q.Reserved[o.Line] + o.Allowance);
                else q.Credited[o.Line] = checked(q.Credited[o.Line] + o.Accepted);
                if ((long)q.Reserved[o.Line] + q.Credited[o.Line] > q.Lines[o.Line].Target) throw new InvalidDataException("Supply receipt over-credit/reservation.");
                int size = SupplyBoardStore.OperationSize(o); store.Capacity(size); store.MetadataBytes += size; store.Operations.Add(o.Id, o);
            }
            foreach (var q in store.Boards.Values.SelectMany(b => b.Requests.Values))
            {
                var derived = q.Lines.Length > 0 && q.Lines.Select((l, i) => l.Target == q.Credited[i]).All(x => x) ? SupplyRequestStatus.Fulfilled
                    : q.Credited.Any(n => n > 0) ? SupplyRequestStatus.InProgress : SupplyRequestStatus.Open;
                if (q.Status != SupplyRequestStatus.Cancelled && q.Status != derived) throw new InvalidDataException("Supply totals disagree with retained receipts.");
            }
            if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing supply payload.");
            return store;
        }
        private static long Revision(BinaryReader r) { long n = r.ReadInt64(); if (n < 1) throw new InvalidDataException("Invalid supply revision."); return n; }
        private static bool Boolean(BinaryReader r) { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid supply boolean."); return b != 0; }
        private static Guid Guid(BinaryReader r) { var id = new Guid(Exact(r, 16)); SupplyBoardStore.Id(id); return id; }
        private static int Count(BinaryReader r, int max) { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Invalid supply count."); return n; }
        private static byte[] Exact(BinaryReader r, int n) { byte[] b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
        private static void Text(BinaryWriter w, string value) { byte[] b = Utf8.GetBytes(value); w.Write(b.Length); w.Write(b); }
        private static string Text(BinaryReader r, int max) => Utf8.GetString(Exact(r, Count(r, max)));
    }
}
