using System;
using System.IO;
using System.Linq;
using RefinedStorageControl.Access;
using RefinedStorageControl.Logistics;
using RefinedStorageControl.Storage;
using static Harness;

// Core path of a delivery, and the failures that would lose or copy a player's items.
internal static class LogisticsTests
{
    private const string Owner = "Local_owner", Friend = "Local_friend", Stranger = "Local_stranger";
    private static readonly FreightRules Rules = new FreightRules();
    private static readonly CargoStack Ammo = new CargoStack("ammo", new ItemKey(new byte[] { 1, 2 }), 150, 100);
    private static readonly CargoStack Gun = new CargoStack("gun", new ItemKey(new byte[] { 9 }), 1, 1);
    private static readonly CargoStack Gas = new CargoStack("gas", new ItemKey(new byte[] { 7 }), 5, 100);

    private sealed class World
    {
        public readonly LogisticsStore Store = new LogisticsStore(Guid.NewGuid());
        public readonly Dock A, B;
        public bool Power = true;

        public World(int distance = 1000)
        {
            A = Store.AddDock(Guid.NewGuid(), 0, 60, 0, Owner);
            B = Store.AddDock(Guid.NewGuid(), distance, 60, 0, Friend);
            Store.Approve(A.Id, B.Id, Friend);
        }

        public FlightPlan Plan => Rules.Plan(A, B);
        public void Run(double seconds, int buffer = 16) { for (int i = 0; i < seconds; i++) Store.Advance(1, _ => Power, buffer); }
        public Shipment Send()
        {
            Store.Stage(A.Id, Ammo, 8);
            Store.Stage(A.Id, Gun, 8);
            return Store.Launch(A.Id, B.Id, Owner, Plan, Gas);
        }

        // Every item in every place it can be; fuel is counted apart because flying spends it.
        public long Cargo => Store.Docks.Sum(d => Units(d.Staging) + Units(d.Buffer)) + Store.Shipments.Sum(s => Units(s.Cargo));
        private static long Units(CargoHold h) => h.Stacks.Where(s => s.ItemName != "gas").Sum(s => (long)s.Count);
    }

    public static void Run()
    {
        Deliver();
        FullBufferAndRecall();
        PowerAndCancel();
        AuthorityAndRevoke();
        DestroyedDocks();
        SaveAndLoad();
        Protocol();
        Marks();
        BeaconTrip();
        LostBeacon();
        BeaconSave();
    }

    // A pad, and the box in it that the game would hold.
    private sealed class Field
    {
        public readonly World W = new World();
        public readonly CargoHold Box = new CargoHold();
        public readonly Beacon Pad;
        public Field() => Pad = W.Store.AddBeacon(Guid.NewGuid(), 1000, 60, 0, Owner);
        public FlightPlan Plan => Rules.Plan(W.A, Pad);
        public long Cargo => W.Cargo + Box.Stacks.Where(s => s.ItemName != "gas").Sum(s => (long)s.Count);

        public Shipment Call(params CargoStack[] order)
        {
            foreach (var cargo in order) W.Store.Stage(W.A.Id, cargo, 8);
            return W.Store.LaunchToBeacon(W.A.Id, Pad.Id, Owner, Plan, Gas);
        }

        public void Unload(Shipment s, int slots = 16) => W.Store.UnloadAtBeacon(s, c => Box.Add(c, slots));
        public void Depart(Shipment s, int slots = 8) => W.Store.DepartBeacon(s, hold => Box.MoveTo(hold, slots));
    }

