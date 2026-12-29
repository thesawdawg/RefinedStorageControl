using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.Logistics
{
    public enum DockAction : byte
    {
        Query = 0, Load = 1, LoadList = 2, Unload = 3, UnloadAll = 4, Send = 5, Cancel = 6, Recall = 7,
        Approve = 8, Revoke = 9, Rename = 10, SetOperator = 11, Drop = 12, Recover = 13,
        // Beacon-Pads only: pick the dock to call, call its drone, end the drone's wait.
        Choose = 14, Call = 15, SendHome = 16
    }

    /// <summary>The lists in the dock window, in wire order.</summary>
    public enum DockList { Stock = 0, Bay = 1, Buffer = 2, Routes = 3, Sources = 4, People = 5, Saved = 6 }

    /// <summary>
    /// One click in the dock window. Rows are named by ID or item fingerprint, so a click on a list that has
    /// changed since is refused instead of hitting another row. No item or player identity is uploaded.
    /// </summary>
    public sealed class DockRequest
    {
        public const int Lists = 7, MaxText = 256;
        public DockAction Action;
        public Guid Id;
        public long Item;
        public int Slot, Count;
        public string Text = "", Search = "";
        public int[] Starts = new int[Lists];

        /// <summary>Serializes the request.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            Validate();
            w.Write((byte)Action); w.Write(Id.ToByteArray()); w.Write(Item); w.Write(Slot); w.Write(Count); w.Write(Text); w.Write(Search);
            foreach (int start in Starts)
                w.Write(start);
        });

        /// <summary>Reads and checks a request.</summary>
        public static DockRequest Read(byte[] bytes)
        {
            var q = new DockRequest();
            SupplyWire.Decode(bytes, r =>
            {
                q.Action = (DockAction)r.ReadByte(); q.Id = SupplyWire.Guid(r); q.Item = r.ReadInt64(); q.Slot = r.ReadInt32(); q.Count = r.ReadInt32();
                q.Text = SupplyWire.Text(r, MaxText * 4); q.Search = SupplyWire.Text(r, MaxText * 4);
                for (int i = 0; i < Lists; i++)
                    q.Starts[i] = r.ReadInt32();
                q.Validate();
            });
            return q;
        }

        private void Validate()
        {
            SupplyWire.CheckText(Text, MaxText);
            SupplyWire.CheckText(Search, MaxText);
            if (!Enum.IsDefined(typeof(DockAction), Action) || Slot < 0 || Count < 0 || Starts.Length != Lists || Starts.Any(s => s < 0))
                throw new InvalidDataException("Invalid dock command.");
        }
    }

    /// <summary>One clickable line. Marked means approved, allowed or selected, depending on the list.</summary>
    public sealed class DockRow
    {
        public Guid Id;
        public long Item;
        /// <summary>The cargo slot, or the number in storage for a row of the Stock list.</summary>
        public int Slot;
        public bool Marked;
        public string Text = "", Label = "";
    }

    /// <summary>The visible part of a list.</summary>
    public sealed class DockPage
    {
        public readonly int Size;
        public int Start, Total;
        public DockRow[] Rows = Array.Empty<DockRow>();

        /// <summary>Creates an empty page. Destinations take two lines each, so fewer of them fit.</summary>
        public DockPage(DockList list) => Size = list == DockList.Routes ? 6 : 8;
    }

    /// <summary>Everything the dock window shows, built by the host for one player.</summary>
    public sealed class DockView
    {
        private const int MaxLabel = 256, MaxMessage = 1024;
        public bool Available, CanSend, CanConfigure, OnNetwork;
        public string Name = "", Status = "", Courier = "", Incoming = "", History = "", Message = "";
        public Guid Shipment;
        public bool CanCancel, CanRecall, CanCall, CanSendHome;
        public long Recoverable;
        public DockPage[] Pages = Enumerable.Range(0, DockRequest.Lists).Select(i => new DockPage((DockList)i)).ToArray();

        /// <summary>Returns one list.</summary>
        public DockPage this[DockList list] => Pages[(int)list];

        /// <summary>Serializes the view.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write(Available); w.Write(CanSend); w.Write(CanConfigure); w.Write(OnNetwork);
            foreach (string text in new[] { Name, Status, Courier, Incoming, History, Message })
                w.Write(Limit(text, MaxMessage));
            w.Write(Shipment.ToByteArray()); w.Write(CanCancel); w.Write(CanRecall); w.Write(CanCall); w.Write(CanSendHome); w.Write(Recoverable);
            foreach (var page in Pages)
            {
                w.Write(page.Start); w.Write(page.Total); w.Write(page.Rows.Length);
                foreach (var row in page.Rows)
                { w.Write(row.Id.ToByteArray()); w.Write(row.Item); w.Write(row.Slot); w.Write(row.Marked); w.Write(Limit(row.Text, MaxLabel)); w.Write(Limit(row.Label, MaxLabel)); }
            }
        });

        /// <summary>Reads a view.</summary>
        public static DockView Read(byte[] bytes)
        {
            var v = new DockView();
            SupplyWire.Decode(bytes, r =>
            {
                v.Available = SupplyWire.Bool(r); v.CanSend = SupplyWire.Bool(r); v.CanConfigure = SupplyWire.Bool(r); v.OnNetwork = SupplyWire.Bool(r);
                v.Name = Text(r); v.Status = Text(r); v.Courier = Text(r); v.Incoming = Text(r); v.History = Text(r); v.Message = Text(r);
                v.Shipment = SupplyWire.Guid(r); v.CanCancel = SupplyWire.Bool(r); v.CanRecall = SupplyWire.Bool(r); v.CanCall = SupplyWire.Bool(r); v.CanSendHome = SupplyWire.Bool(r); v.Recoverable = r.ReadInt64();
                foreach (var page in v.Pages)
                {
                    page.Start = SupplyWire.Count(r, int.MaxValue); page.Total = SupplyWire.Count(r, int.MaxValue);
                    page.Rows = new DockRow[SupplyWire.Count(r, page.Size)];
                    for (int i = 0; i < page.Rows.Length; i++)
                        page.Rows[i] = new DockRow { Id = SupplyWire.Guid(r), Item = r.ReadInt64(), Slot = r.ReadInt32(), Marked = SupplyWire.Bool(r), Text = Text(r), Label = Text(r) };
                }
            });
            return v;
        }

        private static string Text(BinaryReader r) => SupplyWire.Text(r, MaxMessage * 4);

        private static string Limit(string text, int max) => text.Length > max ? text.Substring(0, max) : text;
    }
}
