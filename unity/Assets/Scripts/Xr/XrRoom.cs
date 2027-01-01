#nullable enable

using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// The play space of the headset: its origin, the head's camera and both hands. On the start screen it stands still; in the run <see cref="XrRig"/> moves the
    /// origin. The poses come new right before each picture is drawn, so nothing swims behind the head. No rules.
    /// </summary>
    [DefaultExecutionOrder(-200)] // the poses are there before anything asks for them
    public sealed class XrRoom : MonoBehaviour
    {
        /// <summary>One hand: the fist, and from where and where to it points.</summary>
        public sealed class HandPlace
        {
            internal HandPlace(string name, Transform origin)
            {
                (Grip, Aim) = (new GameObject(name).transform, new GameObject(name + " aim").transform);
                Grip.SetParent(origin, false);
                Aim.SetParent(origin, false);
            }

            /// <summary>The fist, as OpenXR's grip pose.</summary>
            public Transform Grip { get; }

            /// <summary>Its +z is the ray.</summary>
            public Transform Aim { get; }

            /// <summary>The controller is seen.</summary>
            public bool Tracked { get; internal set; }

            /// <summary>The ray.</summary>
            public Ray Ray => new Ray(Aim.position, Aim.forward);
        }

        private static Func<IXrDevices>? _standIn;

        private MeshRenderer _laser = null!;

        /// <summary>Tests and pictures: what stands in for the headset and its controllers; null: the real ones.</summary>
        public static Func<IXrDevices>? StandInDevices
        {
            get => _standIn;
            set => _standIn = value;
        }

        /// <summary>Where the poses and buttons come from.</summary>
        public IXrDevices Devices { get; private set; } = null!;

        /// <summary>The camera between the eyes.</summary>
        public Camera Head { get; private set; } = null!;

        /// <summary>The left hand.</summary>
        public HandPlace Left { get; private set; } = null!;

        /// <summary>The right hand, which points and holds the tool.</summary>
        public HandPlace Right { get; private set; } = null!;

        /// <summary>The first pose of the head has come.</summary>
        public bool Tracked { get; private set; }

        /// <summary>The laser's length, metres.</summary>
        public float LaserM { get; private set; }

        // Domain reload is off: forget a test's devices.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _standIn = null;

        /// <summary>The play space around <paramref name="camera"/>, which becomes the head.</summary>
        public static XrRoom Around(Camera camera)
        {
            var room = new GameObject("Play space").AddComponent<XrRoom>();
            room.Head = camera;
            camera.transform.SetParent(room.transform, false);
            camera.nearClipPlane = 0.05f;
            (room.Left, room.Right) = (new HandPlace("Left hand", room.transform), new HandPlace("Right hand", room.transform));
            room._laser = Part("Laser", room.Right.Aim, Box(), XrLooks.Colour(PictogramView.InkOf(Palette.Token("accent-held"), 0.9), XrBoards.PlayLaserLayer));
            room.Devices = _standIn?.Invoke() ?? new XrDevices();
            InputSystem.onAfterUpdate += room.Follow;
            room.Follow();
            return room;
        }

        /// <summary>The heading of a head in the pure code's axes (<see cref="HeadPose"/>): 0 looks along Unity's +z, and a turn to the left is positive.</summary>
        public static double YawOf(Quaternion head)
        {
            var (ahead, up) = (head * Vector3.forward, head * Vector3.up);
            return HeadPose.Yaw(ahead.x, ahead.y, -ahead.z, up.x, -up.z);
        }

        /// <summary>A part without collider and shadow.</summary>
        internal static MeshRenderer Part(string name, Transform? parent, Mesh? mesh, Material? material)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            (renderer.sharedMaterial, renderer.shadowCastingMode, renderer.receiveShadows) = (material, ShadowCastingMode.Off, false);
            return renderer;
        }

        // A bar of 1 m along +z.
        private static Mesh Box()
        {
            var mesh = new Mesh { name = "Laser" };
            var corners = new Vector3[8];
            for (var i = 0; i < 8; i++)
            {
                corners[i] = new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, i >> 2);
            }
            mesh.vertices = corners;
            mesh.triangles = new[] { 0, 4, 1, 1, 4, 5, 2, 3, 6, 3, 7, 6, 0, 2, 4, 2, 6, 4, 1, 5, 3, 3, 5, 7, 0, 1, 2, 1, 3, 2, 4, 6, 5, 5, 6, 7 };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Takes the newest poses; also right before a picture is drawn.</summary>
        public void Follow()
        {
            if (this == null || Devices == null)
            {
                return;
            }
            if (Devices.Head is { } head)
            {
                Tracked = true;
                Head.transform.localPosition = head.position;
                Head.transform.localRotation = head.rotation;
            }
            Put(Left, Devices.Left);
            Put(Right, Devices.Right);
        }

        private static void Put(HandPlace hand, (Pose Grip, Pose Aim)? now)
        {
            hand.Tracked = now != null;
            if (now is { } pose)
            {
                hand.Grip.localPosition = pose.Grip.position;
                hand.Grip.localRotation = pose.Grip.rotation;
                hand.Aim.localPosition = pose.Aim.position;
                hand.Aim.localRotation = pose.Aim.rotation;
            }
            if (hand.Grip.gameObject.activeSelf != hand.Tracked)
            {
                hand.Grip.gameObject.SetActive(hand.Tracked);
                hand.Aim.gameObject.SetActive(hand.Tracked);
            }
        }

        /// <summary>The ray of the right hand is seen <paramref name="metres"/> far; <paramref name="overDialog"/>: also over an open dialog and the darkness.</summary>
        public void Laser(float metres, bool overDialog)
        {
            LaserM = metres;
            _laser.transform.localScale = new Vector3(0.003f, 0.003f, metres);
            if (_laser.sharedMaterial != null)
            {
                _laser.sharedMaterial.renderQueue = XrLooks.Queue(overDialog ? XrBoards.DialogLaserLayer : XrBoards.PlayLaserLayer);
            }
        }

        private void Update() => Follow();

        private void OnDestroy()
        {
            InputSystem.onAfterUpdate -= Follow;
            Devices?.Dispose();
            if (_laser != null)
            {
                SiteBuilder.DestroyNow(_laser.GetComponent<MeshFilter>().sharedMesh);
                SiteBuilder.DestroyNow(_laser.sharedMaterial);
            }
        }
    }

    /// <summary>The materials that only the headset has, copies of the assets in Resources/Xr. What lies over what: <see cref="XrBoards.ShadeLayer"/> and its neighbours.</summary>
    internal static class XrLooks
    {
        /// <summary>The assets.</summary>
        public const string BoardResource = "Xr/Board", ShadeResource = "Xr/Shade";

        /// <summary>The render queue of a layer: after everything transparent in the scene.</summary>
        public static int Queue(int layer) => (int)RenderQueue.Transparent + layer;

        /// <summary>A copy that shows <paramref name="colour"/> over the scene; the caller destroys it.</summary>
        public static Material? Colour(Color colour, int layer) => Copy(BoardResource, layer, m => m.color = colour);

        /// <summary>A copy in <paramref name="colour"/> that stands in the scene, behind what is in front of it; the caller destroys it.</summary>
        public static Material? InScene(Color colour) => Copy(BoardResource, 0, m =>
        {
            m.color = colour;
            m.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
        });

        /// <summary>A copy that shows <paramref name="picture"/>; the caller destroys it.</summary>
        public static Material? Picture(Texture? picture, int layer) => Copy(BoardResource, layer, m => m.mainTexture = picture);

        /// <summary>A copy of an asset, or null with an error.</summary>
        public static Material? Copy(string resource, int layer, Action<Material>? then = null)
        {
            var asset = Resources.Load<Material>(resource);
            if (asset == null)
            {
                Debug.LogError($"[XR] material Resources/{resource} is missing");
                return null;
            }
            var material = new Material(asset) { renderQueue = Queue(layer) };
            then?.Invoke(material);
            return material;
        }
    }
}
