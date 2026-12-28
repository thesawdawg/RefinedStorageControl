using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RefinedStorageControl.Game.Providers
{
    /// <summary>
    /// Keeps the area around a far-away dock loaded on the host while somebody needs its storage, the way
    /// the game does for air drops. Each use renews a short lease, so an area can never stay loaded by mistake.
    /// </summary>
    internal static class RemoteArea
    {
        // 3 chunks to each side, as the game uses for air drops: about 112 by 112 blocks.
        private const int ViewChunks = 3;
        private const float LeaseSeconds = 20;

        private sealed class Lease
        {
            public ChunkManager.ChunkObserver Observer;
            public float Until;
        }

        private static readonly Dictionary<Vector3i, Lease> Leases = new Dictionary<Vector3i, Lease>();

        /// <summary>Loads an area, or keeps it loaded for a while longer.</summary>
        /// <param name="center">The dock's position.</param>
        /// <param name="limit">How many areas may be loaded at once.</param>
        /// <returns>False if other areas use the whole limit.</returns>
        public static bool Hold(Vector3i center, int limit)
        {
            if (!Leases.TryGetValue(center, out var lease))
            {
                if (Leases.Count >= limit)
                    return false;
                Leases[center] = lease = new Lease { Observer = GameManager.Instance.AddChunkObserver(center.ToVector3(), false, ViewChunks, -1) };
                RscLog.Event("area", "loading the area around " + center);
            }
            lease.Until = Time.realtimeSinceStartup + LeaseSeconds;
            return true;
        }

        /// <summary>Releases areas nobody has used lately. Call it regularly on the host.</summary>
        public static void Tick()
        {
            foreach (var pair in Leases.Where(l => l.Value.Until < Time.realtimeSinceStartup).ToList())
            {
                Leases.Remove(pair.Key);
                GameManager.Instance.RemoveChunkObserver(pair.Value.Observer);
                RscLog.Event("area", "released the area around " + pair.Key);
            }
        }

        /// <summary>Forgets all areas. The game removes its observers itself when a world closes.</summary>
        public static void Reset() => Leases.Clear();
    }
}
