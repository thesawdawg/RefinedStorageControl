using System.Collections.Generic;
using RefinedStorageControl.Game.Providers;
using UnityEngine;

namespace RefinedStorageControl.Game.Blocks
{
    /// <summary>
    /// The drone seen on a dock or Beacon-Pad: parked, taking off, away or landing. Display only (DRONE-D3): it holds no
    /// items and nothing in the game reads it. Added to the dock's pooled model the first time it is shown.
    /// </summary>
    internal sealed class DockCourier : MonoBehaviour
    {
        private const string DronePrefab = "#@modfolder(RefinedStorageControl):Resources/rsc.unity3d?Assets/RSC/Prefabs/rscDockDrone.prefab";
        private const float FlightHeight = 30f, FlightSeconds = 4f, RotorDegreesPerSecond = 1500f;
        private static bool _missing;
        private readonly List<Transform> _rotors = new List<Transform>();
        private Transform _drone;
        private Vector3 _stand;
        private float _height, _target; // 0 = parked, 1 = out of sight

        /// <summary>Shows a drone on a landing deck, or lets it land or take off.</summary>
        /// <param name="root">The block's model, or null when it is not displayed.</param>
        /// <param name="stand">Where a parked drone stands, from the block's centre.</param>
        /// <param name="here">Whether a drone is on the deck.</param>
        /// <param name="visitor">Whether that drone came from another dock, so it is shown arriving.</param>
        /// <param name="animate">False when the model has just appeared and should start in its final state.</param>
        public static void Show(Transform root, Vector3 stand, bool here, bool visitor, bool animate)
        {
            if (root == null || GameManager.IsDedicatedServer)
                return;
            var courier = root.GetComponent<DockCourier>();
            if (courier == null)
            {
                courier = root.gameObject.AddComponent<DockCourier>();
                courier._height = here && !visitor ? 0 : 1;
            }
            courier._stand = stand;
            courier._target = here ? 0 : 1;
            if (!animate)
                courier._height = courier._target;
            // A visitor lands on a pad whose own drone is parked, so it is shown as one arriving.
            else if (visitor && courier._height <= 0)
                courier._height = 1;
            courier.enabled = true;
            courier.Place();
        }

        private void Update()
        {
            _height = Mathf.MoveTowards(_height, _target, Time.deltaTime / FlightSeconds);
            Place();
            foreach (var rotor in _rotors)
                rotor.Rotate(_drone.up, RotorDegreesPerSecond * Time.deltaTime, Space.World);
            if (_height == _target)
                enabled = false; // nothing to do until the next change
        }

        private void Place()
        {
            if (_drone == null && !Build())
                return;
            _drone.gameObject.SetActive(_height < 1);
            // Slow near the pad, fast higher up.
            _drone.localPosition = _stand + Vector3.up * (_height * _height * FlightHeight);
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
            _drone = Instantiate(prefab, transform, false).transform;
            _drone.name = "RscCourier";
            foreach (var part in _drone.GetComponentsInChildren<Transform>(true))
            {
                // The game hides groups of blocks it thinks are covered. Counting a drone high above would stretch the
                // dock's group into a tall box, and a player inside that box would see none of its blocks.
                part.tag = "NoOcclude";
                part.gameObject.layer = gameObject.layer;
                if (part.name.StartsWith("rotor_blade", System.StringComparison.Ordinal))
                    _rotors.Add(part);
            }
            return true;
        }
    }
}
