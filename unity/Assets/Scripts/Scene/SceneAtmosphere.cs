#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HvGame.Game
{
    /// <summary>
    /// The sky, sun, ambient light and haze of a run on the scene data (T-421), and the soft rims at the foot of equipment. <see cref="Use"/> shows
    /// another <see cref="Atmosphere"/> at any time. The camera maps the tones (<see cref="ToneMap"/>); version 2 has none of this
    /// (<see cref="SceneLighting"/>).
    /// </summary>
    public sealed class SceneAtmosphere : MonoBehaviour
    {
        /// <summary>The asset of the sky.</summary>
        public const string SkyResource = "Scene/Sky";

        private static readonly int ToneMapped = Shader.PropertyToID("_HvToneMapped");

        // Painting takes a thread half a second; runs in the same weather share the picture.
        private static (string Name, Task<byte[]> Task)? _painting;

        private readonly List<Object> _made = new List<Object>();
        private Material? _sky;
        private Texture2D? _panorama;
        private Light _sun = null!;
        private Camera? _camera;

        /// <summary>The weather that is shown.</summary>
        public Atmosphere Air { get; private set; } = null!;

        /// <summary>The sun.</summary>
        public Light Sun => _sun;

        /// <summary>The sky has its picture.</summary>
        public bool Painted => _panorama != null;

        /// <summary>The atmosphere of a run under a new object "Atmosphere".</summary>
        public static SceneAtmosphere Build(Atmosphere air, SceneRun run, SceneLooks looks, Transform parent)
        {
            var made = SceneView.Holder("Atmosphere", parent).gameObject.AddComponent<SceneAtmosphere>();
            made._sun = new GameObject("Sun").AddComponent<Light>();
            made._sun.transform.SetParent(made.transform, false);
            made._sun.type = LightType.Directional;
            made._sun.shadowStrength = 1;
            made.Rims(run, looks);
            made.Use(air);
            SceneQuality.Changed += made.Follow;
            made.Follow();
            return made;
        }

        /// <summary>Shows another weather.</summary>
        public void Use(Atmosphere air)
        {
            Air = air;
            var picture = new SkyPicture(air);
            _sun.color = Of(air.Sun);
            _sun.intensity = (float)air.SunStrength;
            _sun.transform.rotation = Quaternion.LookRotation(-SceneView.ToUnity(SceneAxes.Point(air.ToSun)));
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = Probe(picture);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Behind(air.Haze);
            RenderSettings.fogStartDistance = (float)air.HazeFromM;
            RenderSettings.fogEndDistance = (float)air.HazeFullM;
            if (_painting is not { } painting || painting.Name != air.Name || painting.Task.IsFaulted)
            {
                _painting = (air.Name, Task.Run(() => picture.Paint()));
            }
            enabled = true; // Update waits for it
        }

        /// <summary>Lets a camera see it: the sky, or the haze until that is painted, and the tone mapping.</summary>
        public void Show(Camera camera)
        {
            _camera = camera;
            camera.clearFlags = Painted ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = Behind(Air.Haze);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Shader.SetGlobalFloat(ToneMapped, 1);
        }

        /// <summary>Waits for the sky's picture and shows it; the game waits in <see cref="Update"/>.</summary>
        public void Finish()
        {
            if (!enabled)
            {
                return;
            }
            enabled = false;
            byte[] pixels;
            try
            {
                pixels = _painting!.Value.Task.GetAwaiter().GetResult();
            }
            catch (System.Exception error)
            {
                Debug.LogError($"[Scene] the picture of the sky failed: {error.Message}");
                return;
            }
            if (_sky == null)
            {
                var asset = Resources.Load<Material>(SkyResource);
                if (asset == null)
                {
                    Debug.LogError($"[Scene] material Resources/{SkyResource} is missing: the sky stays plain");
                    return;
                }
                _sky = new Material(asset) { name = "Sky" };
                _made.Add(_sky);
            }
            if (_panorama == null)
            {
                _panorama = new Texture2D(SkyPicture.Width, SkyPicture.Height, TextureFormat.RGBA32, false)
                {
                    name = "Sky",
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                };
                _made.Add(_panorama);
            }
            _panorama.SetPixelData(pixels, 0);
            _panorama.Apply(false, false);
            _sky.mainTexture = _panorama;
            RenderSettings.skybox = _sky;
            if (_camera != null)
            {
                Show(_camera);
            }
        }

        private void Update()
        {
            if (_painting == null || _painting.Value.Task.IsCompleted)
            {
                Finish();
            }
        }

        private void Follow()
        {
            if (_sun != null)
            {
                _sun.shadows = SceneQuality.Current.Shadows ? LightShadows.Soft : LightShadows.None;
            }
        }

        private void OnDestroy()
        {
            SceneQuality.Changed -= Follow;
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }

        private void Rims(SceneRun run, SceneLooks looks)
        {
            var rims = ContactRim.Mesh(run.Site.Obstacles().Values.Concat(run.Stations.SelectMany(s => s.Obstacles().Values)));
            var mesh = new Mesh { name = "Contact shade" };
            mesh.SetVertices(rims.Points.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList());
            mesh.SetNormals(rims.Normals.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList());
            mesh.SetUVs(0, rims.Uvs.Select(uv => new Vector2(uv.X, uv.Y)).ToList());
            mesh.SetTriangles(rims.Triangles, 0);
            mesh.RecalculateBounds();
            _made.Add(mesh);
            const int steps = 64;
            var fade = new Texture2D(1, steps, TextureFormat.RGBA32, false) { name = "Contact shade", wrapMode = TextureWrapMode.Clamp };
            fade.SetPixels32(Enumerable.Range(0, steps)
                .Select(i => new Color32(0, 0, 0, (byte)(255 * ContactRim.Dark((i + 0.5) / steps * ContactRim.ReachM)))).ToArray());
            fade.Apply(false, true);
            _made.Add(fade);
            var renderer = SceneView.Renderer("Contact shade", transform, mesh);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = looks.Shade("Contact shade", fade);
        }

        // Unity's probe: the even part first, then y, z and x of its own axes. Its values are linear.
        private static SphericalHarmonicsL2 Probe(SkyPicture picture)
        {
            var (even, x, y, z) = picture.AmbientProbe();
            var probe = new SphericalHarmonicsL2();
            void Set(int coefficient, Point3 value, float sign)
            {
                probe[0, coefficient] = sign * (float)value.X;
                probe[1, coefficient] = sign * (float)value.Y;
                probe[2, coefficient] = sign * (float)value.Z;
            }
            Set(0, even, 1);
            Set(1, y, 1);
            Set(2, z, -1); // the pool's z is Unity's -z
            Set(3, x, 1);
            return probe;
        }

        private static Color Of(Point3 colour) => new Color((float)colour.X, (float)colour.Y, (float)colour.Z);

        // The light that is shown as a colour; Unity makes these settings linear again.
        private static Color Behind(Point3 seen)
        {
            var linear = Of(seen).linear;
            var light = ToneMap.Light(new Point3(linear.r, linear.g, linear.b));
            return Of(light).gamma;
        }
    }
}
