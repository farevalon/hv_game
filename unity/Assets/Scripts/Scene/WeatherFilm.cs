#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What the weather leaves on the equipment, as version 3's: the gray film of volcanic ash (T-457) or a thin cover of snow (T-471, <see cref="SnowPlan"/>). A second,
    /// thin layer that covers only what looks up, so signs, doors and texts stay readable. The ash lies on every still and moving part, as a second material; the
    /// snow has a mesh of its own over the steel that carries it. The ground has its own (<see cref="WeatherGround"/>), and people, fire, glass and the yellow line carry
    /// none. Where people work it is wiped off, slowly (<see cref="AshPlan"/>). For the eye only.
    /// </summary>
    internal sealed class WeatherFilm : MonoBehaviour
    {
        private const int Below = 15; // before smoke and glass
        private static readonly int AmountId = Shader.PropertyToID("_Amount"), HighestId = Shader.PropertyToID("_Highest");

        private static readonly int ColourId = Shader.PropertyToID("_Colour");

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<Material?> _materials = new List<Material?>(); // the site's, then one for every station
        private float[] _amounts = new float[0];
        private SceneView _view = null!;
        private float _thick;
        private readonly List<(MeshRenderer Renderer, Material?[] With)> _covered = new List<(MeshRenderer, Material?[])>();
        private readonly List<(MeshRenderer Renderer, int Station)> _joined = new List<(MeshRenderer, int)>(); // in the headset
        private bool _shown = true;

        /// <summary>It is snow, not ash.</summary>
        internal bool Snow { get; private set; }

        /// <summary>The film is drawn (<c>--benchmark --off=ash</c>, <c>--off=snow</c>).</summary>
        internal bool Shown
        {
            set
            {
                if (value == _shown)
                {
                    return;
                }
                _shown = value;
                foreach (var (renderer, with) in _covered)
                {
                    if (with.Length == 0)
                    {
                        renderer.enabled = value; // a mesh of its own
                    }
                    else
                    {
                        renderer.sharedMaterials = value ? new[] { renderer.sharedMaterial, with[0] } : new[] { renderer.sharedMaterial };
                    }
                }
            }
        }

        /// <summary>The renderers that carry it.</summary>
        public int Count { get; private set; }

        /// <summary>The film on everything that <paramref name="view"/> has drawn, under a new object, or null in a weather without ash and snow.</summary>
        public static WeatherFilm? Build(SceneView view, Atmosphere air, SceneLooks looks, ShapeBook shapes, Transform parent)
        {
            if (air.Ash <= 0 && air.Snow <= 0)
            {
                return null;
            }
            var film = SceneView.Holder(air.Snow > 0 ? "Snow cover" : "Ash film", parent).gameObject.AddComponent<WeatherFilm>();
            film._view = view;
            film.Snow = air.Snow > 0;
            film._thick = (float)(film.Snow ? SnowPlan.Hides : air.Ash * AshPlan.EquipmentHides);
            film._amounts = new float[view.Run.Stations.Count];
            if (film.Snow)
            {
                film.Snowed(looks, shapes);
                film.Step(1000);
                return film;
            }
            var site = film.Make("Ash on the site", looks);
            film.Cover(view.Drawn(null).Where(d => d.Object != view.RouteLine).Select(d => d.Object), site);
            foreach (var prop in view.Props)
            {
                film.CoverProp(prop, site);
            }
            for (var i = 0; i < film._amounts.Length; i++)
            {
                film.Cover(view.Drawn(i).Select(d => d.Object), film.Make($"Ash on station {i + 1}", looks), i);
            }
            film.Step(1000);
            return film;
        }

        /// <summary>The film left on a station, 0-1.</summary>
        public float On(int station) => _amounts[station];

        /// <summary>Moves it on by <paramref name="dt"/> seconds towards what <see cref="AshPlan"/> asks for.</summary>
        public void Step(float dt)
        {
            for (var i = 0; i < _amounts.Length; i++)
            {
                _amounts[i] = Mathf.MoveTowards(_amounts[i], AshPlan.Clean(_view.Run.Game, i) ? 0 : 1, dt / (float)AshPlan.WipeS);
                _materials[i + 1]?.SetFloat(AmountId, _thick * _amounts[i]);
            }
            foreach (var (renderer, station) in _joined)
            {
                renderer.enabled = _shown && (station < 0 || _amounts[station] > 0); // nothing is drawn where nothing of it can be seen (version 3's app too)
            }
        }

        private void Update() => Step(SceneView.PlaySeconds);

        // One mesh for each drawing, of all its pieces that carry snow.
        private void Snowed(SceneLooks looks, ShapeBook shapes)
        {
            var run = _view.Run;
            var highest = new Texture2D(SnowPlan.Cells, SnowPlan.Cells, TextureFormat.RFloat, false, true) { name = "Highest roofs", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            highest.SetPixelData(SnowPlan.Highest(run.File, run.Site, run.Stations), 0);
            highest.Apply(false, true);
            _made.Add(highest);
            for (var i = -1; i < _amounts.Length; i++)
            {
                var material = Make(i < 0 ? "Snow on the site" : $"Snow on station {i + 1}", looks);
                if (material == null)
                {
                    continue;
                }
                material.SetTexture(HighestId, highest);
                foreach (var (drawing, there) in _view.Drawn(i < 0 ? (int?)null : i).Where(d => d.Object != _view.RouteLine))
                {
                    var snow = drawing.Snow(shapes, run.File);
                    if (snow.Triangles.Count == 0)
                    {
                        continue;
                    }
                    var mesh = SceneView.ToMesh("Snow", snow.InUnity());
                    _made.Add(mesh);
                    var over = SceneView.Renderer("Snow", there.transform, mesh);
                    over.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    over.sharedMaterial = material;
                    _covered.Add((over, new Material?[0]));
                    Count++;
                    if (Headset.Is)
                    {
                        _joined.Add((over, i));
                    }
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }

        private Material? Make(string name, SceneLooks looks)
        {
            var material = looks.Own(name, Snow ? SceneLooks.SnowFilmResource : SceneLooks.AshFilmResource);
            if (material != null)
            {
                material.renderQueue -= Below;
                material.SetTexture("_Patches", looks.Patches);
                var (ash, snow) = (GroundLook.AshColour, GroundLook.SnowOnTops);
                if (Snow)
                {
                    material.SetVector(ColourId, new Vector4((float)snow.X, (float)snow.Y, (float)snow.Z, 1)); // linear
                }
                else
                {
                    material.SetColor(ColourId, new Color((float)ash.X, (float)ash.Y, (float)ash.Z).gamma);
                }
                material.SetFloat("_Low", (float)AshPlan.LowestM);
                material.SetFloat(AmountId, _thick);
            }
            _materials.Add(material);
            return material;
        }

        // A renderer with one more material than its mesh has parts draws the last part once more with it. In the headset (T-550) all parts of a drawing have one film
        // together, as each draw call counts there.
        private void Cover(IEnumerable<GameObject> drawn, Material? film, int station = -1)
        {
            if (Headset.Is && film != null)
            {
                foreach (var one in drawn)
                {
                    Join(one, film, station);
                }
                return;
            }
            var looks = _view.Run.File.Looks;
            foreach (var renderer in drawn.SelectMany(d => d.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if (film == null || renderer.gameObject.layer == HeatView.Layer || !looks.TryGetValue(renderer.name, out var look) || !Carries(look))
                {
                    continue;
                }
                renderer.sharedMaterials = new[] { renderer.sharedMaterial, film };
                _covered.Add((renderer, new[] { film }));
                Count++;
            }
        }

        private void Join(GameObject drawing, Material film, int station)
        {
            var looks = _view.Run.File.Looks;
            var back = drawing.transform.worldToLocalMatrix;
            var parts = drawing.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.gameObject.layer != HeatView.Layer && looks.TryGetValue(r.name, out var look) && Carries(look))
                .Select(r => new CombineInstance { mesh = r.GetComponent<MeshFilter>().sharedMesh, transform = back * r.transform.localToWorldMatrix }).ToArray();
            if (parts.Length == 0)
            {
                return;
            }
            var mesh = new Mesh { name = "Ash", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(parts, true, true);
            _made.Add(mesh);
            var over = SceneView.Renderer("Ash", drawing.transform, mesh);
            over.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            over.sharedMaterial = film;
            _covered.Add((over, new Material?[0]));
            _joined.Add((over, station));
            Count++;
        }

        // What light falls on and nobody looks through; the ground has pictures of its own.
        private static bool Carries(SceneLook look) =>
            !look.Unlit && look.Alpha == null && look.Surface != SceneSurface.ChainLink && SceneSurfaces.GroundOf(look.Surface) == null;

        private void CoverProp(GameObject prop, Material? film)
        {
            foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>().Where(r => r.gameObject.layer != HeatView.Layer).ToList())
            {
                if (film != null && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                {
                    var over = SceneView.Renderer("Ash", renderer.transform, filter.sharedMesh);
                    over.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    over.sharedMaterials = Enumerable.Repeat(film, filter.sharedMesh.subMeshCount).ToArray();
                    _covered.Add((over, new Material?[0]));
                    Count++;
                }
            }
        }
    }
}