    private static void BeaconTrip()
    {
        var f = new Field();
        var store = f.W.Store;
        Check(f.Plan.Fuel == 2 * f.W.Plan.Fuel && f.Plan.TravelSeconds == f.W.Plan.TravelSeconds, "A call pays for both ways");
        Reject(() => store.LaunchToBeacon(f.W.A.Id, f.Pad.Id, Stranger, f.Plan, null), "Strangers cannot call a dock's drone");
        var s = f.Call(Ammo, Gun);
        Reject(() => store.LaunchToBeacon(f.W.B.Id, f.Pad.Id, Friend, f.Plan, null), "One drone per pad");
        f.W.Run(60);
        Check(s.Phase == ShipmentPhase.Landed && s.Cargo.Units == 151, "The drone lands and waits");
        f.Unload(s, slots: 1);
        Check(f.Box.Units == 100 && s.Cargo.Units == 51 && f.Cargo == 151, "A full box leaves the rest on board");
        f.Unload(s);
        Check(s.Cargo.IsEmpty && s.Delivered == 151 && f.Cargo == 151, "The pad's box takes everything once");
        f.W.Run(599);
        Check(s.Remaining == 1, "It waits ten minutes");
        store.SendHome(s.Id, Owner);
        f.Box.Take(0, 100); // the player keeps this
        f.Depart(s);
        Check(s.Phase == ShipmentPhase.Returning && f.Box.IsEmpty && s.Cargo.Units == 51 && store.VisitorOf(f.Pad.Id) == null,
            "It takes what is in the box and frees the pad");
        Reject(() => store.LaunchToBeacon(f.W.A.Id, f.Pad.Id, Owner, f.Plan, null), "Its dock has no drone until it is home");
        f.W.Run(50);
        Check(f.W.A.Buffer.Units == 51 && f.Cargo == 51 && !store.Shipments.Any() && store.History.Count == 2, "The cargo comes home once");

        s = f.Call();
        f.W.Run(60 + 600);
        f.Depart(s);
        f.W.Run(50);
        Check(f.Cargo == 51 && !store.Shipments.Any(), "An empty drone flies both ways");

        s = f.Call(Gun);
        store.Cancel(s.Id, Owner);
        Check(f.W.A.Staging.IsEmpty && f.W.A.Buffer.Stacks.Any(c => c.ItemName == "gas") && f.Cargo == 52, "A cancelled call is stored at the base");
    }

    private static void LostBeacon()
    {
        var f = new Field();
        var s = f.Call(Ammo);
        f.W.Run(20);
        f.W.Store.SetBeaconPresent(f.Pad.Id, false);
        Check(s.Phase == ShipmentPhase.Returning && s.Remaining == 10, "A drone turns back when its pad is lost");
        f.W.Run(10);
        Check(f.W.A.Buffer.Units == 150 && !f.W.Store.Beacons.Any() && f.Cargo == 150, "Its cargo comes home and the pad is forgotten");

        f = new Field();
        s = f.Call(Ammo);
        f.W.Store.SetBeaconPresent(f.Pad.Id, false);
        Check(!f.W.Store.Shipments.Any() && f.W.A.Buffer.Units == 155, "A drone that has not left stays home with its fuel");

        f = new Field();
        s = f.Call(Ammo);
        f.W.Run(60);
        f.W.Store.SetPresent(f.W.A.Id, false);
        f.Depart(s);
        f.W.Run(52);
        Check(s.Phase == ShipmentPhase.Stranded && f.Cargo == 150, "Cargo can be recovered when the home dock is lost");
    }

    private static void BeaconSave()
    {
        var f = new Field();
        f.Call(Ammo);
        f.W.Run(70);
        byte[] bytes = Save(f.W.Store);
        var loaded = Load(bytes, f.W.Store.World);
        var s = loaded.Shipments.Single();
        Check(Save(loaded).SequenceEqual(bytes) && s.Phase == ShipmentPhase.Landed && s.Remaining == 590 && loaded.GetBeacon(f.Pad.Id).Owner == Owner,
            "A waiting drone and its pad survive a restart");

        // Version 1 is the same file without the pads at its end.
        var w = new World();
        w.Send();
        byte[] v2 = Save(w.Store), payload = v2.Skip(12).Take(v2.Length - 12 - 32 - 4).ToArray();
        using (var sha = System.Security.Cryptography.SHA256.Create())
            Check(Save(Load(v2.Take(4).Concat(BitConverter.GetBytes(1)).Concat(BitConverter.GetBytes(payload.Length)).Concat(payload)
                .Concat(sha.ComputeHash(payload)).ToArray(), w.Store.World)).SequenceEqual(v2), "Files from before Beacon-Pads still load");
    }

    private static void Deliver()
    {
        var w = new World();
        Check(w.Plan.TravelSeconds == 50 && w.Plan.Fuel == 50 && w.Plan.InRange, "Flight plan scales with distance");
        Check(!Rules.Plan(w.A, new Dock { X = 20000 }).InRange, "Range is finite");
        var s = w.Send();
        Check(w.A.Staging.IsEmpty && s.Cargo.Units == 151 && w.Cargo == 151, "Launch moves cargo out of staging");
        Check(s.Manifest.Sum(c => c.Count) == 151, "The flight remembers what was loaded");
        Reject(() => w.Store.Stage(w.A.Id, Gun, 8), "Bay is closed while charging");
        w.Run(10);
        Check(s.Phase == ShipmentPhase.Outbound && s.Fuel.IsEmpty, "Departure spends the fuel");
        w.Run(49);
        Check(w.B.Buffer.IsEmpty, "Nothing arrives early");
        w.Run(1);
        Check(w.B.Buffer.Units == 151 && w.Cargo == 151 && !w.Store.Shipments.Any(), "Everything arrives once");
        w.Run(100);
        Check(w.Cargo == 151, "A finished flight delivers nothing more");
        Check(w.B.Buffer.Stacks.Count == 3 && w.B.Buffer.Stacks[0].Count == 100, "Stacks keep their size limit");
    }

