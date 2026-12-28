using System;
using System.Collections.Generic;
using System.Globalization;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Stock;

namespace RefinedStorageControl.Game.Topology
{
    // A random ID per placement, kept in the chunk's own data: it survives unloading and restarts, and a
    // replacement at the same spot gets a new one. One instance per kind of block.
    internal sealed class BlockIdentity
    {
        public static readonly BlockIdentity Controllers = new BlockIdentity(NodeKind.Controller, "controllers", SupplyBoardFile.Archive);
        public static readonly BlockIdentity Docks = new BlockIdentity(NodeKind.Dock, "docks", LogisticsFile.DockRemoved);
        public static readonly BlockIdentity Beacons = new BlockIdentity(NodeKind.Beacon, "beacons", LogisticsFile.BeaconRemoved);

        private const int MaxTracked = 16384;
        private readonly Dictionary<Guid, long> Seen = new Dictionary<Guid, long>();
        private readonly HashSet<Guid> Conflicts = new HashSet<Guid>(), Retired = new HashSet<Guid>();
        private readonly NodeKind _kind;
        private readonly string _key;
        private readonly Action<Guid> _removed;
        private bool _ready;
        private string _blocked;

        private BlockIdentity(NodeKind kind, string key, Action<Guid> removed)
        {
            _kind = kind;
            _key = "rsc." + key + ".v1.";
            _removed = removed;
        }

        public void Reset() { Seen.Clear(); Conflicts.Clear(); Retired.Clear(); _ready = false; _blocked = null; }
        public void StartWorld() { _ready = ConnectionManager.Instance.IsServer && DiskFile.Store != null; }
        private string Key(Guid world, Chunk c) => _key + world.ToString("N") + "."
            + c.X.ToString(CultureInfo.InvariantCulture) + "." + c.Z.ToString(CultureInfo.InvariantCulture);
        private static ushort Local(Vector3i pos) => ControllerIdentityMap.Local(pos.x & 15, pos.y, pos.z & 15);
        private ControllerIdentityMap Read(Chunk chunk, Guid world)
        {
            if (!chunk.ChunkCustomData.dict.TryGetValue(Key(world, chunk), out var data)) return new ControllerIdentityMap(world, chunk.X, chunk.Z);
            if (data == null || data.isSavedToNetwork || data.expiresInWorldTime != ulong.MaxValue)
                throw new InvalidOperationException(_kind + " metadata flags changed; preserve the chunk for inspection.");
            return ControllerIdentityMap.Read(data.data, world, chunk.X, chunk.Z);
        }
        private void Write(Chunk chunk, ControllerIdentityMap map)
        {
            var data = new ChunkCustomData(Key(map.World, chunk), ulong.MaxValue, false) { data = map.Encode() };
            chunk.ChunkCustomData.Set(data.key, data); chunk.isModified = true;
        }
        private void Register(Guid id, Vector3i pos)
        {
            if (_blocked != null) throw new InvalidOperationException(_blocked);
            long key = PositionKey.Pack(pos.x, pos.y, pos.z);
            if (Seen.TryGetValue(id, out long old) && old != key) Conflicts.Add(id);
            if (Conflicts.Contains(id) || Retired.Contains(id)) throw new InvalidOperationException("Duplicated or retired controller identity; preserve metadata for inspection.");
            if (!Seen.ContainsKey(id) && Seen.Count >= MaxTracked) throw new InvalidOperationException("Live controller identity capacity reached.");
            Seen[id] = key;
        }
        private void Retire(Guid id, Vector3i pos)
        {
            if (id == Guid.Empty) return;
            if (!Seen.ContainsKey(id) && Seen.Count >= MaxTracked)
            { _blocked = _kind + " retirement capacity reached; identity operations blocked for this session."; return; }
            Seen[id] = PositionKey.Pack(pos.x, pos.y, pos.z); Retired.Add(id);
        }
        public bool TryResolve(Vector3i pos, out Guid id, out string reason)
        {
            id = Guid.Empty; reason = null;
            try
            {
                var world = GameManager.Instance.World; var identity = DiskFile.Store?.WorldId ?? Guid.Empty;
                if (_blocked != null) throw new InvalidOperationException(_blocked);
                if (!_ready || !ConnectionManager.Instance.IsServer || identity == Guid.Empty || world == null
                    || world.GetBlock(pos).ischild
                    || !RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var role, out _) || role != _kind)
                    throw new InvalidOperationException(_kind + " identity is not ready.");
                var chunk = world.GetChunkFromWorldPos(pos) as Chunk;
                if (chunk == null || chunk.X != pos.x >> 4 || chunk.Z != pos.z >> 4) throw new InvalidOperationException(_kind + " chunk unavailable.");
                var map = Read(chunk, identity); ushort local = Local(pos); var found = map.Get(local);
                if (found == Guid.Empty) { found = Guid.NewGuid(); map.Put(local, found); Write(chunk, map); }
                Register(found, pos); id = found; return true;
            }
            catch (Exception e) { reason = _kind + " identity unavailable: " + e.Message; return false; }
        }
        /// <summary>Returns the saved ID without creating one; empty if there is none. The chunk must be loaded.</summary>
        public Guid Peek(Vector3i pos)
        {
            var world = GameManager.Instance.World;
            if (!_ready || !(world?.GetChunkFromWorldPos(pos) is Chunk chunk) || world.GetBlock(pos).ischild
                || !RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var role, out _) || role != _kind) return Guid.Empty;
            return Read(chunk, DiskFile.Store.WorldId).Get(Local(pos));
        }
        public void Placed(Chunk chunk, Vector3i pos, BlockValue value)
        {
            if (!_ready || value.ischild || !ConnectionManager.Instance.IsServer || chunk == null || DiskFile.Store == null
                || !RscBlocks.TryGetRole(value.Block, out var role, out _) || role != _kind) return;
            try
            {
                var map = Read(chunk, DiskFile.Store.WorldId); ushort local = Local(pos); var old = map.Remove(local);
                Retire(old, pos);
                if (old != Guid.Empty) _removed(old);
                var id = Guid.NewGuid(); map.Put(local, id); Write(chunk, map); Register(id, pos);
            }
            catch (Exception e) { RscLog.Warning(_kind + " placement metadata unavailable; normal wiring unaffected: " + e.Message); }
        }
        public void Removed(Chunk chunk, Vector3i pos, BlockValue value)
        {
            if (!_ready || value.ischild || !ConnectionManager.Instance.IsServer || chunk == null || DiskFile.Store == null
                || !RscBlocks.TryGetRole(value.Block, out var role, out _) || role != _kind) return;
            try
            {
                var map = Read(chunk, DiskFile.Store.WorldId); var old = map.Remove(Local(pos));
                if (old == Guid.Empty) return;
                Retire(old, pos);
                _removed(old);
                Write(chunk, map);
            }
            catch (Exception e) { RscLog.Warning(_kind + " retirement metadata unavailable; preserve chunk data: " + e.Message); }
        }
    }
}
