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

        private static readonly int Strength = Shader.PropertyToID("_Strength");
        private static (string Name, int Side, Task<IReadOnlyList<float[]>> Task)? _mirroring;

        private readonly List<Object> _made = new List<Object>();
        private Material? _sky;
        private Texture2D? _panorama;
        private Cubemap? _mirror;
        private SkyPicture _picture = null!;
        private SphericalHarmonicsL2 _ambient;
        private double _outage = -1;
        private Light _sun = null!;
        private Atmosphere? _shown; // whose sky is seen
        private Task? _mirrored; // the pictures in _mirror
        private Camera? _camera;

        /// <summary>The weather that is shown.</summary>
        public Atmosphere Air { get; private set; } = null!;

        /// <summary>The sun.</summary>
        public Light Sun => _sun;

        /// <summary>The sky has its picture.</summary>
        public bool Painted => _panorama != null;

        /// <summary>What metal and gloss mirror is there.</summary>
        public bool Mirrors => _mirror != null && _mirror.width == SceneQuality.Current.Reflections;

        /// <summary>The section is dark after an outage.</summary>
        public bool Dark => _outage >= 0;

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
            return made;
        }

        /// <summary>Shows another weather.</summary>
        public void Use(Atmosphere air)
        {
            Air = air;
            var picture = _picture = new SkyPicture(air);
            _sun.color = Of(air.Sun);
            _sun.transform.rotation = Quaternion.LookRotation(-SceneView.ToUnity(SceneAxes.Point(air.ToSun)));
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Custom;
            _ambient = Probe(picture);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = (float)air.HazeFromM;
            RenderSettings.fogEndDistance = (float)air.HazeFullM;
            if (_painting is not { } painting || painting.Name != air.Name || painting.Task.IsFaulted)
            {
                _painting = (air.Name, Task.Run(() => picture.Paint()));
            }
            Follow();
            Lighten();
        }

        /// <summary>Darkens the section after an outage, once and slowly (<see cref="OutageLight"/>).</summary>
        public void Outage()
        {
            if (!Dark)
            {
                _outage = 0;
                enabled = true;
            }
        }

        /// <summary>Lets a camera see it: the sky, or the haze until that is painted, and the tone mapping.</summary>
        public void Show(Camera camera)
        {
            _camera = camera;
            camera.clearFlags = Painted ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = Behind(Air.Haze, Share);
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Shader.SetGlobalFloat(ToneMapped, 1);
        }

        /// <summary>Waits for the pictures of the sky and shows them; the game waits in <see cref="Update"/>.</summary>
        public void Finish()
        {
            ShowSky();
            ShowMirror();
        }

        /// <summary>The share of the daylight that is left: 1, less after an outage.</summary>
        public float Share => Dark ? (float)OutageLight.At(_outage) : 1;

        private void ShowSky()
        {
            if (_shown == Air)
            {
                return;
            }
            _shown = Air;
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
            Lighten();
            if (_camera != null)
            {
                Show(_camera);
            }
        }

        // Paints what surfaces mirror, unless a run in the same weather and quality did.
        private void Mirror()
        {
            var side = SceneQuality.Current.Reflections;
            if (_mirroring is not { } mirroring || mirroring.Name != Air.Name || mirroring.Side != side || mirroring.Task.IsFaulted)
            {
                var picture = _picture;
                _mirroring = (Air.Name, side, Task.Run(() => SkyMirror.Paint(picture, side)));
            }
        }

        private void ShowMirror()
        {
            var (_, side, task) = _mirroring!.Value;
            if (_mirrored == task)
            {
                return;
            }
            _mirrored = task;
            IReadOnlyList<float[]> levels;
            try
            {
                levels = task.GetAwaiter().GetResult();
            }
            catch (System.Exception error)
            {
                Debug.LogError($"[Scene] what surfaces mirror failed: {error.Message}");
                return;
            }
            if (_mirror == null || _mirror.width != side)
            {
                if (_mirror != null)
                {
                    _made.Remove(_mirror);
                    SiteBuilder.DestroyNow(_mirror);
                }
                _mirror = new Cubemap(side, TextureFormat.RGBAHalf, true) { name = "Mirrored sky", filterMode = FilterMode.Trilinear };
                _made.Add(_mirror);
            }
            for (var level = 0; level < levels.Count; level++)
            {
                var pixels = System.Array.ConvertAll(levels[level], Mathf.FloatToHalf);
                for (var face = 0; face < 6; face++)
                {
                    _mirror.SetPixelData(pixels, level, (CubemapFace)face, face * pixels.Length / 6);
                }
            }
            _mirror.Apply(false, false);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = _mirror;
        }

        // All the light of the sky and the sun, less after an outage. Lamps, fire and signs keep theirs.
        private void Lighten()
        {
            var share = Share;
            _sun.intensity = (float)Air.SunStrength * share;
            RenderSettings.ambientProbe = _ambient * share;
            RenderSettings.reflectionIntensity = share;
            RenderSettings.fogColor = Behind(Air.Haze, share); // with the sky, so that the horizon stays closed
            if (_sky != null)
            {
                _sky.SetFloat(Strength, share);
            }
            if (_camera != null)
            {
                _camera.backgroundColor = RenderSettings.fogColor;
            }
        }

        private void Update()
        {
            if (_painting!.Value.Task.IsCompleted)
            {
                ShowSky();
            }
            if (_mirroring!.Value.Task.IsCompleted)
            {
                ShowMirror();
            }
            var changing = Dark && _outage < OutageLight.Seconds;
            if (changing)
            {
                _outage += Time.deltaTime;
                Lighten();
            }
            enabled = changing || _shown != Air || _mirrored != _mirroring.Value.Task;
        }

        private void Follow()
        {
            if (_sun != null)
            {
                _sun.shadows = SceneQuality.Current.Shadows && Air.Shadows ? LightShadows.Soft : LightShadows.None;
                Mirror();
                enabled = true; // Update waits for the pictures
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
            const int columns = ContactRim.Columns, rows = ContactRim.Rows;
            var fade = new Texture2D(columns, rows, TextureFormat.RGBA32, false) { name = "Contact shade", wrapMode = TextureWrapMode.Clamp };
            fade.SetPixels32(Enumerable.Range(0, columns * rows)
                .Select(i => new Color32(0, 0, 0, (byte)(255 * ToneMap.Opacity(ContactRim.Pixel(i % columns, i / columns), 0, SceneSurfaces.GravelSeen)))).ToArray());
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
        private static Color Behind(Point3 seen, float share)
        {
            var linear = Of(seen).linear;
            var light = ToneMap.Light(new Point3(linear.r, linear.g, linear.b));
            return (Of(light) * share).gamma;
        }
    }
}
