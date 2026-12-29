#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The gray film of volcanic ash on the equipment (T-457), as version 3's: a second, thin layer over every still and moving part that covers only what looks
    /// up, so signs, doors and texts stay readable and only their upper edges are gray. The ground has its own (<see cref="WeatherGround"/>), and people,
    /// fire, glass, fence and the yellow line carry none. Where people work it is wiped off, slowly (<see cref="AshPlan"/>). For the eye only.
    /// </summary>
    internal sealed class AshFilm : MonoBehaviour
    {
        private const int Below = 15; // before smoke and glass
        private static readonly int AmountId = Shader.PropertyToID("_Amount");

        private readonly List<Material?> _materials = new List<Material?>(); // the site's, then one for every station
        private float[] _amounts = new float[0];
        private SceneView _view = null!;
        private float _thick;
        private readonly List<(MeshRenderer Renderer, Material?[] With)> _covered = new List<(MeshRenderer, Material?[])>();
        private bool _shown = true;

        /// <summary>The film is drawn (<c>--benchmark --off=ash</c>).</summary>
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
                        renderer.enabled = value; // a prop's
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

        /// <summary>The film on everything that <paramref name="view"/> has drawn, under a new object "Ash film", or null in a weather without ash.</summary>
        public static AshFilm? Build(SceneView view, Atmosphere air, SceneLooks looks, Transform parent)
        {
            if (air.Ash <= 0)
            {
                return null;
            }
            var film = SceneView.Holder("Ash film", parent).gameObject.AddComponent<AshFilm>();
            film._view = view;
            film._thick = (float)(air.Ash * AshPlan.EquipmentHides);
            film._amounts = new float[view.Run.Stations.Count];
            var site = film.Make("Ash on the site", looks);
            film.Cover(view.Drawn(null).Where(d => d.Object != view.RouteLine).Select(d => d.Object), site);
            foreach (var prop in view.Props)
            {
                film.CoverProp(prop, site);
            }
            for (var i = 0; i < film._amounts.Length; i++)
            {
                film.Cover(view.Drawn(i).Select(d => d.Object), film.Make($"Ash on station {i + 1}", looks));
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
        }

        private void Update() => Step(SceneView.PlaySeconds);

        private Material? Make(string name, SceneLooks looks)
        {
            var material = looks.Own(name, SceneLooks.AshFilmResource);
            if (material != null)
            {
                var ash = GroundLook.AshColour;
                material.renderQueue -= Below;
                material.SetTexture("_Patches", looks.Patches);
                material.SetColor("_Colour", new Color((float)ash.X, (float)ash.Y, (float)ash.Z).gamma);
                material.SetFloat("_Low", (float)AshPlan.LowestM);
                material.SetFloat(AmountId, _thick);
            }
            _materials.Add(material);
            return material;
        }

        // A renderer with one more material than its mesh has parts draws the last part once more with it.
        private void Cover(IEnumerable<GameObject> drawn, Material? film)
        {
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
