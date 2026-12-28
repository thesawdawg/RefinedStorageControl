using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RefinedStorageControl.Access;
using RefinedStorageControl.Storage;
using RefinedStorageControl.Supply;

namespace RefinedStorageControl.Logistics
{
    /// <summary>
    /// RSCF: one world's docks, routes and shipments, protected by a SHA-256 checksum. Version 2 adds
    /// Beacon-Pads at the end; version 1 is still read.
    /// </summary>
    public static class LogisticsSerializer
    {
        public const int Version = 2, MaxFileBytes = 64 << 20;
        private static readonly byte[] Magic = { 82, 83, 67, 70 };
        private const int MaxText = 1024;

        /// <summary>Writes the store.</summary>
        public static void Write(BinaryWriter writer, LogisticsStore store)
        {
            using (var memory = new MemoryStream())
            {
                var w = new BinaryWriter(memory, new UTF8Encoding(false, true));
                w.Write(store.World.ToByteArray());
                w.Write(store.DockMap.Count);
                foreach (var dock in store.DockMap.Values)
                {
                    w.Write(dock.Id.ToByteArray());
                    w.Write(dock.X); w.Write(dock.Y); w.Write(dock.Z);
                    w.Write(dock.Name); w.Write(dock.Present); w.Write(dock.Acl.OwnerId);
                    w.Write(dock.Acl.Entries.Count);
                    foreach (var entry in dock.Acl.Entries) { w.Write(entry.Key); w.Write((byte)entry.Value); }
                    Stacks(w, dock.Staging.Stacks); Stacks(w, dock.Buffer.Stacks);
                }
                w.Write(store.RouteMap.Count);
                foreach (var route in store.RouteMap.Values)
                    Route(w, route);
                w.Write(store.ShipmentMap.Count);
                foreach (var s in store.ShipmentMap.Values)
                {
                    w.Write(s.Id.ToByteArray()); Route(w, s.Route); w.Write(s.Sender); w.Write((byte)s.Phase);
                    w.Write(s.TravelSeconds); w.Write(s.Remaining); w.Write(s.Sent); w.Write(s.Delivered);
                    Stacks(w, s.Cargo.Stacks); Stacks(w, s.Fuel.Stacks); Stacks(w, s.Manifest);
                }
                w.Write(store.HistoryList.Count);
                foreach (var h in store.HistoryList) { w.Write(h.Source.ToByteArray()); w.Write(h.Destination.ToByteArray()); w.Write(h.Text); Stacks(w, h.Manifest); }
                w.Write(store.BeaconMap.Count);
                foreach (var b in store.BeaconMap.Values)
                { w.Write(b.Id.ToByteArray()); w.Write(b.X); w.Write(b.Y); w.Write(b.Z); w.Write(b.Owner); w.Write(b.Present); }
                w.Flush();
                if (memory.Length > MaxFileBytes)
                    throw new InvalidOperationException("The logistics file is too large.");
                byte[] payload = memory.ToArray();
                writer.Write(Magic); writer.Write(Version); writer.Write(payload.Length); writer.Write(payload);
                using (var sha = SHA256.Create())
                    writer.Write(sha.ComputeHash(payload));
            }
        }

        /// <summary>Reads a store and refuses damaged, foreign or unknown data.</summary>
        public static LogisticsStore Read(BinaryReader reader, Guid world)
        {
            try
            {
                bool known = reader.ReadBytes(4).SequenceEqual(Magic);
                int version = reader.ReadInt32();
                if (!known || version < 1 || version > Version)
                    throw new InvalidDataException("Unknown logistics format.");
                int length = SupplyWire.Count(reader, MaxFileBytes);
                byte[] payload = reader.ReadBytes(length);
                using (var sha = SHA256.Create())
                    if (payload.Length != length || !sha.ComputeHash(payload).SequenceEqual(reader.ReadBytes(32)))
                        throw new InvalidDataException("Logistics checksum mismatch.");
                var r = new BinaryReader(new MemoryStream(payload), new UTF8Encoding(false, true));
                var store = Payload(r, world, version);
                if (r.BaseStream.Position != length)
                    throw new InvalidDataException("Trailing logistics data.");
                return store;
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is InvalidOperationException)
            {
                throw new InvalidDataException("Invalid logistics data.", e);
            }
        }

