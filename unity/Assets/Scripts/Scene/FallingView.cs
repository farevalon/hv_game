#nullable enable

using System.Collections.Generic;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Falling rain with its splashes, falling snow (T-435) or ash (T-457): still meshes of small cards that <c>Falling.shader</c> moves around the camera. It thins
    /// out when the weather stops at a station and comes back at the next, never at once. For the eye only: no collider, no aim, no shadow.
    /// </summary>
    public sealed class FallingView : MonoBehaviour
    {
        /// <summary>Time until the rain, snow or ash has stopped or is back, seconds.</summary>
        public const float FadeSeconds = 3;

        private const float ReachM = 500; // the shader puts the cards around the camera: never cull them
        private const int AboveAll = 100;
        private const double StreaksPerDrop = 1.8, SplashesPerDrop = 0.2; // rain is made of more, thinner streaks than snow has flakes

        private const double AshPerDrop = 1.7; // finer than snow, so there is more of it

        private static readonly int KindId = Shader.PropertyToID("_Kind"), ClockId = Shader.PropertyToID("_Clock"), AmountId = Shader.PropertyToID("_Amount"),
            StrengthId = Shader.PropertyToID("_Strength"), ColourId = Shader.PropertyToID("_Colour"), RoofAtId = Shader.PropertyToID("_RoofAt"),
            RoofSizeId = Shader.PropertyToID("_RoofSize"), FallId = Shader.PropertyToID("_Fall");

        private static readonly Vector4 StormFall = new Vector4(1.9f, -9.4f, -3.1f); // the wind comes from the north

        private readonly List<(Material? Material, MeshFilter Filter, MeshRenderer Renderer, double PerDrop)> _layers =
            new List<(Material?, MeshFilter, MeshRenderer, double)>();
        private SceneView _view = null!;
        private float _clock = 100; // the air is full from the first picture on

        /// <summary>How hard it falls while it does, 0-1: a storm's rain grows (T-450).</summary>
        internal System.Func<double>? Strength { get; set; }

        /// <summary>It goes on although a dialog is open: the question in the van.</summary>
        internal System.Func<bool>? GoesOn { get; set; }

        /// <summary>The light on the drops as a share of the day's: less below a storm's clouds.</summary>
        internal float Light { get; set; } = 1;

        /// <summary>How much falls now, 0-1.</summary>
        public float Amount { get; private set; } = 1;

        /// <summary>The drops or flakes in the air.</summary>
        public int Count { get; private set; }

        /// <summary>What falls in a run's weather, or null.</summary>
        internal static FallingView? Build(SceneView view, Atmosphere air, GroundRoof? roof, SceneLooks looks, Transform parent, bool storm = false)
        {
            if (air.Falls == Falling.Nothing)
            {
                return null;
            }
            var rain = air.Falls == Falling.Rain;
            var falling = SceneView.Holder($"{air.Falls}", parent).gameObject.AddComponent<FallingView>();
            falling._view = view;
            if (rain)
            {
                falling.Layer("Drops", 0, "#dde6ee", StreaksPerDrop, roof, looks);
                falling.Layer("Splashes", 2, "#dfe7ed", SplashesPerDrop, roof, looks);
            }
            else if (air.Falls == Falling.Ash)
            {
                falling.Layer("Ash", 3, "#655f57", AshPerDrop, roof, looks); // darker than the air, so that nobody takes it for snow
            }
            else
            {
                falling.Layer("Flakes", 1, "#f8fafc", 1, roof, looks);
            }
            if (storm)
            {
                falling.Amount = 0;
                foreach (var (material, _, _, _) in falling._layers)
                {
                    material?.SetVector(FallId, StormFall);
                }
            }
            SceneQuality.Changed += falling.Follow;
            falling.Follow();
            falling.Show(0, !storm, 1);
            return falling;
        }

        /// <summary>Moves it on by <paramref name="dt"/> seconds; <paramref name="falls"/> is false where the weather has stopped.</summary>
        public void Show(float dt, bool falls, float light)
        {
            _clock += dt;
            Amount = Mathf.MoveTowards(Amount, falls ? (float)(Strength?.Invoke() ?? 1) : 0, dt / FadeSeconds);
            foreach (var (material, _, renderer, _) in _layers)
            {
                renderer.enabled = Amount > 0 && material != null;
                if (material != null)
                {
                    material.SetFloat(ClockId, _clock);
                    material.SetFloat(AmountId, Amount);
                    material.SetFloat(StrengthId, light);
                }
            }
        }

        // A pause holds it, as it holds fire and smoke.
        private void Update() => Show(GameRunner.Current is { Running: false } && GoesOn?.Invoke() != true ? 0 : Time.deltaTime, !_view.Run.Game.WeatherStopped, _view.Atmosphere.Share * Light);

        /// <summary>It is over, at once: behind a black view.</summary>
        internal void Dry()
        {
            (Strength, Amount) = (() => 0, 0);
            Show(0, false, 1);
        }

        private void Layer(string name, int kind, string colour, double perDrop, GroundRoof? roof, SceneLooks looks)
        {
            var renderer = SceneView.Renderer(name, transform, new Mesh { name = name });
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = looks.Own(name, SceneLooks.FallingResource);
            renderer.sharedMaterial = material;
            if (material != null)
            {
                material.renderQueue += AboveAll;
                material.SetFloat(KindId, kind);
                material.SetColor(ColourId, SceneLooks.Colour(colour));
                if (roof != null)
                {
                    material.SetVector(RoofAtId, new Vector4((float)roof.X, (float)roof.Z, (float)roof.Cos, (float)roof.Sin));
                    material.SetVector(RoofSizeId, new Vector4((float)roof.HalfW, (float)roof.HalfD, (float)roof.Under));
                }
            }
            _layers.Add((material, renderer.GetComponent<MeshFilter>(), renderer, perDrop));
        }

        private void Follow()
        {
            if (this == null) // removed without OnDestroy, as in edit-mode tests
            {
                SceneQuality.Changed -= Follow;
                return;
            }
            Count = SceneQuality.Current.Drops;
            foreach (var (_, filter, _, perDrop) in _layers)
            {
                Fill(filter.sharedMesh, (int)(Count * perDrop));
            }
        }

        /// <summary>Cards whose four corners all lie at one random place of the unit cube; the shader spreads them.</summary>
        internal static void Fill(Mesh mesh, int count)
        {
            var random = new System.Random(434);
            float Number() => (float)random.NextDouble();
            var (places, corners, own, triangles) = (new Vector3[4 * count], new Vector2[4 * count], new Vector2[4 * count], new int[6 * count]);
            for (var i = 0; i < count; i++)
            {
                var place = new Vector3(Number(), Number(), Number());
                var numbers = new Vector2(Number(), Number());
                for (var c = 0; c < 4; c++)
                {
                    (places[4 * i + c], own[4 * i + c], corners[4 * i + c]) = (place, numbers, new Vector2(c == 1 || c == 2 ? 1 : 0, c / 2));
                }
                var t = 0;
                foreach (var corner in Quad)
                {
                    triangles[6 * i + t++] = 4 * i + corner;
                }
            }
            mesh.Clear();
            mesh.indexFormat = places.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(new List<Vector3>(places));
            mesh.SetUVs(0, new List<Vector2>(corners));
            mesh.SetUVs(1, new List<Vector2>(own));
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, 2 * ReachM * Vector3.one);
        }

        private static readonly int[] Quad = { 0, 1, 2, 0, 2, 3 };

        private void OnDestroy()
        {
            SceneQuality.Changed -= Follow;
            foreach (var layer in _layers)
            {
                SiteBuilder.DestroyNow(layer.Filter != null ? layer.Filter.sharedMesh : null);
            }
        }
    }
}
