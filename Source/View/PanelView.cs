using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.View
{
    /// <summary>What kind of device a Power Panel switches, in the order of its list.</summary>
    public enum PanelKind { Source, Switch, Light, Trap, Door, Other, Machine }

    /// <summary>One click in the Power Panel's window.</summary>
    public enum PanelAction : byte { Query, Switch, SwitchGroup, Create, Rename, Delete, Put, SetMode, SwitchSmelting, SwitchAutoOff }

    /// <summary>What a player asks of a Power Panel.</summary>
    public sealed class PanelRequest
    {
        private const int MaxTextBytes = 320;

        public PanelAction Action;
        /// <summary>Position of the device.</summary>
        public long Device;
        /// <summary>The group; 0 is none.</summary>
        public int Group;
        public bool On;
        /// <summary>Whether the player confirmed to turn off what feeds the network itself.</summary>
        public bool Sure;
        public GroupMode Mode;
        public string Text = "";

        /// <summary>Returns the bytes to send.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write((byte)Action); w.Write(Device); w.Write(Group); w.Write(On); w.Write(Sure); w.Write((byte)Mode); w.Write(Text);
        });

        /// <summary>Reads and checks a request.</summary>
        /// <exception cref="InvalidDataException">It is damaged. A cut one gives an <see cref="EndOfStreamException"/>.</exception>
        public static PanelRequest Read(byte[] bytes)
        {
            var q = new PanelRequest();
            SupplyWire.Decode(bytes, r =>
            {
                q.Action = (PanelAction)r.ReadByte(); q.Device = r.ReadInt64(); q.Group = r.ReadInt32(); q.On = SupplyWire.Bool(r);
                q.Sure = SupplyWire.Bool(r); q.Mode = PanelBoard.ReadMode(r); q.Text = SupplyWire.Text(r, MaxTextBytes);
            });
            if (!Enum.IsDefined(typeof(PanelAction), q.Action))
                throw new InvalidDataException("Unknown power panel request.");
            return q;
        }
    }

    /// <summary>A group as the window shows it.</summary>
    public sealed class PanelGroup
    {
        public int Id;
        public string Name = "";
        public GroupMode Mode;
    }

    /// <summary>The fire of a station, as the window shows it.</summary>
    public sealed class PanelFire
    {
        private const int MaxNameBytes = 512;

        public MachineState State;
        /// <summary>The internal name of what it makes, or an empty text, and how many are still to come.</summary>
        public string Item = "";
        public int Count;
        /// <summary>Seconds that the fuel lasts.</summary>
        public int Fuel;
        /// <summary>Whether it can melt raw material at all, whether it does so while it burns, and whether the fire goes out by itself.</summary>
        public bool CanSmelt, Smelts, AutoOff;

        internal void Write(BinaryWriter w)
        {
            w.Write((int)State); w.Write(Item); w.Write(Count); w.Write(Fuel); w.Write(CanSmelt); w.Write(Smelts); w.Write(AutoOff);
        }

        internal static PanelFire Read(BinaryReader r) => new PanelFire
        {
            State = MonitorReport.ReadState<MachineState>(r), Item = SupplyWire.Text(r, MaxNameBytes), Count = r.ReadInt32(), Fuel = r.ReadInt32(),
            CanSmelt = SupplyWire.Bool(r), Smelts = SupplyWire.Bool(r), AutoOff = SupplyWire.Bool(r)
        };
    }

    /// <summary>A device as the window shows it.</summary>
    public sealed class PanelDevice
    {
        public long Id;
        public string Block = "";
        public PanelKind Kind;
        /// <summary>Whether its own switch is on, or its fire. It can still lack power.</summary>
        public bool On;
        /// <summary>What its wires say. Off is then a switch or source before it.</summary>
        public TrapState State;
        /// <summary>Its group, or 0.</summary>
        public int Group;
        /// <summary>Whether the network of this panel gets its own power through it.</summary>
        public bool FeedsUs;
        public int X, Y, Z;
        /// <summary>Only for a station with a fire, otherwise null.</summary>
        public PanelFire Fire;
    }

    /// <summary>Everything that the window of a Power Panel shows. The host makes it.</summary>
    public sealed class PanelView
    {
        /// <summary>The most devices that fit into one message.</summary>
        public const int MaxDevices = 300;
        private const int MaxTextBytes = 2048, MaxBlockBytes = 512;

        /// <summary>Whether the panel's network works, so that it can switch anything.</summary>
        public bool Ready;
        public bool Night;
        public string Message = "";
        public int Alerters;
        /// <summary>Devices that did not fit.</summary>
        public int Left;
        public PanelGroup[] Groups = new PanelGroup[0];
        public PanelDevice[] Devices = new PanelDevice[0];

        /// <summary>Returns the bytes to send.</summary>
        public byte[] Encode() => SupplyWire.Encode(w =>
        {
            w.Write(Ready); w.Write(Night); w.Write(Message); w.Write(Alerters); w.Write(Left);
            w.Write(Groups.Length);
            foreach (var g in Groups) { w.Write(g.Id); w.Write(g.Name); w.Write((byte)g.Mode); }
            // Names repeat a lot, so each is sent once.
            var blocks = Devices.Select(d => d.Block).Distinct().ToList();
            w.Write(blocks.Count);
            foreach (string block in blocks) w.Write(block);
            w.Write(Devices.Length);
            foreach (var d in Devices)
            {
                w.Write(d.Id); w.Write(blocks.IndexOf(d.Block)); w.Write((int)d.Kind); w.Write(d.On); w.Write((int)d.State);
                w.Write(d.Group); w.Write(d.FeedsUs); w.Write(d.X); w.Write(d.Y); w.Write(d.Z);
                w.Write(d.Fire != null);
                d.Fire?.Write(w);
            }
        });

        /// <summary>Reads and checks what <see cref="Encode"/> wrote.</summary>
        /// <exception cref="InvalidDataException">It is damaged. A cut one gives an <see cref="EndOfStreamException"/>.</exception>
        public static PanelView Read(byte[] bytes)
        {
            var v = new PanelView();
            SupplyWire.Decode(bytes, r =>
            {
                v.Ready = SupplyWire.Bool(r); v.Night = SupplyWire.Bool(r); v.Message = SupplyWire.Text(r, MaxTextBytes);
                v.Alerters = r.ReadInt32(); v.Left = r.ReadInt32();
                v.Groups = new PanelGroup[SupplyWire.Count(r, PanelBoard.MaxGroups)];
                for (int i = 0; i < v.Groups.Length; i++)
                    v.Groups[i] = new PanelGroup { Id = r.ReadInt32(), Name = SupplyWire.Text(r, PanelBoard.MaxNameLength * 4), Mode = PanelBoard.ReadMode(r) };
                var blocks = new string[SupplyWire.Count(r, MaxDevices)];
                for (int i = 0; i < blocks.Length; i++)
                    blocks[i] = SupplyWire.Text(r, MaxBlockBytes);
                v.Devices = new PanelDevice[SupplyWire.Count(r, MaxDevices)];
                for (int i = 0; i < v.Devices.Length; i++)
                    v.Devices[i] = new PanelDevice { Id = r.ReadInt64(), Block = blocks[SupplyWire.Count(r, blocks.Length - 1)],
                        Kind = MonitorReport.ReadState<PanelKind>(r), On = SupplyWire.Bool(r), State = MonitorReport.ReadState<TrapState>(r),
                        Group = r.ReadInt32(), FeedsUs = SupplyWire.Bool(r), X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(),
                        Fire = SupplyWire.Bool(r) ? PanelFire.Read(r) : null };
            });
            return v;
        }
    }
}
