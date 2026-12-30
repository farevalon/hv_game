#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The world of a run on the scene data (<see cref="SceneView"/>, T-418). It adds the pictures that the panels draw just
    /// before the parts they belong to: the kiosk's screen, the lit lens of its lamp and C06's heat picture. They have no
    /// colliders, and the scene's own meshes stay as they are.
    /// </summary>
    internal sealed class SceneWorld : IDesktopWorld
    {
        private const double AheadM = 0.002; // no flicker with the surface behind

        private readonly SceneLinks _links;
        private readonly IDisposable _effects;
        private readonly GameObject _root;
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly GameObject? _thermogram;
        private readonly GameObject _line;

        /// <summary>The world of <paramref name="view"/>.</summary>
        public SceneWorld(GameRunner runner, SceneView view)
        {
            _links = new SceneLinks(view.Run);
            _effects = runner.Events.On(GameEventNames.Effect, e =>
                _links.OnEffect(Convert.ToInt32(e.Args[0], CultureInfo.InvariantCulture), e.Arg<string>(1)));
            _line = view.RouteLine;
            Heat = view.Heat;
            Storm = view.Storm != null ? view.Storm.Show : null;
            WayPaint = _line.GetComponentInChildren<Renderer>(true) is { } way ? way.sharedMaterial : null;
            _root = new GameObject("Panel pictures");
            _root.transform.SetParent(view.transform, false);
            ScadaScreen = Picture(_links.Screen);
            LampLight = Lens();
            if (Picture(_links.Thermogram) is { } picture)
            {
                var texture = ThermogramPicture.Create();
                Paint(picture, GlowMaterial.Of(texture, Color.white));
                _made.Add(texture);
                _thermogram = picture.gameObject;
                view.Heat.AddPicture(picture, texture);
            }
            Refresh();
        }

        /// <inheritdoc/>
        public Renderer? ScadaScreen { get; }

        /// <inheritdoc/>
        public GameObject? LampLight { get; }

        /// <inheritdoc/>
        public HeatView? Heat { get; }

        /// <inheritdoc/>
        public StormShow? Storm { get; }

        /// <inheritdoc/>
        public Material? WayPaint { get; }

        /// <summary>C06's heat picture, or null in a run without that station.</summary>
        public GameObject? Thermogram => _thermogram;

        /// <inheritdoc/>
        public IReadOnlyList<ThermalSource> Thermal => _links.Thermal;

        /// <inheritdoc/>
        public Vector3 At(double x, double y, double z) => V(SceneLinks.At(x, y, z));

        /// <inheritdoc/>
        public Bounds? StationBounds(int index)
        {
            var box = _links.Bounds(index);
            var bounds = new Bounds();
            bounds.SetMinMax(V(box.Low), V(box.High));
            return bounds;
        }

        /// <inheritdoc/>
        public void ShowWay(bool on)
        {
            if (_line.activeSelf != on)
            {
                _line.SetActive(on);
            }
        }

        /// <inheritdoc/>
        public void Refresh()
        {
            if (_thermogram != null && _thermogram.activeSelf != _links.Thermogram!.Shown)
            {
                _thermogram.SetActive(_links.Thermogram.Shown);
            }
        }

        // A picture of the part's size, upright, seen from its front.
        private MeshRenderer? Picture(PlacedPart? part)
        {
            if (part?.Size is not { } size)
            {
                return null;
            }
            var (w, h) = ((float)size.X / 2, (float)size.Y / 2);
            var mesh = new Mesh { name = $"{part.Id} picture" };
            // The front looks along -z in Unity; clockwise from there.
            mesh.SetVertices(new List<Vector3> { new Vector3(-w, -h, 0), new Vector3(-w, h, 0), new Vector3(w, h, 0), new Vector3(w, -h, 0) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            mesh.SetNormals(Enumerable.Repeat(Vector3.back, 4).ToList());
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            return Show(mesh, _root.transform, SceneLinks.Before(part, AheadM));
        }

        private GameObject? Lens()
        {
            if (_links.Lamp == null)
            {
                return null;
            }
            var light = new GameObject("Alarm lamp light");
            light.transform.SetParent(_root.transform, false);
            var pose = SceneLinks.Before(_links.Lamp, AheadM);
            Put(light.transform, pose);
            light.transform.localPosition = V(pose.Point(new Point3(0, _links.LampMiddle, 0)));
            light.transform.localScale = new Vector3(1.01f, 1.01f, 1); // around the dark lens
            var lit = SceneLooks.Colour(_links.LampLit);
            foreach (var (look, (shape, share)) in _links.Lens().Select(l => (l.Key, l.Value)))
            {
                var unity = shape.InUnity();
                var mesh = new Mesh { name = $"Lit {look}" };
                mesh.SetVertices(unity.Corners.Select(c => V(c.At)).ToList());
                mesh.SetNormals(unity.Corners.Select(c => V(c.Normal)).ToList());
                mesh.SetTriangles(unity.Triangles.ToList(), 0);
                mesh.RecalculateBounds();
                Paint(Show(mesh, light.transform, ScenePose.Origin), GlowMaterial.Of(null, lit * (float)share));
            }
            light.SetActive(false);
            return light;
        }

        private MeshRenderer Show(Mesh mesh, Transform parent, ScenePose pose)
        {
            _made.Add(mesh);
            var part = new GameObject(mesh.name);
            part.transform.SetParent(parent, false);
            Put(part.transform, pose);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false; // until it has a material
            return renderer;
        }

        private void Paint(MeshRenderer renderer, Material? material)
        {
            if (material != null)
            {
                _made.Add(material);
                renderer.sharedMaterial = material;
                renderer.enabled = true;
            }
        }

        private static void Put(Transform what, ScenePose pose)
        {
            what.localPosition = V(pose.At);
            what.localRotation = new Quaternion((float)pose.Turn.X, (float)pose.Turn.Y, (float)pose.Turn.Z, (float)pose.Turn.W);
        }

        private static Vector3 V(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        /// <inheritdoc/>
        public void Dispose()
        {
            _effects.Dispose();
            SiteBuilder.DestroyNow(_root);
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }

    /// <summary>
    /// A material that shines in its own colours, whatever the light: a copy of the scene's Resources/Scene/Glow (T-416), so no
    /// new shader variant and nothing of version 2 changes.
    /// </summary>
    internal static class GlowMaterial
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int InkSeenId = Shader.PropertyToID("_InkSeen"), BehindSeenId = Shader.PropertyToID("_BehindSeen");

        /// <summary>A copy that shows <paramref name="picture"/> times <paramref name="colour"/>; the caller destroys it.</summary>
        public static Material? Of(Texture? picture, Color colour)
        {
            var asset = Resources.Load<Material>(SceneLooks.GlowResource);
            if (asset == null)
            {
                Debug.LogError($"[Scene] material Resources/{SceneLooks.GlowResource} is missing");
                return null;
            }
            var material = new Material(asset) { name = "Picture", color = Color.black };
            material.SetTexture(EmissionMapId, picture);
            material.SetColor(EmissionId, colour);
            return material;
        }

        /// <summary>A copy that shows <paramref name="colour"/> over the ground with <paramref name="opacity"/>, as version 3 mixes it (T-482); the caller destroys it.</summary>
        public static Material? SeeThrough(Color colour, float opacity)
        {
            var asset = Resources.Load<Material>(SceneLooks.LettersResource);
            if (asset == null)
            {
                Debug.LogError($"[Scene] material Resources/{SceneLooks.LettersResource} is missing");
                return null;
            }
            var material = new Material(asset) { name = "Cue" };
            SceneLooks.Shine(material, colour, opacity);
            material.SetFloat(InkSeenId, colour.grayscale);
            material.SetFloat(BehindSeenId, (float)SceneSurfaces.GravelSeen);
            return material;
        }
    }
}
