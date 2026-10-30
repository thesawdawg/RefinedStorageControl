using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RefinedStorageControl.Core;

namespace RefinedStorageControl.Diagnostics
{
    // Restricted v47 chunk / TE19 / composite18 / storage20 / grid2 decoder.
    // Inspected powered/trap/trigger/light neighbors are skipped without native object instantiation.
    public static class CompositeStorageReader
    {
        public sealed class Target
        {
            public Target(string identity, int featureHash)
            {
                if (!PrimaryRegionChunk.TryProvider(identity, out _, out _)) throw new ArgumentException("Invalid physical provider.");
                Identity = identity; FeatureHash = featureHash;
                PositionKey.Unpack(long.Parse(identity.Substring(10), System.Globalization.CultureInfo.InvariantCulture), out int x, out int y, out int z);
                X = x; Y = y; Z = z;
            }
            public string Identity { get; }
            public int FeatureHash { get; }
            public int X { get; }
            public int Y { get; }
            public int Z { get; }
        }
        public static Dictionary<string, byte[]> Read(Stream body, int chunkX, int chunkZ, Target[] targets, Action<BinaryReader> readItem,
            Action<BinaryReader> readEntity = null)
        {
            if (body == null || !body.CanSeek || body.Length > PrimaryRegionChunk.DecodedLimit || targets == null
                || targets.Length < 1 || targets.Length > ProviderMutationEvidence.MaxProviders || readItem == null
                || targets.Any(t => t == null || (t.X >> 4) != chunkX || (t.Z >> 4) != chunkZ)
                || targets.Select(t => t.Identity).Distinct().Count() != targets.Length) throw new InvalidDataException("Invalid chunk decode request.");
            body.Position = 0; var r = new BinaryReader(body, System.Text.Encoding.UTF8, true);
            if (r.ReadInt32() != chunkX || r.ReadInt32() != 0 || r.ReadInt32() != chunkZ) throw new InvalidDataException("Wrong chunk coordinates.");
            Skip(r, 8); var layers = new uint[64][];
            for (int layer = 0; layer < 64; layer++)
            {
                if (!Bool(r)) continue;
                byte[] low = Bool(r) ? Bytes(r, 1024) : null; byte same = low == null ? r.ReadByte() : (byte)0;
                byte[] high = Bool(r) ? Bytes(r, 3072) : null; var blocks = new uint[1024];
                for (int i = 0; i < blocks.Length; i++) blocks[i] = (uint)((low == null ? same : low[i])
                    | (high == null ? 0 : high[i * 3] << 8 | high[i * 3 + 1] << 16 | high[i * 3 + 2] << 24));
                layers[layer] = blocks;
            }
            Channel(r, 1); Skip(r, 256 + 256 + 32 + 256 + 1536 + 2);
            int custom = r.ReadUInt16(); if (custom > 1024) throw new InvalidDataException("Too many custom chunk entries.");
            for (int i = 0; i < custom; i++) { Text(r); Skip(r, 8); Bool(r); Skip(r, r.ReadUInt16()); }
            Skip(r, 768); Channel(r, 1); Channel(r, 1); Channel(r, 2); Channel(r, 6); Channel(r, 2);
            Bool(r);
            int savedEntities = r.ReadInt32();
            if (savedEntities < 0 || savedEntities > 4096 || (savedEntities > 0 && readEntity == null))
                throw new InvalidDataException("Unsupported saved entity count/decoder.");
            for (int i = 0; i < savedEntities; i++) readEntity(r);
            int entities = r.ReadInt32(); if (entities < 0 || entities > 4096) throw new InvalidDataException("Invalid tile entity count.");
            var found = new Dictionary<string, byte[]>(StringComparer.Ordinal); var positions = new HashSet<long>();
            for (int n = 0; n < entities; n++)
            {
                int tileType = r.ReadInt32();
                if ((tileType != 25 && tileType != 12 && (tileType < 15 || tileType > 21)) || r.ReadUInt16() != 19)
                    throw new InvalidDataException("Unsupported tile entity format.");
                int x = r.ReadInt32(), y = r.ReadInt32(), z = r.ReadInt32();
                if (x < 0 || x > 15 || z < 0 || z > 15 || y < 0 || y > 255) throw new InvalidDataException("Invalid local tile position.");
                long pos = PositionKey.Pack((chunkX << 4) + x, y, (chunkZ << 4) + z);
                if (!positions.Add(pos)) throw new InvalidDataException("Duplicate tile position.");
                Skip(r, 8);
                uint raw = layers[y >> 2]?[(x + (z << 4) + (y & 3) * 256)] ?? 0;
                if (tileType != 25)
                {
                    if ((raw & 65535) == 0 || (raw & (1u << 30)) != 0) throw new InvalidDataException("Powered tile block missing/child.");
                    if (tileType == 12) SavedWorkstationRecord.Skip(r, readItem);
                    else if (tileType == 20) { if (r.ReadUInt16() != 18) throw new InvalidDataException("Unsupported saved sleeper version."); Skip(r, 12); }
                    else Neighbor(r, tileType); continue;
                }
                if (r.ReadUInt16() != 18) throw new InvalidDataException("Unsupported composite version.");
                long end = Marker(r); int type = r.ReadInt32();
                if ((raw & 65535) != type || (raw & (1u << 30)) != 0) throw new InvalidDataException("Tile block identity mismatch.");
                bool owner = Owner(r);
                int modules = r.ReadByte(); var seen = new HashSet<int>();
                var target = targets.FirstOrDefault(t => t.X == (chunkX << 4) + x && t.Y == y && t.Z == (chunkZ << 4) + z);
                for (int i = 0; i < modules; i++)
                {
                    int hash = r.ReadInt32(); long featureEnd = Marker(r);
                    if (!seen.Add(hash) || featureEnd > end) throw new InvalidDataException("Invalid composite feature boundary.");
                    if (target != null && hash == target.FeatureHash)
                    {
                        if (!owner || featureEnd - body.Position > ProviderMutationEvidence.SnapshotLimit) throw new InvalidDataException("Unowned/oversized saved storage.");
                        var payload = Bytes(r, (int)(featureEnd - body.Position));
                        found.Add(target.Identity, Grid(target.Identity, type, payload, readItem));
                    }
                    body.Position = featureEnd;
                }
                if (body.Position != end) throw new InvalidDataException("Composite size mismatch.");
            }
            if (found.Count != targets.Length) throw new InvalidDataException("Requested storage feature missing from primary chunk.");
            return found;
        }
        private static void Neighbor(BinaryReader r, int tileType)
        {
            if (tileType == 18)
            {
                if (r.ReadUInt16() != 18) throw new InvalidDataException("Unsupported saved light version.");
                Skip(r, 27); return; // intensity/range/color/type/angle/shadows/state/rate/delay, never applied
            }
            Powered(r);
            if (tileType == 17 || tileType == 21)
            {
                // Trap extends PoweredBlock: a SECOND local18 marker follows the inherited one.
                if (r.ReadUInt16() != 18) throw new InvalidDataException("Unsupported saved trap version.");
                Owner(r);
            }
            else if (tileType == 19)
            {
                byte trigger = r.ReadByte();
                if (trigger > 4) throw new InvalidDataException("Unknown saved trigger type.");
                if (trigger == 3) Owner(r); // motion only; live target/delay/duration fields are not saved here
            }
        }
        private static bool Owner(BinaryReader r)
        { bool present = Bool(r); if (present) { r.ReadByte(); Text(r); Text(r); } return present; }
        private static void Powered(BinaryReader r)
        {
            if (r.ReadInt32() != 1) throw new InvalidDataException("Unsupported powered payload version.");
            Bool(r);
            if (r.ReadByte() > 11) throw new InvalidDataException("Unknown power item type.");
            int wires = r.ReadByte(); Skip(r, wires * 12); Skip(r, 12 + 8);
            // PoweredBlock, PowerSource and Trigger append local version 18 in persistency.
            // Fuel, battery slots, toggles and live IsPowered are NOT in these saved tile payloads.
            if (r.ReadUInt16() != 18) throw new InvalidDataException("Unsupported powered block/source version.");
        }
        private static byte[] Grid(string identity, int type, byte[] bytes, Action<BinaryReader> readItem)
        {
            using (var stream = new MemoryStream(bytes))
            {
                var r = new BinaryReader(stream);
                if (r.ReadUInt16() != 20) throw new InvalidDataException("Unsupported storage version.");
                if (Bool(r)) Text(r);
                if (r.ReadUInt16() != 2) throw new InvalidDataException("Unsupported grid version.");
                int width = r.ReadInt32(), height = r.ReadInt32(), slots = r.ReadInt16();
                if (width < 0 || height < 0 || slots < 0 || slots > 4096 || (long)width * height != slots) throw new InvalidDataException("Invalid grid dimensions.");
                var counts = new int[slots]; var items = new byte[slots][];
                for (int i = 0; i < slots; i++)
                {
                    counts[i] = r.ReadUInt16(); if (counts[i] == 0) continue;
                    long start = stream.Position; readItem(r); long size = stream.Position - start;
                    if (size <= 0 || size > bytes.Length - start) throw new InvalidDataException("Invalid item boundary.");
                    long end = stream.Position; stream.Position = start; items[i] = Bytes(r, (int)size); stream.Position = end;
                }
                int lockCount = 0; byte[] locks = Array.Empty<byte>();
                if (Bool(r)) { lockCount = Seven(r); if (lockCount > 4096) throw new InvalidDataException("Too many slot locks."); locks = Bytes(r, (lockCount + 7) / 8); }
                if (Bool(r)) SavedInventoryPreferences.Skip(r, readItem);
                Skip(r, 8); Bool(r);
                if (stream.Position != stream.Length) throw new InvalidDataException("Storage feature size mismatch.");
                return SnapshotDigest.Compute(w =>
                {
                    w.Write(1); w.Write(identity); w.Write(type); w.Write(slots);
                    for (int i = 0; i < slots; i++)
                    { w.Write(i < lockCount && (locks[i >> 3] & (1 << (i & 7))) != 0); w.Write(counts[i] == 0); if (counts[i] > 0) { w.Write(counts[i]); w.Write(items[i]); } }
                }, ProviderMutationEvidence.SnapshotLimit);
            }
        }
        public static void SkipItem(BinaryReader r, Func<int, bool> isModifier)
        { int nodes = 0; Item(r, isModifier, 0, ref nodes); }
        private static void Item(BinaryReader r, Func<int, bool> isModifier, int depth, ref int nodes)
        {
            if (depth > 8 || ++nodes > 256) throw new InvalidDataException("Item nesting limit exceeded.");
            byte version = r.ReadByte(); if (version == 0) return;
            if (version != 9 || isModifier == null) throw new InvalidDataException("Unsupported item format.");
            byte flags = r.ReadByte(); if ((flags & ~3) != 0) throw new InvalidDataException("Unknown item flags.");
            int type = r.ReadUInt16() + ((flags & 1) != 0 ? 65536 : 0); Skip(r, 8);
            int metadata = r.ReadByte();
            for (int i = 0; i < metadata; i++)
            { Text(r); int tag = r.ReadInt32(); if (tag == 1 || tag == 2) Skip(r, 4); else if (tag == 3) Text(r); else throw new InvalidDataException("Unsupported item metadata type."); }
            if ((flags & 2) != 0) Skip(r, r.ReadByte() * 5);
            if (!isModifier(type))
                for (int group = 0; group < 2; group++)
                { int count = r.ReadByte(); for (int i = 0; i < count; i++) if (Bool(r)) Item(r, isModifier, depth + 1, ref nodes); }
            Skip(r, 4); if (Bool(r)) Skip(r, 8);
        }
        private static void Channel(BinaryReader r, int bytesPerValue)
        { for (int i = 0; i < 64; i++) Skip(r, Bool(r) ? bytesPerValue : bytesPerValue * 1024); }
        private static long Marker(BinaryReader r)
        { long start = r.BaseStream.Position; uint size = r.ReadUInt32(); if (size < 4 || size > r.BaseStream.Length - start) throw new InvalidDataException("Invalid feature size marker."); return start + size; }
        private static bool Bool(BinaryReader r)
        { byte b = r.ReadByte(); if (b > 1) throw new InvalidDataException("Invalid boolean."); return b == 1; }
        private static int Seven(BinaryReader r)
        { int value = 0; for (int i = 0; i < 5; i++) { byte b = r.ReadByte(); if (i == 4 && b > 7) throw new InvalidDataException("Invalid length."); value |= (b & 127) << (i * 7); if (b < 128) return value; } throw new InvalidDataException("Invalid length."); }
        private static void Text(BinaryReader r)
        { int length = Seven(r); if (length > 4096) throw new InvalidDataException("Oversized saved string."); Skip(r, length); }
        private static void Skip(BinaryReader r, int count)
        { if (count < 0 || count > r.BaseStream.Length - r.BaseStream.Position) throw new EndOfStreamException(); r.BaseStream.Position += count; }
        private static byte[] Bytes(BinaryReader r, int count)
        { if (count < 0 || count > r.BaseStream.Length - r.BaseStream.Position) throw new EndOfStreamException(); return r.ReadBytes(count); }
    }
}