    private static void FullBufferAndRecall()
    {
        var w = new World();
        var s = w.Send();
        w.Run(61, buffer: 1);
        Check(s.Phase == ShipmentPhase.Unloading && s.Delivered == 100 && w.Cargo == 151, "A full buffer takes only what fits");
        Check(w.Store.Waiting(s).Contains("full"), "The wait is explained");
        w.Store.Recall(s.Id, Owner);
        w.Run(51);
        Check(w.A.Buffer.Units == 51 && w.B.Buffer.Units == 100 && w.Cargo == 151, "Recall returns only the rest");
        s = w.Send();
        w.Run(20);
        w.Store.Recall(s.Id, Owner);
        Check(s.Remaining == 10, "An early recall flies back the same distance");
    }

    private static void PowerAndCancel()
    {
        var w = new World { Power = false };
        var s = w.Send();
        w.Run(100);
        Check(s.Phase == ShipmentPhase.Charging, "No power, no departure");
        Reject(() => w.Store.Launch(w.A.Id, w.B.Id, Owner, w.Plan, null), "One flight per dock");
        w.Store.Cancel(s.Id, Owner);
        Check(w.A.Staging.Units == 156 && !w.Store.Shipments.Any(), "Cancel returns cargo and fuel");
        Reject(() => w.Store.Cancel(s.Id, Owner), "Cancel works once");
        w.Power = true;
        s = w.Store.Launch(w.A.Id, w.B.Id, Owner, w.Plan, null);
        w.Run(11);
        w.Power = false;
        w.Run(50);
        Check(w.Cargo == 151 && !w.Store.Shipments.Any(), "A flight in the air needs no power");
    }

    private static void AuthorityAndRevoke()
    {
        var w = new World();
        w.Store.Stage(w.A.Id, Gun, 8);
        Reject(() => w.Store.Launch(w.A.Id, w.B.Id, Stranger, w.Plan, null), "Strangers cannot send");
        Reject(() => w.Store.Launch(w.B.Id, w.A.Id, Friend, w.Plan, null), "A route has one direction");
        Reject(() => w.Store.Approve(w.A.Id, w.B.Id, Owner), "Only the destination approves");
        Reject(() => w.Store.SetOperator(w.A.Id, Stranger, Stranger, DigitalPermission.All), "Strangers cannot add themselves");
        w.Store.SetOperator(w.A.Id, Owner, Friend, DigitalAcl.DefaultGrant);
        var s = w.Store.Launch(w.A.Id, w.B.Id, Friend, w.Plan, null);
        w.Run(20);
        w.Store.Revoke(w.A.Id, w.B.Id, Friend);
        w.Store.Approve(w.A.Id, w.B.Id, Friend);
        w.Run(100);
        Check(s.Phase == ShipmentPhase.Unloading && w.B.Buffer.IsEmpty, "A new approval does not cover an old flight");
        Reject(() => w.Store.Recall(s.Id, Stranger), "Strangers cannot recall");
        w.Store.Recall(s.Id, Owner);
        w.Run(100);
        Check(w.A.Buffer.Units == 1, "A revoked flight comes home");
    }

