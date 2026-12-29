#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Draws the <see cref="Volcano"/> on the horizon (T-452): one picture on a round screen, behind the towers, without light, shadow, collider or aim.
    /// A thread paints it; it then comes out of the haze within a second. While it erupts (T-457) its lava glows, a column of ash stands behind it, and now
    /// and then a small fountain of lava plays: slowly, never as a flash, and without the fountain with "Reduce flashing".
    /// </summary>
    public sealed class VolcanoView : MonoBehaviour
    {
        private const int Pieces = 24; // of the round screen
        private const int BehindAll = 400; // of what is see-through: just after the sky
        private const int BehindFountain = 11, BehindColumn = 12; // more than the cone, whose front rim hides their feet
        private const int DropsPerFountainDrop = 100; // of the graphics quality's rain
        private const double ClockS = 3600;
        private const float FadeSeconds = 1;

        private static readonly int GoneId = Shader.PropertyToID("_Gone"), StrengthId = Shader.PropertyToID("_Strength"),
            ClockId = Shader.PropertyToID("_Clock"), GlowId = Shader.PropertyToID("_Glow"), BurstId = Shader.PropertyToID("_Burst"), ThickId = Shader.PropertyToID("_Thick"),
            HeatId = Shader.PropertyToID("_Heat"), PatchesId = Shader.PropertyToID("_Patches"),
            SizeId = Shader.PropertyToID("_Size"), SeenId = Shader.PropertyToID("_Seen");

        // Runs in the same weather share the picture.
        private static (string Name, Task<(byte[] Picture, byte[]? Heat)> Task)? _painting;

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private Atmosphere _air = null!;
        private SceneAtmosphere _sky = null!;
        private Material? _material, _column, _fountain;
        private MeshRenderer _cone = null!;
        private MeshRenderer? _drops;
        private double _clock;
        private float _seen, _light = 1;
        private double _gone;

        /// <summary>The weather it is painted for.</summary>
        internal Atmosphere Air => _air;

        /// <summary>The fountain of lava plays.</summary>
        public bool Plays => _drops != null && _drops.enabled;

        /// <summary>It has its picture.</summary>
        public bool Painted { get; private set; }

        /// <summary>Its screen with its picture and, in an eruption, how hot each place is; null until it is painted.</summary>
        internal (Mesh Screen, Texture Picture, Texture? Heat)? Seen { get; private set; }

        /// <summary>The volcano painted for the weather <paramref name="air"/>, in the light of <paramref name="sky"/>.</summary>
        internal static VolcanoView Build(SceneAtmosphere sky, Atmosphere air, SceneLooks looks, Transform parent)
        {
            var view = SceneView.Holder("Volcano", parent).gameObject.AddComponent<VolcanoView>();
            (view._air, view._gone) = (air, air.VolcanoGone);
            view._sky = sky;
            view._cone = view.Draw("Cone", Screen(-Volcano.HalfM, Volcano.HalfM, 0, Volcano.TopM,
                (x, y) => new Vector2((float)((x / Volcano.HalfM + 1) / 2), (float)(y / Volcano.TopM))));
            view._cone.enabled = false;
            view._material = looks.Own("Volcano", SceneLooks.VolcanoResource);
            view._cone.sharedMaterial = view._material;
            if (view._material != null)
            {
                view._material.renderQueue -= BehindAll;
            }
            if (air.Plume is { } plume)
            {
                view.Erupt(plume, looks);
            }
            if (_painting is not { } painting || painting.Name != air.Name || painting.Task.IsFaulted)
            {
                _painting = (air.Name, Task.Run(() => Pictures(air)));
            }
            return view;
        }

        /// <summary>Waits for the picture and shows it at once; the game waits in <see cref="Update"/>.</summary>
        public void Finish()
        {
            Paint();
            _seen = 1;
            Show();
        }

        /// <summary>The time of the eruption, seconds.</summary>
        internal double Clock
        {
            get => _clock;
            set
            {
                _clock = value;
                Show();
            }
        }

        /// <summary>A storm before it (T-450): the share that its clouds hide, and the light on it as a share of what it is painted with.</summary>
        internal void Weather(double gone, double light) => (_gone, _light) = (gone, (float)light);

        private void Update()
        {
            if (!Painted)
            {
                if (!_painting!.Value.Task.IsCompleted)
                {
                    return;
                }
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Paint();
                SceneAtmosphere.Stopped("picture of the volcano", clock);
            }
            _seen = Mathf.MoveTowards(_seen, 1, Time.deltaTime / FadeSeconds);
            Clock += SceneView.PlaySeconds; // the picture comes also in a pause
        }

        // The column and the fountain stand on the cone's round screen.
        private void Erupt(VolcanoPlume plume, SceneLooks looks)
        {
            _column = looks.Own("Column of ash", SceneLooks.EruptionResource);
            _fountain = looks.Own("Fountain of lava", SceneLooks.EruptionResource);
            var column = Draw("Column", Screen(-12 - plume.WideM / 2, plume.DriftM + 1.4 * plume.WideM, Volcano.RimM - 6, Volcano.RimM + 1.15 * plume.HighM,
                (x, y) => new Vector2((float)x, (float)(y - Volcano.RimM)))); // its corners say where they are, metres from the middle of the rim
            column.sharedMaterial = _column;
            var drops = new Mesh { name = "Fountain" };
            _drops = Draw("Fountain", drops);
            _drops.sharedMaterial = _fountain;
            var (x, y, z) = Volcano.At(0, Volcano.RimM - 5);
            _drops.transform.localPosition = SceneView.ToUnity(SceneAxes.Point(new Point3(x, y, z)));
            _drops.transform.localRotation = Quaternion.Euler(0, -(float)Volcano.WestDeg, 0); // its x to the right
            var (light, shade) = Volcano.PlumeColours(_air);
            foreach (var material in new[] { _material, _column, _fountain })
            {
                if (material != null)
                {
                    material.SetTexture(PatchesId, looks.Patches);
                    material.SetColor("_Crust", Of(Volcano.Crust));
                    material.SetColor("_Stream", Of(Volcano.Stream));
                    material.SetColor("_Hottest", Of(Volcano.Hottest));
                }
            }
            if (_column != null)
            {
                _column.renderQueue -= BehindAll + BehindColumn;
                _column.SetColor("_Bright", Of(light));
                _column.SetColor("_Shade", Of(shade));
                _column.SetVector(SizeId, new Vector4((float)plume.HighM, (float)plume.DriftM, (float)plume.WideM));
                var (own, sky) = ((float)(light.Y + shade.Y) / 2, (float)_air.Haze.Y);
                _column.SetVector(SeenId, new Vector4(Mathf.Abs(own - sky) < 0.05f ? sky - 0.05f : own, sky)); // HvOpacity needs two different ones
                _column.SetFloat("_Solid", (float)(Volcano.Solid * plume.Ash));
            }
            if (_fountain != null)
            {
                _fountain.renderQueue -= BehindAll + BehindFountain;
                _fountain.SetFloat("_Kind", 1);
            }
            SceneQuality.Changed += Follow;
            Follow();
        }

        private void Follow()
        {
            if (this == null || _drops == null) // removed without OnDestroy, as in edit-mode tests
            {
                SceneQuality.Changed -= Follow;
                return;
            }
            var mesh = _drops.GetComponent<MeshFilter>().sharedMesh;
            FallingView.Fill(mesh, SceneQuality.Current.Drops / DropsPerFountainDrop);
            mesh.bounds = new Bounds(new Vector3(0, 6, 0), new Vector3(24, 16, 2));
        }

        private static Color Of(Point3 seen) => new Color((float)seen.X, (float)seen.Y, (float)seen.Z);

        private void Show()
        {
            if (_material != null)
            {
                _material.SetFloat(GoneId, 1 - _seen * (float)(1 - _gone));
                _material.SetFloat(StrengthId, _sky.Share * _light);
            }
            if (!_air.Erupts)
            {
                return;
            }
            var steady = DesktopSettings.Current.ReduceFlash;
            var (glow, burst) = ((float)(Volcano.Glow(_clock, steady) * _air.VolcanoGlow), (float)Volcano.Fountain(_clock, steady));
            foreach (var material in new[] { _material, _column, _fountain })
            {
                if (material != null)
                {
                    material.SetFloat(ClockId, (float)(_clock % ClockS));
                    material.SetFloat(GlowId, glow);
                }
            }
            if (_column != null)
            {
                _column.SetFloat(ThickId, (float)(_air.Plume!.Thick * _seen * (1 - _gone)));
                _column.SetFloat(StrengthId, _sky.Share * _light);
            }
            if (_drops != null)
            {
                _drops.enabled = burst > 0 && _cone.enabled && _fountain != null;
            }
            if (_fountain != null)
            {
                _fountain.SetFloat(BurstId, burst);
            }
        }

        private void Paint()
        {
            if (Painted)
            {
                return;
            }
            Painted = true;
            (byte[] Picture, byte[]? Heat) pixels;
            try
            {
                pixels = _painting!.Value.Task.GetAwaiter().GetResult();
            }
            catch (Exception error)
            {
                Debug.LogError($"[Scene] the picture of the volcano failed: {error.Message}");
                return;
            }
            var picture = new Texture2D(Volcano.Width, Volcano.Height, TextureFormat.RGBA32, true) { name = "Volcano", wrapMode = TextureWrapMode.Clamp };
            picture.SetPixelData(pixels.Picture, 0);
            picture.Apply(true, true);
            _made.Add(picture);
            Texture2D? heat = null;
            if (pixels.Heat != null)
            {
                heat = new Texture2D(Volcano.Width, Volcano.Height, TextureFormat.R8, true, true) { name = "Lava", wrapMode = TextureWrapMode.Clamp };
                heat.SetPixelData(pixels.Heat, 0);
                heat.Apply(true, true);
                _made.Add(heat);
            }
            Seen = (_cone.GetComponent<MeshFilter>().sharedMesh, picture, heat);
            if (_material != null)
            {
                _material.mainTexture = picture;
                if (heat != null)
                {
                    _material.SetTexture(HeatId, heat);
                }
                _cone.enabled = true;
            }
        }

        // Without an eruption nothing on it is hot.
        private static (byte[] Picture, byte[]? Heat) Pictures(Atmosphere air)
        {
            var (picture, heat) = Volcano.Paint(air);
            return (TopLast(picture), air.Erupts ? TopLast(heat) : null);
        }

        // Unity's pictures begin with the lowest row.
        private static byte[] TopLast(byte[] picture)
        {
            var row = picture.Length / Volcano.Height;
            var turned = new byte[picture.Length];
            for (var y = 0; y < Volcano.Height; y++)
            {
                Buffer.BlockCopy(picture, y * row, turned, (Volcano.Height - 1 - y) * row, row);
            }
            return turned;
        }

        private MeshRenderer Draw(string name, Mesh mesh)
        {
            _made.Add(mesh);
            var renderer = SceneView.Renderer(name, transform, mesh);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // A part of the round screen between two places to the right of its middle and two heights, metres.
        private static Mesh Screen(double x0, double x1, double y0, double y1, Func<double, double, Vector2> uv)
        {
            var (points, uvs, triangles) = (new List<Vector3>(), new List<Vector2>(), new List<int>());
            for (var i = 0; i <= Pieces; i++)
            {
                var right = x0 + (x1 - x0) * i / Pieces;
                foreach (var up in new[] { y0, y1 })
                {
                    var (x, y, z) = Volcano.At(right, up);
                    points.Add(SceneView.ToUnity(SceneAxes.Point(new Point3(x, y, z))));
                    uvs.Add(uv(right, up));
                }
                if (i < Pieces)
                {
                    var k = 2 * i;
                    triangles.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
            }
            var mesh = new Mesh { name = "Volcano" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            SceneQuality.Changed -= Follow;
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }
}
