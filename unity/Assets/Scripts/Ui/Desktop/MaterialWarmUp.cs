#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HvGame.Game
{
    /// <summary>
    /// Draws each kind of material once, too small to see (T-420), as version 3's WarmUp: a graphics driver builds a shader's program in the
    /// frame that first needs it, and one more for all materials as soon as a lamp shines, so the first arc or fire would stop the picture. The kinds are
    /// drawn without a lamp first, then with one. Behind the start screen it has the light and haze of the run; in the run it
    /// takes what the scene has made, also what is hidden. Then it removes itself. Every graphics quality has programs of its own (shadows, corners):
    /// a change of it warms up again, behind the start or the pause screen (T-497: else the first picture of the next run took 1.8 s).
    /// </summary>
    internal sealed class MaterialWarmUp : MonoBehaviour
    {
        private const float Small = 1e-4f, Ahead = 1;
        private const int PerFrame = 4;

        // What makes another program or another state of the graphics card of the same shader.
        private static readonly int[] States = new[] { "_Cull", "_SrcBlend", "_DstBlend", "_ZWrite", "_AlphaToMask", "_ZTest" }.Select(Shader.PropertyToID).ToArray();
        private static readonly HashSet<string> Warmed = new HashSet<string>();

        private static MaterialWarmUp? _running;

        private readonly List<Material> _materials = new List<Material>();
        private readonly List<GameObject> _shown = new List<GameObject>();
        private Camera? _camera;
        private Light? _sun, _lamp;
        private Mesh? _mesh;
        private int _next;
        private bool _behindStart;

        /// <summary>Whether materials are being drawn now.</summary>
        internal static bool Runs => _running != null;

        /// <summary>How many it draws.</summary>
        public int Count => _materials.Count;

        // Domain reload is off: the programs belong to one play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Warmed.Clear();
            _running = null;
        }

        /// <summary>Starts for a scene that has just loaded; returns null if there is nothing new to draw.</summary>
        public static MaterialWarmUp? Begin(GameObject owner, Scene scene)
        {
            if (_running != null)
            {
                Destroy(_running); // Start was pressed before it had finished
            }
            var boot = GameRunner.Current == null;
            var materials = boot
                ? new[] { "Materials", "Scene", "Worker" }.SelectMany(folder => Resources.LoadAll<Material>(folder)).Append(Resources.Load<Material>(SiteBuilder.GreyboxResource))
                : scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Renderer>(true)).SelectMany(r => r.sharedMaterials);
            var fresh = new Dictionary<string, Material>();
            foreach (var material in materials)
            {
                if (material != null && Key(material) is var key && !Warmed.Contains(key))
                {
                    fresh[key] = material;
                }
            }
            if (fresh.Count == 0)
            {
                return null;
            }
            var warm = _running = owner.AddComponent<MaterialWarmUp>();
            warm._materials.AddRange(fresh.Values);
            warm._behindStart = boot;
            if (boot)
            {
                warm._sun = SceneLighting.Apply(warm.transform); // the start screen covers the whole picture; its settings go with its scene
            }
            return warm;
        }

        private static string Key(Material material) => string.Join(" ", material.shaderKeywords.OrderBy(k => k, StringComparer.Ordinal)
            .Prepend(material.shader.name).Prepend(SceneQuality.Current.Name).Concat(States.Select(s => material.HasFloat(s) ? material.GetFloat(s).ToString("0") : "-")));

        private void LateUpdate()
        {
            Clear();
            if (_camera == null)
            {
                _camera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
                if (_camera == null)
                {
                    return;
                }
            }
            if (_next >= 2 * _materials.Count)
            {
                var names = _behindStart ? "" : ": " + string.Join(", ", _materials.Where(m => m != null).Select(m => m.name)); // in the run: what the start screen did not have
                Debug.Log($"[Display] warm-up: {_materials.Count} kinds of material drawn, {SceneQuality.Current.Name}{names}");
                foreach (var material in _materials.Where(m => m != null))
                {
                    Warmed.Add(Key(material));
                }
                Destroy(this);
                return;
            }
            var eye = _camera.transform;
            if (_next >= _materials.Count && _lamp == null)
            {
                _lamp = new GameObject("Warm-up lamp").AddComponent<Light>();
                _lamp.type = LightType.Point;
                _lamp.range = 2 * Ahead;
                _lamp.intensity = 1e-4f;
                _lamp.transform.SetParent(transform, false);
            }
            if (_lamp != null)
            {
                _lamp.transform.position = eye.position + eye.forward * (Ahead / 2);
            }
            // Never both kinds in one frame: the lamp counts for the whole picture.
            var end = Math.Min(_next + PerFrame, _next < _materials.Count ? _materials.Count : 2 * _materials.Count);
            for (; _next < end; _next++)
            {
                var one = new GameObject("Warm-up");
                one.transform.SetPositionAndRotation(eye.position + eye.forward * Ahead, eye.rotation);
                one.transform.localScale = Vector3.one * Small;
                one.AddComponent<MeshFilter>().sharedMesh = _mesh != null ? _mesh : _mesh = Card();
                one.AddComponent<MeshRenderer>().sharedMaterial = _materials[_next % _materials.Count];
                _shown.Add(one);
            }
        }

        // With all that the meshes of the scene have.
        private static Mesh Card()
        {
            var mesh = new Mesh { name = "Warm-up" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) });
            mesh.SetUVs(0, new List<Vector2> { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
            mesh.SetNormals(Enumerable.Repeat(Vector3.back, 4).ToList());
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateTangents();
            return mesh;
        }

        private void Clear()
        {
            foreach (var one in _shown)
            {
                Destroy(one);
            }
            _shown.Clear();
        }

        private void OnDestroy()
        {
            Clear();
            if (_sun != null)
            {
                Destroy(_sun.gameObject);
            }
            if (_lamp != null)
            {
                Destroy(_lamp.gameObject);
            }
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }
    }
}
