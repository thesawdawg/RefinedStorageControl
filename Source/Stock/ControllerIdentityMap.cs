using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RefinedStorageControl.Stock
{
    // Opaque native ChunkCustomData payload, scoped to world AND chunk. Never a coordinate-derived Guid.
    public sealed class ControllerIdentityMap
    {
        public const int MaxControllers = 2048, MaxBytes = 40 * 1024;
        private readonly Dictionary<ushort, Guid> _ids = new Dictionary<ushort, Guid>();
        public Guid World { get; }
        public int X { get; }
        public int Z { get; }
        public ControllerIdentityMap(Guid world, int x, int z)
        { if (world == Guid.Empty) throw new ArgumentException("Missing identity world."); World = world; X = x; Z = z; }
        public static ushort Local(int x, int y, int z)
        { if (x < 0 || x > 15 || z < 0 || z > 15 || y < 0 || y > 255) throw new ArgumentException("Invalid controller local position."); return (ushort)(x | z << 4 | y << 8); }
        public Guid Get(ushort local) => _ids.TryGetValue(local, out var id) ? id : Guid.Empty;
        public void Put(ushort local, Guid id)
        {
            if (id == Guid.Empty || _ids.Any(p => p.Key != local && p.Value == id)) throw new ArgumentException("Invalid or duplicated controller identity.");
            if (!_ids.ContainsKey(local) && _ids.Count >= MaxControllers) throw new InvalidOperationException("Controller identity capacity reached.");
            _ids[local] = id;
        }
        public Guid Remove(ushort local) { var id = Get(local); _ids.Remove(local); return id; }
        public byte[] Encode()
        {
            using (var m = new MemoryStream())
            {
                var w = new BinaryWriter(m); w.Write(new byte[] { 82, 83, 67, 73 }); w.Write(1); w.Write(World.ToByteArray()); w.Write(X); w.Write(Z); w.Write(_ids.Count);
                foreach (var p in _ids.OrderBy(p => p.Key)) { w.Write(p.Key); w.Write(p.Value.ToByteArray()); }
                w.Flush(); if (m.Length > MaxBytes || m.Length > ushort.MaxValue) throw new InvalidDataException("Oversized controller identity payload."); return m.ToArray();
            }
        }
        public static ControllerIdentityMap Read(byte[] bytes, Guid world, int x, int z)
        {
            if (bytes == null || bytes.Length > MaxBytes) throw new InvalidDataException("Invalid controller identity payload.");
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (!r.ReadBytes(4).SequenceEqual(new byte[] { 82, 83, 67, 73 }) || r.ReadInt32() != 1
                        || new Guid(Exact(r, 16)) != world || r.ReadInt32() != x || r.ReadInt32() != z)
                        throw new InvalidDataException("Unknown, wrong-world or copied-chunk controller metadata.");
                    int count = r.ReadInt32(); if (count < 0 || count > MaxControllers) throw new InvalidDataException("Invalid controller identity count.");
                    var map = new ControllerIdentityMap(world, x, z);
                    for (int i = 0; i < count; i++)
                    {
                        ushort local = r.ReadUInt16(); if (map._ids.ContainsKey(local)) throw new InvalidDataException("Duplicate controller position.");
                        map.Put(local, new Guid(Exact(r, 16)));
                    }
                    if (r.BaseStream.Position != r.BaseStream.Length) throw new InvalidDataException("Trailing controller metadata.");
                    return map;
                }
            }
            catch (Exception e) when (e is EndOfStreamException || e is ArgumentException || e is InvalidOperationException)
            { throw new InvalidDataException("Invalid controller metadata.", e); }
        }
        private static byte[] Exact(BinaryReader r, int n)
        { var b = r.ReadBytes(n); if (b.Length != n) throw new EndOfStreamException(); return b; }
    }
}
