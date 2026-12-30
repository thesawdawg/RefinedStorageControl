using System.Collections.Generic;
using System.Linq;
using RefinedStorageControl.Config;
using UnityEngine;
using UnityEngine.Rendering;

namespace RefinedStorageControl.Game.UI
{
    /// <summary>The picture of one surveillance camera in this player's game.</summary>
    internal sealed class CameraFeed
    {
        /// <summary>The newest picture, or null before the first one.</summary>
        public RenderTexture Picture;

        /// <summary>When it was taken, in this game's time.</summary>
        public float Taken = float.NegativeInfinity;

        /// <summary>How many were taken, for tests.</summary>
        public int Count;

        /// <summary>The size that the largest monitor on the screen asks for, and until when somebody looks.</summary>
        public Vector2Int Size;
        public float WantedUntil;
    }

    /// <summary>
    /// Takes the pictures of the surveillance cameras. Each picture makes the game draw the world once more, so only one is
    /// taken per frame, only for cameras on a monitor that the player can see, and only a few per second. Every player's
    /// game does this for itself; nothing is sent.
    /// </summary>
    internal static class CameraFeeds
    {
        /// <summary>More cameras than this on the screen share the same number of pictures.</summary>
        private const int FullRate = 3;
        /// <summary>How many cameras keep their last picture.</summary>
        private const int MostKept = 16;
        private const float SecondsWanted = 0.5f;
        private static readonly Dictionary<Vector3i, CameraFeed> Feeds = new Dictionary<Vector3i, CameraFeed>();
        private static CameraLens _lens;
        private static int _frame;
        private static float _next;

        /// <summary>All cameras of which there is or was a picture.</summary>
        public static IEnumerable<KeyValuePair<Vector3i, CameraFeed>> All => Feeds;

        /// <summary>Returns the feed of a camera, which may have no picture yet.</summary>
        public static CameraFeed Get(Vector3i camera)
        {
            if (!Feeds.TryGetValue(camera, out var feed))
                Feeds[camera] = feed = new CameraFeed();
            return feed;
        }

        /// <summary>Asks for new pictures for the next moment.</summary>
        /// <param name="feed">The camera.</param>
        /// <param name="size">Size of the picture in pixels.</param>
        public static void Want(CameraFeed feed, Vector2Int size)
        {
            // Two monitors can show one camera. The larger one decides, and the other shows a part of its picture.
            if (Time.time > feed.WantedUntil || size.x * size.y > feed.Size.x * feed.Size.y)
                feed.Size = size;
            feed.WantedUntil = Time.time + SecondsWanted;
        }

        /// <summary>Takes the next picture if it is time. Any monitor may call it, in every frame.</summary>
        public static void Tick()
        {
            if (_frame == Time.frameCount)
                return;
            _frame = Time.frameCount;
            if (Time.time < _next)
                return;
            float rate = RscSettings.Current.CameraPicturesPerSecond;
            var due = Feeds.Where(f => f.Value.WantedUntil > Time.time && Time.time - f.Value.Taken >= 1 / rate && CameraHead.At(f.Key) != null)
                .OrderBy(f => f.Value.Taken).FirstOrDefault();
            if (due.Value == null)
                return;
            _next = Time.time + 1 / (rate * FullRate);
            Prepare(due.Value);
            if (_lens == null)
                _lens = CameraLens.Create();
            _lens.Take(due.Value, CameraHead.At(due.Key));
        }

        private static void Prepare(CameraFeed feed)
        {
            if (feed.Picture != null && feed.Picture.width == feed.Size.x && feed.Picture.height == feed.Size.y)
                return;
            Release(feed);
            feed.Picture = new RenderTexture(feed.Size.x, feed.Size.y, 24) { name = "RscCamera" };
            foreach (var old in Feeds.Values.Where(f => f.Picture != null && f != feed).OrderByDescending(f => f.Taken).Skip(MostKept - 1).ToList())
                Release(old);
        }

        private static void Release(CameraFeed feed)
        {
            if (feed.Picture == null)
                return;
            ScreenPainter.Forget(feed.Picture);
            feed.Picture.Release();
            Object.Destroy(feed.Picture);
            feed.Picture = null;
        }

        /// <summary>Forgets the current world.</summary>
        public static void Reset()
        {
            foreach (var feed in Feeds.Values)
                Release(feed);
            Feeds.Clear();
            if (_lens != null)
                Object.Destroy(_lens.gameObject);
            _lens = null;
            _next = 0;
        }
    }

    /// <summary>The one camera that takes all pictures. It goes where it is needed and is on for a single frame.</summary>
    internal sealed class CameraLens : MonoBehaviour
    {
        private const int HeldItems = 1 << 10; // the player's own arms, which would float in the air
        private readonly List<OcclusionManager.OcclusionEntry> _revealed = new List<OcclusionManager.OcclusionEntry>();
        private Camera _camera;
        private CameraFeed _feed;
        private CameraHead _head;

        /// <summary>Creates it from the camera that the game uses for its own sensors and turrets.</summary>
        public static CameraLens Create()
        {
            var made = (GameObject)Instantiate(Resources.Load("Prefabs/ElectricityCamera"));
            made.name = "RscCameraLens";
            var effect = made.GetComponent<ImageEffect_TurretView>();
            if (effect != null)
                DestroyImmediate(effect);
            var lens = made.AddComponent<CameraLens>();
            var camera = lens._camera = made.GetComponent<Camera>();
            camera.enabled = false;
            camera.depth = -10; // before the player's own view
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1000;
            camera.fieldOfView = 70;
            camera.cullingMask &= ~HeldItems;
            camera.renderingPath = RenderingPath.DeferredShading;
            camera.clearFlags = CameraClearFlags.Color;
            return lens;
        }

        /// <summary>Takes a picture in this frame.</summary>
        /// <param name="feed">Gets the picture.</param>
        /// <param name="head">The camera whose view it is.</param>
        public void Take(CameraFeed feed, CameraHead head)
        {
            _feed = feed;
            _head = head;
            feed.Taken = Time.time;
            transform.SetPositionAndRotation(head.Lens.position, head.Lens.rotation);
            _camera.targetTexture = feed.Picture;
            _camera.backgroundColor = GameManager.Instance.World.m_WorldEnvironment.GetAmbientColor();
            _camera.enabled = true;
        }

        // The game hides what the player cannot see, such as everything behind the next wall, where the camera may be.
        private void OnPreCull()
        {
            var occlusion = OcclusionManager.Instance;
            if (occlusion != null)
                foreach (var entry in occlusion.usedEntries)
                    if (!entry.isVisible && entry.renderItems != null)
                    {
                        _revealed.Add(entry);
                        Reveal(entry, true);
                    }
            _head.Hide(true); // its own housing would be in the picture
        }

        private void OnPostRender()
        {
            _head.Hide(false);
            foreach (var entry in _revealed)
                Reveal(entry, false);
            _revealed.Clear();
            _camera.enabled = false;
            _feed.Count++;
        }

        // The same as OcclusionManager.SetRenderersEnabled does, but the game's own record stays as it is.
        private static void Reveal(OcclusionManager.OcclusionEntry entry, bool visible)
        {
            for (int i = 0; i < entry.renderItemsUsed; i++)
            {
                var item = entry.renderItems[i];
                if (item.renderer == null)
                    continue;
                if (item.shadowMode != ShadowCastingMode.Off)
                    item.renderer.shadowCastingMode = visible ? item.shadowMode : ShadowCastingMode.ShadowsOnly;
                else
                    item.renderer.forceRenderingOff = !visible;
            }
        }
    }
}