        private static LogisticsStore Payload(BinaryReader r, Guid world, int version)
        {
            if (SupplyWire.Guid(r) != world)
                throw new InvalidDataException("These docks belong to another world.");
            var store = new LogisticsStore(world);
            for (int i = SupplyWire.Count(r, LogisticsStore.MaxDocks); i > 0; i--)
            {
                var dock = new Dock { Id = SupplyWire.Guid(r), X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(),
                    Name = SupplyWire.Text(r, MaxText), Present = SupplyWire.Bool(r), Acl = new DigitalAcl(SupplyWire.Text(r, MaxText)) };
                for (int j = SupplyWire.Count(r, MaxText); j > 0; j--)
                    dock.Acl.RestoreEntry(SupplyWire.Text(r, MaxText), (DigitalPermission)r.ReadByte());
                Hold(r, dock.Staging); Hold(r, dock.Buffer);
                store.DockMap.Add(dock.Id, dock);
            }
            for (int i = SupplyWire.Count(r, LogisticsStore.MaxRoutes); i > 0; i--)
            {
                var route = Route(r, world);
                store.RouteMap.Add((route.SourceDockId, route.DestinationDockId), route);
            }
            for (int i = SupplyWire.Count(r, LogisticsStore.MaxDocks); i > 0; i--)
            {
                var s = new Shipment { Id = SupplyWire.Guid(r), Route = Route(r, world), Sender = SupplyWire.Text(r, MaxText),
                    Phase = (ShipmentPhase)r.ReadByte(), TravelSeconds = Seconds(r), Remaining = Seconds(r), Sent = r.ReadInt64(), Delivered = r.ReadInt64() };
                if (!Enum.IsDefined(typeof(ShipmentPhase), s.Phase) || s.Delivered < 0 || s.Sent < s.Delivered
                    || store.CourierOf(s.Route.SourceDockId) != null)
                    throw new InvalidDataException("Invalid shipment.");
                Hold(r, s.Cargo); Hold(r, s.Fuel); s.Manifest = Stacks(r);
                store.ShipmentMap.Add(s.Id, s);
            }
            for (int i = SupplyWire.Count(r, LogisticsStore.MaxHistory); i > 0; i--)
                store.HistoryList.Add(new FlightRecord { Source = SupplyWire.Guid(r), Destination = SupplyWire.Guid(r), Text = SupplyWire.Text(r, MaxText), Manifest = Stacks(r) });
            for (int i = version < 2 ? 0 : SupplyWire.Count(r, LogisticsStore.MaxDocks); i > 0; i--)
            {
                var b = new Beacon { Id = SupplyWire.Guid(r), X = r.ReadInt32(), Y = r.ReadInt32(), Z = r.ReadInt32(),
                    Owner = SupplyWire.Text(r, MaxText), Present = SupplyWire.Bool(r) };
                store.BeaconMap.Add(b.Id, b);
            }
            return store;
        }

        private static void Route(BinaryWriter w, DockRouteApproval route)
        {
            w.Write(route.ApprovalId.ToByteArray());
            w.Write(route.SourceDockId.ToByteArray());
            w.Write(route.DestinationDockId.ToByteArray());
        }

        private static DockRouteApproval Route(BinaryReader r, Guid world) =>
            new DockRouteApproval(world, SupplyWire.Guid(r), SupplyWire.Guid(r), SupplyWire.Guid(r));

        private static void Stacks(BinaryWriter w, IReadOnlyList<CargoStack> stacks)
        {
            w.Write(stacks.Count);
            foreach (var stack in stacks)
            {
                byte[] key = stack.Key.RawBytes;
                w.Write(stack.ItemName); w.Write(key.Length); w.Write(key); w.Write(stack.Count); w.Write(stack.MaxStack);
            }
        }

        private static void Hold(BinaryReader r, CargoHold hold)
        {
            foreach (var stack in Stacks(r))
                hold.Restore(stack);
        }

        private static List<CargoStack> Stacks(BinaryReader r)
        {
            var stacks = new List<CargoStack>();
            for (int i = SupplyWire.Count(r, CargoHold.MaxSlots); i > 0; i--)
            {
                string name = SupplyWire.Text(r, MaxText);
                byte[] key = r.ReadBytes(SupplyWire.Count(r, CargoStack.MaxKeyBytes));
                stacks.Add(new CargoStack(name, new ItemKey(key), r.ReadInt32(), r.ReadInt32()));
            }
            return stacks;
        }

        private static double Seconds(BinaryReader r)
        {
            double value = r.ReadDouble();
            if (double.IsNaN(value) || value < 0 || value > 1e9)
                throw new InvalidDataException("Invalid travel time.");
            return value;
        }
    }
}
