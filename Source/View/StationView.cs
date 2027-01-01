using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>One click in the Stations tab of a terminal.</summary>
    public enum StationAction : byte { Query, Fire, Smelting, AutoOff, AllFires }

    /// <summary>What a player asks in the Stations tab.</summary>
    public sealed class StationRequest
    {
        public StationAction Action;
        /// <summary>Position of the station.</summary>
        public long Station;
        public bool On;

        /// <summary>Returns the bytes to send.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write((byte)Action); w.Write(Station); w.Write(On);
        });

        /// <summary>Reads and checks a request.</summary>
        /// <exception cref="InvalidDataException">It is damaged. A cut one gives an <see cref="EndOfStreamException"/>.</exception>
        public static StationRequest Read(byte[] bytes)
        {
            var q = new StationRequest();
            SupplyWire.Decode(bytes, r =>
            {
                q.Action = (StationAction)r.ReadByte(); q.Station = r.ReadInt64(); q.On = SupplyWire.Bool(r);
            });
            if (!Enum.IsDefined(typeof(StationAction), q.Action))
                throw new InvalidDataException("Unknown station request.");
            return q;
        }
    }

    /// <summary>A station with a fire as the Stations tab shows it.</summary>
    public sealed class StationRow
    {
        public long Id;
        /// <summary>What it does. Its fuel is given in seconds also while it burns, because the tab has no clock of the host.</summary>
        public MachineReading Reading = new MachineReading();
        public bool Burns;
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

        /// <summary>Returns the bytes to send.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write(Ready); w.Write(Message); w.Write(Left);
            MachineReading.Write(w, Stations.Select(s => s.Reading).ToArray());
            foreach (var s in Stations)
            {
                w.Write(s.Id); w.Write(s.Burns); w.Write(s.CanSmelt); w.Write(s.Smelts); w.Write(s.AutoOff);
            }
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
                    s.Id = r.ReadInt64(); s.Burns = SupplyWire.Bool(r); s.CanSmelt = SupplyWire.Bool(r); s.Smelts = SupplyWire.Bool(r);
                    s.AutoOff = SupplyWire.Bool(r);
                }
            });
            return v;
        }
    }
}
