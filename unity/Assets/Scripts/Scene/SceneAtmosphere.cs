#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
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

        /// <summary>How much more light arrives at the peak of a lightning: just to be felt on the ground, far below a flash.</summary>
        public const float AmbientLift = 0.06f, MirrorLift = 0.18f;

        private static readonly int Strength = Shader.PropertyToID("_Strength"), NearSky = Shader.PropertyToID("_NearSky"), NearId = Shader.PropertyToID("_Near"),
            Flash = Shader.PropertyToID("_Flash"), Towards = Shader.PropertyToID("_Towards"),
            Most = Shader.PropertyToID("_Most");

        private const int StopMs = 15;

        // By weather: runs in the same one share what was painted.
        private static readonly Dictionary<string, Painting> Kept = new Dictionary<string, Painting>();

        private static readonly ConditionalWeakTable<Task<IReadOnlyList<float[]>>, Task<IReadOnlyList<ushort[]>>> Halves =
            new ConditionalWeakTable<Task<IReadOnlyList<float[]>>, Task<IReadOnlyList<ushort[]>>>();

        private readonly List<Object> _made = new List<Object>();
        private Mesh _rims = null!;
        private GroundShadow? _ground; // in the headset
        private Transform? _world;
        private SceneLooks? _looks;
        private readonly Dictionary<string, Texture2D> _skies = new Dictionary<string, Texture2D>();
        private readonly Dictionary<string, Cubemap> _mirrors = new Dictionary<string, Cubemap>();
        private Material? _sky;
        private SphericalHarmonicsL2 _ambient, _nearAmbient;
        private double _outage = -1;
        private Light _sun = null!;
        private Atmosphere? _shown; // whose sky is seen
        private string? _mirrored; // the picture that is mirrored
        private Atmosphere? _far, _near, _after; // of a storm that comes
        private readonly Dictionary<(int Step, int Side), Task<IReadOnlyList<float[]>>> _between = new Dictionary<(int, int), Task<IReadOnlyList<float[]>>>();
        private readonly HashSet<Task> _failed = new HashSet<Task>();
        private bool _prepared; // the light of the near storm is known
        private float _nearShare = 1; // the light of the near storm's sky as a share of the far one's
        private (float Near, float Light) _storm;
        private Camera? _camera;

        /// <summary>The weather that is shown.</summary>
        public Atmosphere Air { get; private set; } = null!;

        /// <summary>The sun.</summary>
        public Light Sun => _sun;

        /// <summary>The sky has its picture.</summary>
        public bool Painted => _shown != null;

        /// <summary>What metal and gloss mirror is there.</summary>
        public bool Mirrors => _mirrored != null && _mirrors.TryGetValue(_mirrored, out var mirror) && mirror.width == SceneQuality.Current.Reflections;

        /// <summary>The skies of a storm that comes are painted too, and what surfaces mirror below its clouds.</summary>
        public bool Ready => _near == null || (_skies.ContainsKey(_near.Name) && _skies.ContainsKey(_after!.Name)
            && (_failed.Count > 0 || Enumerable.Range(1, StormMirror.Steps).All(i => _mirrors.ContainsKey(NameOf(i)))));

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
            SceneCurve.Build(made.transform);
            var light = run.File.Light;
            if (run.Game.StormPhase is { } phase && phase != "passed")
            {
                (made._far, made._near, made._after) = (air, Atmosphere.Storm("near", light), Atmosphere.Storm("passed", light));
            }
            foreach (var other in Kept.Where(k => k.Value.Failed || (k.Key != air.Name && k.Key != made._near?.Name && k.Key != made._after?.Name)).Select(k => k.Key).ToList())
            {
                Kept.Remove(other);
            }
            made.Use(air);
            SceneQuality.Changed += made.Follow;
            return made;
        }

        /// <summary>Shows another weather.</summary>
        public void Use(Atmosphere air)
        {
            Air = air;
            _sun.color = Of(air.Sun);
            _sun.transform.rotation = Quaternion.LookRotation(-SceneView.ToUnity(SceneAxes.Point(air.ToSun)));
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Custom;
            _ambient = Probe(For(air).Ambient.GetAwaiter().GetResult().Probe);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = (float)air.FogFromM;
            RenderSettings.fogEndDistance = (float)air.FogFullM;
            _storm = (0, 0);
            Follow();
            ShowSky(false); // at once, if it is there
            ShowMirror(false);
            Lighten();
        }

        /// <summary>
        /// A storm (T-450) between the far one's look (<paramref name="near"/> 0) and the near one's (1), with lightning of the brightness <paramref name="light"/>
        /// in the clouds at <paramref name="towards"/>, a unit vector in the pool's axes. Before <see cref="Ready"/> it stays far.
        /// </summary>
        public void Darken(double near, double light, Point3 towards)
        {
            if (_near == null || Air == _after)
            {
                return;
            }
            var now = (Ready ? (float)near : 0, (float)light);
            if (now == _storm)
            {
                return;
            }
            if (!_prepared && Ready)
            {
                _prepared = true;
                static double Grey(Point3 up) => 0.2126 * up.X + 0.7152 * up.Y + 0.0722 * up.Z;
                var (probe, up) = For(_near).Ambient.GetAwaiter().GetResult();
                _nearAmbient = Probe(probe);
                _nearShare = (float)(Grey(up) / Grey(For(Air).Ambient.GetAwaiter().GetResult().Up));
            }
            _storm = now;
            if (_sky != null)
            {
                _sky.SetVector(Towards, SceneView.ToUnity(SceneAxes.Point(towards)));
            }
            Lighten();
        }

        /// <summary>The storm has passed: the clearing sky, at once.</summary>
        public void Clear()
        {
            if (_after != null)
            {
                Use(_after);
            }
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
            camera.backgroundColor = RenderSettings.fogColor;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = Headset.ColourCurve;
            Shader.SetGlobalFloat(ToneMapped, Headset.ColourCurve ? 1 : 0);
        }

        /// <summary>Waits for the pictures of the sky and shows them; the game waits in <see cref="Update"/>.</summary>
        public void Finish()
        {
            foreach (var air in Awaited)
            {
                TakeSky(air, true);
            }
            foreach (var (name, task) in Reflected)
            {
                TakeMirror(name, task, true);
            }
            ShowSky(true);
            ShowMirror(true);
            Lighten();
        }

        private IEnumerable<Atmosphere> Awaited => new[] { Air, _near, _after }.OfType<Atmosphere>();

        private static string NameOf(int step) => $"storm {step}";

        // What surfaces mirror now and later: this weather, and for a storm the steps of its way over the site and the clearing sky.
        private IEnumerable<(string Name, Task<IReadOnlyList<ushort[]>> Task)> Reflected
        {
            get
            {
                var side = SceneQuality.Current.Reflections;
                yield return (Air.Name, Packed(For(Air).Mirrored(side)));
                if (_near == null || Air == _after)
                {
                    yield break;
                }
                yield return (_after!.Name, Packed(For(_after).Mirrored(side)));
                for (var step = 1; step <= StormMirror.Steps; step++)
                {
                    if (!_between.TryGetValue((step, side), out var task))
                    {
                        var (far, near, share) = (For(_far!).Mirrored(side), For(_near).Mirrored(side), (double)step / StormMirror.Steps);
                        task = _between[(step, side)] = Task.Run(async () => SkyMirror.Between(await far, await near, share));
                    }
                    yield return (NameOf(step), Packed(task));
                }
            }
        }

        // Half floats, as the graphics card takes them, made on a thread too (T-462): up to half a million numbers each would stop the picture.
        private static Task<IReadOnlyList<ushort[]>> Packed(Task<IReadOnlyList<float[]>> levels) => Halves.GetValue(levels, task =>
            Task.Run<IReadOnlyList<ushort[]>>(async () => (await task).Select(level => System.Array.ConvertAll(level, Mathf.FloatToHalf)).ToList()));

        /// <summary>The share of the daylight that is left: 1, less after an outage.</summary>
        public float Share => Dark ? (float)OutageLight.At(_outage) : 1;

        private static Painting For(Atmosphere air)
        {
            if (!Kept.TryGetValue(air.Name, out var painting))
            {
                painting = Kept[air.Name] = new Painting(air);
            }
            return painting;
        }

        // The result of a thread, or null while it is not there or if it failed.
        private T? Take<T>(Task<T> task, bool wait, string what)
            where T : class
        {
            if ((!wait && !task.IsCompleted) || _failed.Contains(task))
            {
                return null;
            }
            try
            {
                return task.GetAwaiter().GetResult();
            }
            catch (System.Exception error)
            {
                _failed.Add(task);
                Debug.LogError($"[Scene] {what} failed: {error.Message}");
                return null;
            }
        }

        // The sky of a weather on the graphics card; true if this took a picture there now.
        private bool TakeSky(Atmosphere air, bool wait)
        {
            if (_skies.ContainsKey(air.Name) || Take(For(air).Sky, wait, "the picture of the sky") is not { } pixels)
            {
                return false;
            }
            var panorama = new Texture2D(SkyPicture.Width, SkyPicture.Height, TextureFormat.RGBA32, false)
            {
                name = $"Sky {air.Name}",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
            };
            panorama.SetPixelData(pixels, 0);
            panorama.Apply(false, true);
            _made.Add(panorama);
            _skies[air.Name] = panorama;
            if (air == _near && _sky != null)
            {
                _sky.SetTexture(NearSky, panorama);
            }
            return true;
        }

        private void ShowSky(bool wait)
        {
            TakeSky(Air, wait);
            if (_shown == Air || !_skies.TryGetValue(Air.Name, out var panorama))
            {
                return;
            }
            if (_sky == null)
            {
                var asset = Resources.Load<Material>(SkyResource);
                if (asset == null)
                {
                    Debug.LogError($"[Scene] material Resources/{SkyResource} is missing: the sky stays plain");
                    _shown = Air;
                    return;
                }
                _sky = new Material(asset) { name = "Sky" };
                _sky.SetFloat(Most, (float)StormShow.CloudLight);
                _made.Add(_sky);
                if (_near != null && _skies.TryGetValue(_near.Name, out var near))
                {
                    _sky.SetTexture(NearSky, near);
                }
            }
            _shown = Air;
            _sky.mainTexture = panorama;
            RenderSettings.skybox = _sky;
            Lighten();
            if (_camera != null)
            {
                Show(_camera);
            }
        }

        // What surfaces mirror, on the graphics card.
        private bool TakeMirror(string name, Task<IReadOnlyList<ushort[]>> task, bool wait)
        {
            var side = SceneQuality.Current.Reflections;
            if ((_mirrors.TryGetValue(name, out var there) && there.width == side)
                || Take(task, wait, "what surfaces mirror") is not { } levels)
            {
                return false;
            }
            if (there != null)
            {
                _made.Remove(there);
                SiteBuilder.DestroyNow(there);
            }
            var mirror = new Cubemap(side, TextureFormat.RGBAHalf, true) { name = $"Mirrored sky {name}", filterMode = FilterMode.Trilinear };
            for (var level = 0; level < levels.Count; level++)
            {
                var pixels = levels[level];
                for (var face = 0; face < 6; face++)
                {
                    mirror.SetPixelData(pixels, level, (CubemapFace)face, face * pixels.Length / 6);
                }
            }
            mirror.Apply(false, true);
            _made.Add(mirror);
            _mirrors[name] = mirror;
            if (_mirrored == name)
            {
                _mirrored = null; // it is another picture now
            }
            return true;
        }

        private void ShowMirror(bool wait)
        {
            var name = Air.Name;
            TakeMirror(name, Packed(For(Air).Mirrored(SceneQuality.Current.Reflections)), wait);
            if (StormMirror.Of(_storm.Near, _nearShare).Step is > 0 and var step && _mirrors.ContainsKey(NameOf(step)))
            {
                name = NameOf(step);
            }
            if (_mirrored != name && _mirrors.TryGetValue(name, out var mirror))
            {
                _mirrored = name;
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = mirror;
            }
        }

        // All the light of the sky and the sun, less after an outage. Lamps, fire and signs keep theirs.
        // A lightning changes only the clouds and, hardly to be seen, the light of the sky.
        private void Lighten()
        {
            var share = Share;
            var (near, light) = _storm;
            float Between(double far, double close) => Mathf.Lerp((float)far, (float)close, near);
            var there = near > 0 ? _near! : Air;
            _sun.color = Color.Lerp(Of(Air.Sun).linear, Of(there.Sun).linear, near).gamma;
            _sun.intensity = Between(Air.SunStrength, there.SunStrength) * share;
            if (_ground != null)
            {
                _ground.Strength = Between(Air.SunStrength, there.SunStrength) / Air.SunStrength;
            }
            RenderSettings.ambientProbe = (near > 0 ? _ambient * (1 - near) + _nearAmbient * near : _ambient) * (share * (1 + AmbientLift * light));
            ShowMirror(false);
            RenderSettings.reflectionIntensity = Mathf.Min(share * (float)StormMirror.Of(near, _nearShare).Strength * (1 + MirrorLift * light), 1);
            RenderSettings.fogStartDistance = Between(Air.FogFromM, there.FogFromM);
            RenderSettings.fogEndDistance = Between(Air.FogFullM, there.FogFullM);
            RenderSettings.fogColor = Behind(Air.Haze, there.Haze, near, share); // with the sky, so that the horizon stays closed
            if (_sky != null)
            {
                _sky.SetFloat(Strength, share);
                _sky.SetFloat(NearId, near);
                _sky.SetFloat(Flash, light);
            }
            if (_camera != null)
            {
                _camera.backgroundColor = RenderSettings.fogColor;
            }
        }

        private void Update()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            ShowSky(false);
            ShowMirror(false);
            var waits = (_shown != Air && !_failed.Contains(For(Air).Sky)) || (!Mirrors && !_failed.Contains(Packed(For(Air).Mirrored(SceneQuality.Current.Reflections))));
            var took = false; // the pictures of a storm that comes: one a frame
            foreach (var air in Awaited)
            {
                took = took || TakeSky(air, false);
                waits |= !_failed.Contains(For(air).Sky) && !_skies.ContainsKey(air.Name);
            }
            foreach (var (name, task) in Reflected)
            {
                took = took || TakeMirror(name, task, false);
                waits |= !_failed.Contains(task) && !(_mirrors.TryGetValue(name, out var there) && there.width == SceneQuality.Current.Reflections);
            }
            waits |= took;
            Stopped("pictures of the sky", clock);
            var changing = Dark && _outage < OutageLight.Seconds;
            if (changing)
            {
                _outage += Time.deltaTime;
                Lighten();
            }
            enabled = changing || waits;
        }

        /// <summary>A line in the log if this work held the picture up (T-462): what the benchmark's single stops are.</summary>
        internal static void Stopped(string what, System.Diagnostics.Stopwatch clock)
        {
            if (clock.ElapsedMilliseconds >= StopMs)
            {
                Debug.Log($"[Scene] {what}: {clock.ElapsedMilliseconds} ms");
            }
        }

        /// <summary>Everything below <paramref name="world"/> is there: in the headset the sun draws its shadows on the ground once (<see cref="GroundShadow"/>).</summary>
        internal void Cast(Transform world, SceneLooks looks)
        {
            (_world, _looks) = (world, looks);
            Ground();
        }

        private void Ground()
        {
            var on = _world != null && Headset.Is && SceneQuality.Current.Shadows && Air.Shadows && XrHeadset.GroundShadow(DesktopSettings.Current.Quality);
            if (!on && _ground != null)
            {
                SiteBuilder.DestroyNow(_ground.gameObject);
                _ground = null;
            }
            else if (on && _ground == null)
            {
                _ground = GroundShadow.Of(_world!, _sun.transform, _looks!, transform);
                Lighten();
            }
        }

        private void Follow()
        {
            if (_sun != null)
            {
                Ground();
                _sun.shadows = SceneQuality.Current.Shadows && Air.Shadows && (!Headset.Is || XrHeadset.LiveShadows(DesktopSettings.Current.Quality)) ? LightShadows.Soft : LightShadows.None;
                foreach (var air in Awaited)
                {
                    _ = For(air);
                }
                foreach (var _ in Reflected) // begins to paint
                {
                }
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

        /// <summary>
        /// The dark rims where the equipment stands now (T-441): after an effect, so that a barrier leaves none where it stood before.
        /// </summary>
        internal void Shade(SceneRun run)
        {
            var rims = ContactRim.Mesh(run.Shaded());
            _rims.Clear();
            _rims.SetVertices(rims.Points.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList());
            _rims.SetNormals(rims.Normals.Select(p => new Vector3(p.X, p.Y, p.Z)).ToList());
            _rims.SetUVs(0, rims.Uvs.Select(uv => new Vector2(uv.X, uv.Y)).ToList());
            _rims.SetTriangles(rims.Triangles, 0);
            _rims.RecalculateBounds();
        }

        private void Rims(SceneRun run, SceneLooks looks)
        {
            var mesh = _rims = new Mesh { name = "Contact shade" };
            Shade(run);
            _made.Add(mesh);
            var fade = new Texture2D(1, ContactRim.Rows, TextureFormat.RGBA32, false) { name = "Contact shade", wrapMode = TextureWrapMode.Clamp };
            fade.SetPixels32(Enumerable.Range(0, ContactRim.Rows).Select(row => new Color32(0, 0, 0, (byte)(255 * ContactRim.Pixel(row)))).ToArray());
            fade.Apply(false, true);
            _made.Add(fade);
            var renderer = SceneView.Renderer("Contact shade", transform, mesh);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = looks.Shade("Contact shade", fade);
        }

        // Unity's probe: the even part first, then y, z and x of its own axes. Its values are linear.
        private static SphericalHarmonicsL2 Probe((Point3 Even, Point3 X, Point3 Y, Point3 Z) painted)
        {
            var (even, x, y, z) = painted;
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

        // The light that is shown as a colour, or as something between two; Unity makes these settings linear again.
        private static Color Behind(Point3 far, Point3 near, float t, float share)
        {
            static Color Light(Point3 seen)
            {
                var linear = Of(seen).linear;
                return Of(ToneMap.Light(new Point3(linear.r, linear.g, linear.b)));
            }
            return (Color.Lerp(Light(far), Light(near), t) * share).gamma;
        }

        // What threads paint of one weather; each takes about half a second.
        private sealed class Painting
        {
            private readonly SkyPicture _picture;
            private (int Side, Task<IReadOnlyList<float[]>> Task)? _mirror;

            public Painting(Atmosphere air)
            {
                var picture = _picture = new SkyPicture(air);
                Ambient = Task.Run(() => (picture.AmbientProbe(), picture.Ambient(new Point3(0, 1, 0))));
                Sky = Task.Run(() => picture.Paint());
            }

            /// <summary>The light of this sky, and what of it falls on level ground.</summary>
            public Task<((Point3 Even, Point3 X, Point3 Y, Point3 Z) Probe, Point3 Up)> Ambient { get; }

            public Task<byte[]> Sky { get; }

            public bool Failed => Sky.IsFaulted || Ambient.IsFaulted || (_mirror?.Task.IsFaulted ?? false);

            public Task<IReadOnlyList<float[]>> Mirrored(int side)
            {
                if (_mirror is not { } mirror || mirror.Side != side)
                {
                    var picture = _picture;
                    _mirror = mirror = (side, Task.Run(() => SkyMirror.Paint(picture, side)));
                }
                return mirror.Task;
            }
        }
    }
}
