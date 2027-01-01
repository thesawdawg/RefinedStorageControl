using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>One click in the Stations tab of a terminal.</summary>
    public enum StationAction : byte { Query, Fire, Smelting, AutoOff, AllFires, Load, Collect, CollectAll }

    /// <summary>A row of places in a machine.</summary>
    public enum StationPart : byte { Fuel, Raw, Output }

    /// <summary>What a player asks in the Stations tab.</summary>
    public sealed class StationRequest
    {
        public StationAction Action;
        /// <summary>Position of the station.</summary>
        public long Station;
        public bool On;
        /// <summary>The machine whose content the answer should show, or 0 for none.</summary>
        public long Shown;
        /// <summary>What to load into or collect from, which place to collect, and how many.</summary>
        public StationPart Part;
        public int Slot, Count;
        /// <summary>The exact item to load from storage.</summary>
        public byte[] Item = new byte[0];

        /// <summary>Returns the bytes to send.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write((byte)Action); w.Write(Station); w.Write(On); w.Write(Shown); w.Write((byte)Part); w.Write(Slot); w.Write(Count);
            StationStack.WriteItem(w, Item);
        });

        /// <summary>Reads and checks a request.</summary>
        /// <exception cref="InvalidDataException">It is damaged. A cut one gives an <see cref="EndOfStreamException"/>.</exception>
        public static StationRequest Read(byte[] bytes)
        {
            var q = new StationRequest();
            SupplyWire.Decode(bytes, r =>
            {
                q.Action = (StationAction)r.ReadByte(); q.Station = r.ReadInt64(); q.On = SupplyWire.Bool(r);
                q.Shown = r.ReadInt64(); q.Part = StationStack.ReadPart(r); q.Slot = r.ReadInt32(); q.Count = r.ReadInt32(); q.Item = StationStack.ReadItem(r);
            });
            if (!Enum.IsDefined(typeof(StationAction), q.Action) || q.Slot < 0 || q.Count < 0)
                throw new InvalidDataException("Unknown station request.");
            return q;
        }
    }

    /// <summary>Items in one place of a machine, or of one kind in the storage. Without a count it is empty.</summary>
    public sealed class StationStack
    {
        private const int MaxItemBytes = 4096;

        /// <summary>The exact item, as its key.</summary>
        public byte[] Item = new byte[0];
        public int Count;
        /// <summary>For items in the storage: where the machine takes them.</summary>
        public StationPart Part;

        internal static void WriteItem(BinaryWriter w, byte[] item)
        {
            w.Write(item.Length); w.Write(item);
        }

        internal static byte[] ReadItem(BinaryReader r) => SupplyWire.Bytes(r, SupplyWire.Count(r, MaxItemBytes));

        internal static void Write(BinaryWriter w, StationStack[] stacks)
        {
            w.Write(stacks.Length);
            foreach (var s in stacks)
            {
                WriteItem(w, s.Item); w.Write(s.Count); w.Write((byte)s.Part);
            }
        }

        internal static StationPart ReadPart(BinaryReader r)
        {
            var part = (StationPart)r.ReadByte();
            return Enum.IsDefined(typeof(StationPart), part) ? part : throw new InvalidDataException("Unknown part of a station.");
        }

        internal static StationStack[] Read(BinaryReader r, int most)
        {
            var stacks = new StationStack[SupplyWire.Count(r, most)];
            for (int i = 0; i < stacks.Length; i++)
                stacks[i] = new StationStack { Item = ReadItem(r), Count = r.ReadInt32(), Part = ReadPart(r) };
            return stacks;
        }
    }

    /// <summary>One order in the queue of a station.</summary>
    public sealed class StationOrder
    {
        /// <summary>The internal name of what is made, how many are still to come, and in how many seconds the last is done, or 0 if it stands still.</summary>
        public string Item = "";
        public int Count, Seconds;
    }

    /// <summary>What is inside the chosen machine, and what the storage has for it.</summary>
    public sealed class StationInside
    {
        /// <summary>The most places of one kind, orders and kinds of stored items in a message.</summary>
        public const int MaxSlots = 24, MaxOrders = 16, MaxStock = 96;
        private const int MaxNameBytes = 512;

        public long Id;
        public StationStack[] Fuel = new StationStack[0], Raw = new StationStack[0], Output = new StationStack[0], Stock = new StationStack[0];
        /// <summary>The order in progress comes first.</summary>
        public StationOrder[] Orders = new StationOrder[0];
        /// <summary>Whether orders from a terminal work here.</summary>
        public bool TakesOrders;

        internal void Write(BinaryWriter w)
        {
            w.Write(Id); w.Write(TakesOrders);
            foreach (var stacks in new[] { Fuel, Raw, Output, Stock })
                StationStack.Write(w, stacks);
            w.Write(Orders.Length);
            foreach (var o in Orders)
            {
                w.Write(o.Item); w.Write(o.Count); w.Write(o.Seconds);
            }
        }

        internal static StationInside Read(BinaryReader r)
        {
            var inside = new StationInside
            {
                Id = r.ReadInt64(), TakesOrders = SupplyWire.Bool(r), Fuel = StationStack.Read(r, MaxSlots), Raw = StationStack.Read(r, MaxSlots),
                Output = StationStack.Read(r, MaxSlots), Stock = StationStack.Read(r, MaxStock), Orders = new StationOrder[SupplyWire.Count(r, MaxOrders)]
            };
            for (int i = 0; i < inside.Orders.Length; i++)
                inside.Orders[i] = new StationOrder { Item = SupplyWire.Text(r, MaxNameBytes), Count = r.ReadInt32(), Seconds = r.ReadInt32() };
            return inside;
        }
    }

    /// <summary>A machine beside an interface as the Stations tab lists it.</summary>
    public sealed class StationRow
    {
        public long Id;
        /// <summary>What it does. Its fuel, and the time to the next item of a collector, are given in seconds, because the tab has no clock of the host.</summary>
        public MachineReading Reading = new MachineReading();
        /// <summary>Whether it has a fire, and whether that burns.</summary>
        public bool HasFire, Burns;
        /// <summary>Whether it can melt raw material at all, whether it does so while it burns, and whether the fire goes out by itself.</summary>
        public bool CanSmelt, Smelts, AutoOff;
    }

    /// <summary>Everything that the Stations tab shows. The host makes it.</summary>
    public sealed class StationView
    {
        /// <summary>The most stations that fit into one message.</summary>
        public const int MaxStations = 100;
        private const int MaxTextBytes = 2048;

        /// <summary>Whether the terminal's network works.</summary>
        public bool Ready;
        public string Message = "";
        /// <summary>Stations that did not fit.</summary>
        public int Left;
        public StationRow[] Stations = new StationRow[0];
        /// <summary>The content of the machine that was asked for, or null.</summary>
        public StationInside Inside;

        /// <summary>Returns the bytes to send.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write(Ready); w.Write(Message); w.Write(Left);
            MachineReading.Write(w, Stations.Select(s => s.Reading).ToArray());
            foreach (var s in Stations)
            {
                w.Write(s.Id); w.Write(s.HasFire); w.Write(s.Burns); w.Write(s.CanSmelt); w.Write(s.Smelts); w.Write(s.AutoOff);
            }
            w.Write(Inside != null);
            Inside?.Write(w);
        });

        /// <summary>Reads and checks what <see cref="Encode"/> wrote.</summary>
        /// <exception cref="InvalidDataException">It is damaged. A cut one gives an <see cref="EndOfStreamException"/>.</exception>
        public static StationView Read(byte[] bytes)
        {
            var v = new StationView();
            SupplyWire.Decode(bytes, r =>
            {
                v.Ready = SupplyWire.Bool(r); v.Message = SupplyWire.Text(r, MaxTextBytes); v.Left = r.ReadInt32();
                v.Stations = MachineReading.Read(r, MaxStations).Select(reading => new StationRow { Reading = reading }).ToArray();
                foreach (var s in v.Stations)
                {
                    s.Id = r.ReadInt64(); s.HasFire = SupplyWire.Bool(r); s.Burns = SupplyWire.Bool(r); s.CanSmelt = SupplyWire.Bool(r); s.Smelts = SupplyWire.Bool(r);
                    s.AutoOff = SupplyWire.Bool(r);
                }
                v.Inside = SupplyWire.Bool(r) ? StationInside.Read(r) : null;
            });
            return v;
        }
    }
}
