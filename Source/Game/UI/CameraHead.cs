using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>
    /// The model of a surveillance camera: the game's motion sensor in this mod's colours. It is copied from the running
    /// game and painted there, so the mod ships none of the game's files. The game's own sensors share neither the copy nor
    /// the paint. It also turns the camera to where the players aimed it.
    /// </summary>
    internal sealed class CameraHead : MonoBehaviour, IPowerSystemCamera
    {
        private const string SensorModel = "@:Entities/Electrical/motion_sensorPrefab.prefab";
        private static readonly Color Light = new Color(0.62f, 0.25f, 1f);
        private static readonly Dictionary<Vector3i, CameraHead> Shown = new Dictionary<Vector3i, CameraHead>();
        private static Material _lit, _dark;
        private Renderer[] _parts;
        private Renderer[] _hidden = new Renderer[0];
        private AutoTurretYawLerp _yaw;
        private AutoTurretPitchLerp _pitch;
        private TileEntityPowered _entity;
        private Vector3i _pos;
        private bool _placed, _aiming;

        /// <summary>Where its picture is taken from.</summary>
        public Transform Lens { get; private set; }

        /// <summary>Puts the camera on a block's model.</summary>
        /// <param name="root">The block's model, or null when it is not displayed.</param>
        /// <param name="pos">The block's position.</param>
        public static void Show(Transform root, Vector3i pos)
        {
            var head = Dress(root);
            if (head == null)
                return;
            head._entity = null;
            head._pos = pos;
            head._placed = true;
            Shown[pos] = head;
        }

        /// <summary>Gives a block's model the look of a camera, without a place in the world: for the preview and the hand.</summary>
        /// <param name="root">The block's model, or null when it is not displayed.</param>
        /// <returns>The camera, or null if there is nothing to look at.</returns>
        public static CameraHead Dress(Transform root)
        {
            if (root == null || GameManager.IsDedicatedServer)
                return null;
            var head = root.GetComponent<CameraHead>();
            if (head != null)
                return head.Lens != null ? head : null;
            head = root.gameObject.AddComponent<CameraHead>();
            return head.Build() ? head : null;
        }

        /// <summary>Returns a camera whose model is in the displayed part of the world, or null.</summary>
        public static CameraHead At(Vector3i pos) => Shown.TryGetValue(pos, out var head) && head != null && head.Lens != null ? head : null;

        private bool Build()
        {
            var original = DataLoader.LoadAsset<Transform>(SensorModel);
            if (original == null)
            {
                RscLog.Error("the game's motion sensor was not found, so cameras have no model");
                return false;
            }
            var model = Instantiate(original, transform, false);
            model.name = "Camera";
            model.localPosition = Vector3.zero;
            // It would look for targets and light up in the sensor's colours.
            DestroyImmediate(model.GetComponent<MotionSensorController>());
            foreach (var part in model.GetComponentsInChildren<Transform>(true).Where(t => t.name == "turret_cone").ToArray())
                DestroyImmediate(part.gameObject);
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(collider); // the block's own model has one, on the part that the game looks for
            Lens = model.GetComponentsInChildren<Transform>(true).First(t => t.name == "camera");
            _yaw = model.GetComponentInChildren<AutoTurretYawLerp>(true);
            _yaw.BaseRotation = new Vector3(-90, 0, 0);
            _pitch = model.GetComponentInChildren<AutoTurretPitchLerp>(true);
            _parts = model.GetComponentsInChildren<Renderer>(true);
            Wear(false);
            return true;
        }

        /// <summary>Hides the camera from its own picture, or shows it again.</summary>
        public void Hide(bool hidden)
        {
            if (hidden)
                _hidden = _parts.Where(p => p != null && !p.forceRenderingOff).ToArray();
            foreach (var part in _hidden)
                if (part != null)
                    part.forceRenderingOff = hidden;
        }

        // The game can hide a part of the world and show it again without building its blocks anew.
        private void OnEnable()
        {
            if (_placed)
                Shown[_pos] = this;
        }

        private void OnDisable()
        {
            if (Shown.TryGetValue(_pos, out var head) && head == this)
                Shown.Remove(_pos);
        }

        private void Update()
        {
            if (Lens == null || !_placed)
                return;
            // Knows where the camera is aimed. It can come later than the model, and a co-op host can send a new one.
            _entity = GameManager.Instance.World.GetTileEntity(_pos) as TileEntityPowered ?? _entity;
            if (_entity == null)
                return;
            _yaw.Yaw = _entity.CenteredYaw;
            _pitch.Pitch = _entity.CenteredPitch;
            if (_aiming)
            {
                _yaw.UpdateYaw();
                _pitch.UpdatePitch();
            }
            else
            {
                _yaw.SetYaw();
                _pitch.SetPitch();
            }
            Wear(_entity.IsPowered);
        }

        private void Wear(bool powered)
        {
            if (_lit == null || _dark == null)
                Paint(_parts[0].sharedMaterial);
            var paint = powered ? _lit : _dark;
            foreach (var part in _parts)
                if (part.sharedMaterial != paint)
                    part.sharedMaterial = paint;
        }

        private static void Paint(Material sensor)
        {
            var image = Repaint(sensor.mainTexture);
            _lit = new Material(sensor) { mainTexture = image };
            _lit.SetColor("_EmissionColor", Light);
            _dark = new Material(sensor) { mainTexture = image };
            _dark.SetColor("_EmissionColor", Color.black);
        }

        // Turns the rusty white paint into the dark metal of the other storage blocks. Scratches and edges stay visible.
        private static Texture Repaint(Texture original)
        {
            // The game's image cannot be read directly, but the graphics card can copy it.
            var copy = RenderTexture.GetTemporary(original.width, original.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Graphics.Blit(original, copy);
            RenderTexture.active = copy;
            var image = new Texture2D(original.width, original.height, TextureFormat.RGBA32, true) { anisoLevel = 4, name = "RscCamera" };
            image.ReadPixels(new Rect(0, 0, original.width, original.height), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(copy);
            var pixels = image.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (p.b > p.r + 20)
                    continue; // the lens
                float light = (0.3f * p.r + 0.59f * p.g + 0.11f * p.b) / 255f;
                float value = Mathf.Lerp(22, 92, light);
                pixels[i] = new Color32((byte)(value * 0.92f), (byte)value, (byte)(value * 1.12f), p.a);
            }
            image.SetPixels32(pixels);
            image.Apply(true, true);
            return image;
        }

        // What the game's window for aiming asks of a camera. There is no cone and no laser to show.
        public void SetPitch(float pitch) => _entity.CenteredPitch = pitch;
        public void SetYaw(float yaw) => _entity.CenteredYaw = yaw;
        public float GetPitch() => _entity.CenteredPitch;
        public float GetYaw() => _entity.CenteredYaw;
        public Transform GetCameraTransform() => Lens;
        public void SetUserAccessing(int player) => _aiming = player != -1;
        public bool HasCone() => false;
        public void SetConeColor(Color color) { }
        public Color GetOriginalConeColor() => Color.black;
        public void SetConeActive(bool active) { }
        public bool GetConeActive() => false;
        public bool HasLaser() => false;
        public void SetLaserColor(Color color) { }
        public Color GetOriginalLaserColor() => Color.black;
        public void SetLaserActive(bool active) { }
        public bool GetLaserActive() => false;
    }
}
