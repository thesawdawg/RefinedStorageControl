using System;
using System.Collections.Generic;
using System.Globalization;
using RefinedStorageControl.Core;
using RefinedStorageControl.Game.Persistence;
using RefinedStorageControl.Stock;

namespace RefinedStorageControl.Game.Topology
{
    internal static class ControllerIdentity
    {
        private const int MaxTracked = 16384;
        private static readonly Dictionary<Guid, long> Seen = new Dictionary<Guid, long>();
        private static readonly HashSet<Guid> Conflicts = new HashSet<Guid>(), Retired = new HashSet<Guid>();
        private static bool _ready;
        private static string _blocked;
        public static void Reset() { Seen.Clear(); Conflicts.Clear(); Retired.Clear(); _ready = false; _blocked = null; }
        public static void StartWorld() { _ready = ConnectionManager.Instance.IsServer && DiskFile.Store != null; }
        private static string Key(Guid world, Chunk c) => "rsc.controllers.v1." + world.ToString("N") + "."
            + c.X.ToString(CultureInfo.InvariantCulture) + "." + c.Z.ToString(CultureInfo.InvariantCulture);
        private static ushort Local(Vector3i pos) => ControllerIdentityMap.Local(pos.x & 15, pos.y, pos.z & 15);
        private static ControllerIdentityMap Read(Chunk chunk, Guid world)
        {
            if (!chunk.ChunkCustomData.dict.TryGetValue(Key(world, chunk), out var data)) return new ControllerIdentityMap(world, chunk.X, chunk.Z);
            if (data == null || data.isSavedToNetwork || data.expiresInWorldTime != ulong.MaxValue)
                throw new InvalidOperationException("Controller metadata flags changed; preserve the chunk for inspection.");
            return ControllerIdentityMap.Read(data.data, world, chunk.X, chunk.Z);
        }
        private static void Write(Chunk chunk, ControllerIdentityMap map)
        {
            var data = new ChunkCustomData(Key(map.World, chunk), ulong.MaxValue, false) { data = map.Encode() };
            chunk.ChunkCustomData.Set(data.key, data); chunk.isModified = true;
        }
        private static void Register(Guid id, Vector3i pos)
        {
            if (_blocked != null) throw new InvalidOperationException(_blocked);
            long key = PositionKey.Pack(pos.x, pos.y, pos.z);
            if (Seen.TryGetValue(id, out long old) && old != key) Conflicts.Add(id);
            if (Conflicts.Contains(id) || Retired.Contains(id)) throw new InvalidOperationException("Duplicated or retired controller identity; preserve metadata for inspection.");
            if (!Seen.ContainsKey(id) && Seen.Count >= MaxTracked) throw new InvalidOperationException("Live controller identity capacity reached.");
            Seen[id] = key;
        }
        private static void Retire(Guid id, Vector3i pos)
        {
            if (id == Guid.Empty) return;
            if (!Seen.ContainsKey(id) && Seen.Count >= MaxTracked)
            { _blocked = "Controller retirement capacity reached; identity operations blocked for this session."; return; }
            Seen[id] = PositionKey.Pack(pos.x, pos.y, pos.z); Retired.Add(id);
        }
        public static bool TryResolve(Vector3i pos, out Guid id, out string reason)
        {
            id = Guid.Empty; reason = null;
            try
            {
                var world = GameManager.Instance.World; var identity = DiskFile.Store?.WorldId ?? Guid.Empty;
                if (_blocked != null) throw new InvalidOperationException(_blocked);
                if (!_ready || !ConnectionManager.Instance.IsServer || identity == Guid.Empty || world == null
                    || world.GetBlock(pos).ischild
                    || !RscBlocks.TryGetRole(world.GetBlock(pos).Block, out var role, out _) || role != NodeKind.Controller)
                    throw new InvalidOperationException("Controller identity is not ready.");
                var chunk = world.GetChunkFromWorldPos(pos) as Chunk;
                if (chunk == null || chunk.X != pos.x >> 4 || chunk.Z != pos.z >> 4) throw new InvalidOperationException("Controller chunk unavailable.");
                var map = Read(chunk, identity); ushort local = Local(pos); var found = map.Get(local);
                if (found == Guid.Empty) { found = Guid.NewGuid(); map.Put(local, found); Write(chunk, map); }
                Register(found, pos); id = found; return true;
            }
            catch (Exception e) { reason = "Controller identity unavailable: " + e.Message; return false; }
        }
        public static void Placed(Chunk chunk, Vector3i pos, BlockValue value)
        {
            if (!_ready || value.ischild || !ConnectionManager.Instance.IsServer || chunk == null || DiskFile.Store == null
                || !RscBlocks.TryGetRole(value.Block, out var role, out _) || role != NodeKind.Controller) return;
            try
            {
                var map = Read(chunk, DiskFile.Store.WorldId); ushort local = Local(pos); var old = map.Remove(local);
                Retire(old, pos);
                if (old != Guid.Empty) SupplyBoardFile.Archive(old);
                var id = Guid.NewGuid(); map.Put(local, id); Write(chunk, map); Register(id, pos);
            }
            catch (Exception e) { RscLog.Warning("Controller placement metadata unavailable; normal wiring unaffected: " + e.Message); }
        }
        public static void Removed(Chunk chunk, Vector3i pos, BlockValue value)
        {
            if (!_ready || value.ischild || !ConnectionManager.Instance.IsServer || chunk == null || DiskFile.Store == null
                || !RscBlocks.TryGetRole(value.Block, out var role, out _) || role != NodeKind.Controller) return;
            try
            {
                var map = Read(chunk, DiskFile.Store.WorldId); var old = map.Remove(Local(pos));
                if (old == Guid.Empty) return;
                Retire(old, pos);
                SupplyBoardFile.Archive(old);
                Write(chunk, map);
            }
            catch (Exception e) { RscLog.Warning("Controller retirement metadata unavailable; preserve chunk data: " + e.Message); }
        }
    }
}