    private static void DestroyedDocks()
    {
        var w = new World();
        var s = w.Send();
        Check(!w.Store.IsIdle(w.A.Id) && !w.Store.IsIdle(w.B.Id), "Docks in use are not idle");
        w.Run(20);
        w.Store.SetPresent(w.B.Id, false);
        w.Run(100);
        Check(s.Phase == ShipmentPhase.Unloading && w.Cargo == 151, "Cargo waits when the destination is destroyed");
        w.Store.SetPresent(w.A.Id, false);
        w.Run(1);
        Check(s.Phase == ShipmentPhase.Stranded && w.Cargo == 151, "Cargo is stranded when both docks are gone");
        var c = w.Store.AddDock(Guid.NewGuid(), 0, 60, 0, Stranger);
        Check(w.Store.Recover(c.Id, Stranger, false, 16) == 0, "Strangers recover nothing");
        var home = w.Store.AddDock(Guid.NewGuid(), 0, 60, 0, Owner);
        Check(w.Store.Recover(home.Id, Owner, false, 1) == 100 && w.Cargo == 151, "Recovery takes what fits");
        Check(w.Store.Recover(home.Id, Owner, false, 16) == 51 && w.Store.Recover(home.Id, Owner, false, 16) == 0 && w.Cargo == 151,
            "Recovery never copies cargo");
        Check(w.Store.Docks.Count() == 2, "Empty lost docks are forgotten");

        var held = new World();
        held.Store.Stage(held.A.Id, Gun, 8);
        held.Store.SetPresent(held.A.Id, false);
        Check(held.Cargo == 1 && !held.Store.Routes.Any(), "A destroyed dock keeps its cargo and loses its routes");
    }

    private static void SaveAndLoad()
    {
        var w = new World();
        var s = w.Send();
        w.Store.Stage(w.B.Id, Gun, 8);
        w.Run(20);
        byte[] bytes = Save(w.Store);
        var loaded = Load(bytes, w.Store.World);
        Check(Save(loaded).SequenceEqual(bytes), "Save files round-trip byte for byte");
        for (int i = 0; i < 100; i++) loaded.Advance(1, _ => true, 16);
        Check(loaded.Get(w.B.Id).Buffer.Units == 151 && !loaded.Shipments.Any(), "A flight continues once after loading");
        Reject<InvalidDataException>(() => Load(bytes, Guid.NewGuid()), "Another world's file is refused");
        bytes[bytes.Length / 2] ^= 1;
        Reject<InvalidDataException>(() => Load(bytes, w.Store.World), "Damaged files are refused");
        Reject<InvalidDataException>(() => Load(bytes.Take(bytes.Length - 40).ToArray(), w.Store.World), "Cut-off files are refused");
    }

    private static void Protocol()
    {
        var q = new DockRequest { Action = DockAction.Load, Id = Guid.NewGuid(), Item = -5, Count = 20, Search = "ammo" };
        q.Starts[2] = 8;
        Check(DockRequest.Read(q.Encode()).Encode().SequenceEqual(q.Encode()), "Requests round-trip");
        Reject<InvalidDataException>(() => new DockRequest { Count = -1 }.Encode(), "Negative counts are refused");
        var v = new DockView { Available = true, Name = "Main", Message = new string('x', 5000) };
        v[DockList.Bay].Rows = new[] { new DockRow { Label = "gun", Marked = true } };
        var read = DockView.Read(v.Encode());
        Check(read.Name == "Main" && read.Message.Length == 1024 && read[DockList.Bay].Rows[0].Label == "gun", "Views round-trip within limits");
    }

    private static void Marks()
    {
        var w = new World();
        var mine = w.Store.MarksFor(Owner);
        Check(mine.Length == 1 && mine[0].Id == w.A.Id && mine[0].Label == w.A.Label, "The map marks a player's own docks");
        Check(w.Store.MarksFor(Stranger).Length == 0 && w.Store.MarksFor(null).Length == 0, "Strangers learn no dock's place");
        w.Store.SetOperator(w.A.Id, Owner, Stranger, DigitalAcl.DefaultGrant);
        w.Store.Rename(w.A.Id, Owner, new string('\u8349', LogisticsStore.MaxNameLength));
        var theirs = w.Store.MarksFor(Stranger);
        Check(theirs.Length == 1 && !theirs[0].Equals(mine[0]), "Access adds a mark, and a new name changes it");
        Check(DockMarks.Read(DockMarks.Encode(theirs)).SequenceEqual(theirs), "Marks round-trip");
        Check(DockMarks.Encode(Enumerable.Repeat(theirs[0], DockMarks.Max).ToArray()).Length > 0, "The longest list fits in one message");
        w.Store.SetPresent(w.A.Id, false);
        Check(w.Store.MarksFor(Owner).Length == 0, "A lost dock leaves the map");
    }

    private static byte[] Save(LogisticsStore store)
    {
        using (var m = new MemoryStream())
        {
            LogisticsSerializer.Write(new BinaryWriter(m), store);
            return m.ToArray();
        }
    }

    private static LogisticsStore Load(byte[] bytes, Guid world) =>
        LogisticsSerializer.Read(new BinaryReader(new MemoryStream(bytes)), world);
}
