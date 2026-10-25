using System.Collections.Generic;
using RefinedStorageControl.Core;
using UnityEngine;

namespace RefinedStorageControl.Game.Topology
{
    internal static class ConduitVisuals
    {
        private static readonly Dictionary<Vector3i, Transform> Roots = new Dictionary<Vector3i, Transform>();
        private static readonly HashSet<Vector3i> Dirty = new HashSet<Vector3i>();
        private static float _nextModeQuery;

        public static void Register(Vector3i pos, Transform root)
        {
            if (root == null) return;
            Roots[pos] = root; Changed(pos);
        }
        public static void Changed(Vector3i pos)
        {
            Dirty.Add(pos);
            for (int f = 0; f < 6; f++)
                Dirty.Add(new Vector3i(pos.x + ConduitGraph.Dx[f], pos.y + ConduitGraph.Dy[f], pos.z + ConduitGraph.Dz[f]));
        }
        public static void Remove(Vector3i pos) { Roots.Remove(pos); Changed(pos); }
        public static void Reset() { Roots.Clear(); Dirty.Clear(); _nextModeQuery = 0; }

        public static void Tick()
        {
            var world = GameManager.Instance?.World;
            if (world != null && !ConnectionManager.Instance.IsServer && !ConnectionMode.Ready && Time.realtimeSinceStartup >= _nextModeQuery)
            {
                _nextModeQuery = Time.realtimeSinceStartup + 2;
                ConnectionManager.Instance.SendToServer(NetPackageManager.GetPackage<Net.NetPackageRscModeQuery>());
            }
            if (world == null || Dirty.Count == 0) return;
            foreach (var pos in Dirty)
            {
                if (!Roots.TryGetValue(pos, out var root) || root == null) continue;
                byte faces = ConduitTopology.VisibleFaces(world, pos);
                byte caps = (byte)(world.GetBlock(pos).meta2and1 & 63);
                // Arm names survive FBX. Classify from their world direction,
                // rather than assuming a fixed Blender-to-Unity axis mapping.
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    bool arm = renderer.name.StartsWith("conduit_arm");
                    bool cap = renderer.name.StartsWith("conduit_cap");
                    if (!arm && !cap) continue;
                    var v = renderer.bounds.center - root.position;
                    int f = Mathf.Abs(v.x) > Mathf.Abs(v.y)
                        ? (Mathf.Abs(v.x) > Mathf.Abs(v.z) ? (v.x > 0 ? 0 : 1) : (v.z > 0 ? 4 : 5))
                        : (Mathf.Abs(v.y) > Mathf.Abs(v.z) ? (v.y > 0 ? 2 : 3) : (v.z > 0 ? 4 : 5));
                    renderer.enabled = arm ? (faces & (1 << f)) != 0 : (caps & (1 << f)) != 0;
                }
            }
            Dirty.Clear();
        }
    }
}
