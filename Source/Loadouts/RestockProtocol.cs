using System;
using System.IO;

namespace RefinedStorageControl.Loadouts
{
    public enum RestockAction { Poll, Start, Cancel, Applied }
    public sealed class RestockCommand
    {
        public RestockAction Action;
        public Guid Profile, Run, TransferEpoch;
        public long Revision, Ticket, TransferId;
        public int Applied;
        public int Room = -1;
        public byte[] Encode() => LoadoutWire.Encode(w => {
            Validate(); w.Write((byte)Action); w.Write(Profile.ToByteArray()); w.Write(Revision);
            w.Write(Run.ToByteArray()); w.Write(Ticket); w.Write(TransferEpoch.ToByteArray()); w.Write(TransferId); w.Write(Applied); w.Write(Room);
        });
        public static RestockCommand Read(byte[] bytes)
        {
            var q = new RestockCommand(); LoadoutWire.Decode(bytes, r => {
                q.Action = (RestockAction)r.ReadByte(); q.Profile = new Guid(LoadoutWire.Bytes(r, 16)); q.Revision = r.ReadInt64();
                q.Run = new Guid(LoadoutWire.Bytes(r, 16)); q.Ticket = r.ReadInt64(); q.TransferEpoch = new Guid(LoadoutWire.Bytes(r, 16));
                q.TransferId = r.ReadInt64(); q.Applied = r.ReadInt32(); q.Room = r.ReadInt32(); q.Validate();
            }); return q;
        }
        private void Validate()
        {
            if (!Enum.IsDefined(typeof(RestockAction), Action) || Revision < 0 || Ticket < 0 || TransferId < 0 || Applied < 0 || Room < -1
                || Room >= 0 && (Action != RestockAction.Poll || TransferEpoch == Guid.Empty || TransferId < 1)
                || Action == RestockAction.Start && (Profile == Guid.Empty || Revision < 1)
                || Action == RestockAction.Applied && ((Run == Guid.Empty) != (Ticket == 0) || TransferEpoch == Guid.Empty || TransferId < 1))
                throw new InvalidDataException("Invalid restock command.");
        }
    }
    public sealed class RestockReport
    {
        public Guid Run, Profile;
        public Guid ConfirmedEpoch;
        public long ConfirmedId;
        public long Revision, Ticket;
        public RestockState State;
        public LoadoutItem Item;
        public int Count, Target;
        public string Message = "";
        public int[] Delivered = Array.Empty<int>();
        public RestockLineState[] Lines = Array.Empty<RestockLineState>();
        public byte[] Encode() => LoadoutWire.Encode(w => {
            Validate(); w.Write(Run.ToByteArray()); w.Write(Profile.ToByteArray()); w.Write(Revision); w.Write((byte)State);
            w.Write(ConfirmedEpoch.ToByteArray()); w.Write(ConfirmedId);
            w.Write(Ticket); w.Write(Count); w.Write(Target); w.Write(Item != null); if (Item != null) LoadoutWire.Item(w, Item);
            w.Write(Message); w.Write(Delivered.Length);
            for (int i = 0; i < Delivered.Length; i++) { w.Write(Delivered[i]); w.Write((byte)Lines[i]); }
        });
        public static RestockReport Read(byte[] bytes)
        {
            var v = new RestockReport(); LoadoutWire.Decode(bytes, r => {
                v.Run = new Guid(LoadoutWire.Bytes(r, 16)); v.Profile = new Guid(LoadoutWire.Bytes(r, 16)); v.Revision = r.ReadInt64();
                v.State = (RestockState)r.ReadByte(); v.ConfirmedEpoch = new Guid(LoadoutWire.Bytes(r, 16)); v.ConfirmedId = r.ReadInt64();
                v.Ticket = r.ReadInt64(); v.Count = r.ReadInt32(); v.Target = r.ReadInt32();
                if (LoadoutWire.Bool(r)) v.Item = LoadoutWire.Item(r); v.Message = LoadoutWire.Text(r, 1024);
                int n = LoadoutWire.Count(r, LoadoutStore.HardLinesPerProfile); v.Delivered = new int[n]; v.Lines = new RestockLineState[n];
                for (int i = 0; i < n; i++) { v.Delivered[i] = r.ReadInt32(); v.Lines[i] = (RestockLineState)r.ReadByte(); }
                v.Validate();
            }); return v;
        }
        private void Validate()
        {
            if (Message == null || Message.Length > 256 || Delivered == null || Lines == null || Delivered.Length != Lines.Length
                || ConfirmedId < 0 || (ConfirmedEpoch == Guid.Empty) != (ConfirmedId == 0)
                || Lines.Length > LoadoutStore.HardLinesPerProfile || !Enum.IsDefined(typeof(RestockState), State)
                || (Run == Guid.Empty ? Profile != Guid.Empty || Revision != 0 || Lines.Length != 0 : Profile == Guid.Empty || Revision < 1)
                || Ticket < 0 || Count < 0 || Target < 0 || Count > Target
                || (Item == null ? Count != 0 || Target != 0 : Run == Guid.Empty || Ticket < 1 || Count < 1 || State != RestockState.Waiting))
                throw new InvalidDataException("Invalid restock report.");
            for (int i = 0; i < Lines.Length; i++) if (Delivered[i] < 0 || !Enum.IsDefined(typeof(RestockLineState), Lines[i]))
                throw new InvalidDataException("Invalid restock line result.");
        }
    }
}
