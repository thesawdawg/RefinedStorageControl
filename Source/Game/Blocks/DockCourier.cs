using RefinedStorageControl.Game.Providers;
using UnityEngine;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>
    /// The drone seen on a dock: parked, taking off, away or landing. Display only (DRONE-D3): it holds no
    /// items and nothing in the game reads it. Added to the dock's pooled model the first time it is shown.
    /// </summary>
    internal sealed class DockCourier : MonoBehaviour
    {
        private const string DronePrefab = "@:Other/Items/Weapons/Ranged/Junk Drone/junkDrone_Prefab.prefab";
        private const float PadHeight = 0.5f, DroneLength = 0.8f, FlightHeight = 30f, FlightSeconds = 4f;
        private static bool _missing;
        private Transform _drone;
        private float _height, _target; // 0 = parked, 1 = out of sight

        /// <summary>Shows the state stored in a dock's block.</summary>
        /// <param name="root">The dock's model, or null when it is not displayed.</param>
        /// <param name="value">The dock's block.</param>
        /// <param name="animate">False when the model has just appeared and should start in its final state.</param>
        public static void Show(Transform root, BlockValue value, bool animate)
        {
            if (root == null || GameManager.IsDedicatedServer)
                return;
            var courier = root.GetComponent<DockCourier>();
            if (courier == null)
                courier = root.gameObject.AddComponent<DockCourier>();
            var look = (DockService.Look)value.meta2;
            courier._target = (look & DockService.Look.CourierAway) != 0 && (look & DockService.Look.Visitor) == 0 ? 1 : 0;
            if (!animate)
                courier._height = courier._target;
            // A visitor lands on a pad whose own drone is parked, so it is shown as one arriving.
            else if ((look & DockService.Look.Visitor) != 0 && courier._height <= 0)
                courier._height = 1;
            courier.enabled = true;
            courier.Place();
        }

        private void Update()
        {
            _height = Mathf.MoveTowards(_height, _target, Time.deltaTime / FlightSeconds);
            Place();
            if (_height == _target)
                enabled = false; // nothing to do until the next change
        }

        private void Place()
        {
            if (_drone == null && !Build())
                return;
            _drone.gameObject.SetActive(_height < 1);
            // Slow near the pad, fast higher up.
            _drone.localPosition = Vector3.up * (PadHeight + _height * _height * FlightHeight);
        }

        private bool Build()
        {
            var prefab = _missing ? null : LoadManager.LoadAsset<GameObject>(DataLoader.ParseDataPathIdentifier(DronePrefab), null, null, false, true).Asset;
            if (prefab == null)
            {
                if (!_missing)
                    RscLog.Warning("the drone model could not be loaded; docks work without it");
                _missing = true;
                return false;
            }
            _drone = new GameObject("RscCourier").transform;
            _drone.SetParent(transform, false);
            var bounds = new Bounds();
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                Copy(filter.transform, filter.sharedMesh, filter.GetComponent<MeshRenderer>(), prefab.transform, ref bounds);
            foreach (var skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Copy(skin.transform, skin.sharedMesh, skin, prefab.transform, ref bounds);
            float size = Mathf.Max(bounds.size.x, bounds.size.z);
            if (size > 0)
            {
                _drone.localScale = Vector3.one * (DroneLength / size);
                foreach (Transform part in _drone)
                    part.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            }
            return true;
        }

        // Copies only what is drawn. The prefab itself carries the game's drone scripts and colliders.
        private void Copy(Transform source, Mesh mesh, Renderer renderer, Transform root, ref Bounds bounds)
        {
            if (mesh == null || renderer == null || !renderer.enabled)
                return;
            // The game hides groups of blocks it thinks are covered. Counting a drone high above would stretch the
            // dock's group into a tall box, and a player inside that box would see none of its blocks.
            var part = new GameObject(source.name) { layer = gameObject.layer, tag = "NoOcclude" };
            part.transform.SetParent(_drone, false);
            part.transform.localPosition = root.InverseTransformPoint(source.position);
            part.transform.localRotation = Quaternion.Inverse(root.rotation) * source.rotation;
            part.transform.localScale = source.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            var min = part.transform.localPosition + part.transform.localRotation * Vector3.Scale(mesh.bounds.min, source.lossyScale);
            var max = part.transform.localPosition + part.transform.localRotation * Vector3.Scale(mesh.bounds.max, source.lossyScale);
            if (bounds.size == Vector3.zero)
                bounds = new Bounds(min, Vector3.zero);
            bounds.Encapsulate(min);
            bounds.Encapsulate(max);
        }
    }
}
