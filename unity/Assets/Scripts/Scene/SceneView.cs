#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// A run on the scene data as GameObjects (T-416): what is seen (<see cref="SceneDrawing"/>: one mesh per look for everything that
    /// moves together), what the aim and the camera meet (<see cref="SceneBody"/>), the texts of the signs and the props. After the
    /// rules' events <see cref="Refresh"/> puts everything of a station where <see cref="SceneRun"/> has it now. Everything passes
    /// <see cref="SceneAxes"/> here and nowhere else. Nothing stops the player here: the footprints do (<see cref="FootprintMover"/>).
    /// <para>Not here yet (T-417): the casualty of C10, flames and moving smoke, the blinking lamp, the glow of an overheat; not at
    /// all: plants, houses and lines outside the fence.</para>
    /// </summary>
    public sealed class SceneView : MonoBehaviour
    {
        // The size the letters are drawn at in the picture of the font, pixels.
        private const int LetterPixels = 64;

        private readonly List<Shown> _site = new List<Shown>();
        private readonly List<List<Shown>> _stations = new List<List<Shown>>();
        private readonly List<List<Body>> _bodies = new List<List<Body>>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<Transform> _puffs = new List<Transform>();
        private readonly List<(SceneSign Sign, Mesh Mesh)> _signs = new List<(SceneSign, Mesh)>();
        private readonly List<GameObject> _props = new List<GameObject>();
        private SceneLooks _looks = null!;
        private Texture2D? _spot;
        private Font? _font;

        /// <summary>The run it shows.</summary>
        public SceneRun Run { get; private set; } = null!;

        /// <summary>The props of the site that were found, in the file's order.</summary>
        public IReadOnlyList<GameObject> Props => _props;

        /// <summary>The number of meshes drawn (each has its own look and mover).</summary>
        public int MeshCount => _meshes.Count;

        /// <summary>The pieces that are drawn in these meshes.</summary>
        public int PieceCount { get; private set; }

        /// <summary>Builds the run under a new object "Scene".</summary>
        public static SceneView Build(SceneRun run, Transform? parent = null)
        {
            var root = new GameObject("Scene");
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            var view = root.AddComponent<SceneView>();
            view.Make(run);
            return view;
        }

        /// <summary>What is drawn of a station, or of the site with null: the object and its drawing, for tests.</summary>
        public IEnumerable<(SceneDrawing Drawing, GameObject Object)> Drawn(int? station) =>
            (station is { } i ? _stations[i] : _site).Select(s => (s.Drawing, s.Object));

        /// <summary>The colliders of a station with what the aim makes of them, for tests.</summary>
        public IEnumerable<(SceneBody Body, Collider Collider)> Colliders(int station) =>
            _bodies[station].Select(b => (b.What, b.Collider));

        /// <summary>Puts everything of a station where it is now: after the rules' <c>effect</c>, <c>climb</c> or an emergency's smoke.</summary>
        public void Refresh(int station)
        {
            foreach (var shown in _stations[station])
            {
                Place(shown);
            }
            foreach (var body in _bodies[station])
            {
                Place(body);
            }
            Physics.SyncTransforms();
        }

        private void Make(SceneRun run)
        {
            Run = run;
            _looks = new SceneLooks(run.File);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font.textureRebuilt += OnFontRebuilt;
            var shapes = new ShapeBook(run.File);
            var site = Holder("Site", transform);
            _site.Add(Show(SceneDrawing.Of(run.File, run.Site), shapes, site));
            var emergency = run.Game.EmergencyIndex;
            var cases = run.Game.Cases.Where((_, i) => i != emergency).Select(c => c.Id).ToList();
            Draw(SceneDrawing.Trench(run.File, cases, emergency >= 0 ? run.Game.Cases[emergency].Id : null), Holder("Trench covers", site));
            foreach (var body in SceneBody.Of(run.Site))
            {
                Place(Add(body, SceneAiming.Of(body, null), site));
            }
            BuildProps(site);
            for (var i = 0; i < run.Stations.Count; i++)
            {
                var station = run.Stations[i];
                var root = Holder($"Station {i + 1} {station.Case.Id}", transform);
                _stations.Add(SceneDrawing.Of(station).Select(d => Show(d, shapes, root)).ToList());
                _bodies.Add(SceneBody.Of(station).Select(b => Add(b, SceneAiming.Of(b, i), root)).ToList());
                Refresh(i);
            }
            WriteSigns();
        }

        private static Transform Holder(string name, Transform parent)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            return holder;
        }

        private Shown Show(SceneDrawing drawing, ShapeBook shapes, Transform parent)
        {
            var root = Holder(drawing.Name, parent);
            var shown = new Shown(drawing, root.gameObject, Draw(drawing.Meshes(shapes), root));
            foreach (var (shape, look, at) in drawing.Puffs(shapes))
            {
                var puff = Draw(new Dictionary<string, ShapeMesh> { [look] = shapes.Mesh(shape) }, root)[0].Renderer;
                puff.sharedMaterial = _looks.Smoke(look, Spot());
                puff.transform.localPosition = ToUnity(SceneAxes.Point(at));
                _puffs.Add(puff.transform);
            }
            foreach (var (sign, at) in drawing.Signs)
            {
                var mesh = new Mesh { name = $"Text {sign.Text}" };
                _meshes.Add(mesh);
                _signs.Add((sign, mesh));
                var text = Renderer("Text", root, mesh);
                text.shadowCastingMode = ShadowCastingMode.Off;
                text.sharedMaterial = _font != null ? _looks.Letters(sign.Ink, _font.material.mainTexture) : null;
                Put(text.transform, at);
            }
            PieceCount += drawing.Pieces;
            Place(shown);
            return shown;
        }

        private List<(string Look, MeshRenderer Renderer)> Draw(Dictionary<string, ShapeMesh> meshes, Transform parent) => meshes.Select(m =>
        {
            var mesh = ToMesh(m.Key, m.Value.InUnity());
            _meshes.Add(mesh);
            var renderer = Renderer(m.Key, parent, mesh);
            renderer.sharedMaterial = _looks.For(m.Key);
            renderer.shadowCastingMode = _looks.CastsShadow(m.Key) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return (m.Key, renderer);
        }).ToList();

        private static MeshRenderer Renderer(string name, Transform parent, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return go.AddComponent<MeshRenderer>();
        }

        private static Mesh ToMesh(string name, ShapeMesh shape)
        {
            var mesh = new Mesh { name = name };
            Fill(mesh, shape);
            mesh.RecalculateTangents(); // for the normal maps
            return mesh;
        }

        private static void Fill(Mesh mesh, ShapeMesh shape)
        {
            mesh.Clear();
            mesh.indexFormat = shape.Corners.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(shape.Corners.Select(c => ToUnity(c.At)).ToList());
            mesh.SetNormals(shape.Corners.Select(c => ToUnity(c.Normal)).ToList());
            mesh.SetUVs(0, shape.Corners.Select(c => new Vector2((float)c.U, (float)c.V)).ToList());
            mesh.SetTriangles(shape.Triangles.ToList(), 0);
            mesh.RecalculateBounds();
        }

        private static Body Add(SceneBody what, AimCandidate aim, Transform parent)
        {
            var go = Holder(what.Name, parent).gameObject;
            Collider collider = what.BallTarget != null ? go.AddComponent<SphereCollider>() : go.AddComponent<BoxCollider>();
            collider.isTrigger = what.Stops == null;
            if (what.Stops == SceneCollider.CameraOnly)
            {
                go.layer = AimRay.CameraOnlyLayer;
            }
            AimMarker.Add(go, aim);
            return new Body(what, collider);
        }

        private static void Place(Body body)
        {
            var go = body.Collider.gameObject;
            if (body.What.Box() is not { } box)
            {
                go.SetActive(false);
                return;
            }
            go.SetActive(true);
            Put(go.transform, box.Pose);
            if (body.Collider is SphereCollider ball)
            {
                ball.radius = (float)body.What.Radius;
            }
            else if (body.Collider is BoxCollider collider)
            {
                collider.size = ToUnity(box.Size);
            }
        }

        private void Place(Shown shown)
        {
            shown.Object.SetActive(shown.Drawing.Shown);
            Put(shown.Object.transform, shown.Drawing.Pose);
            foreach (var (look, renderer) in shown.Renderers)
            {
                renderer.sharedMaterial = _looks.For(shown.Drawing.Look ?? look);
            }
        }

        private static void Put(Transform what, ScenePose pose)
        {
            var there = SceneAxes.Pose(pose);
            what.localPosition = ToUnity(there.At);
            what.localRotation = new Quaternion((float)there.Turn.X, (float)there.Turn.Y, (float)there.Turn.Z, (float)there.Turn.W);
        }

        private static Vector3 ToUnity(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        private void BuildProps(Transform site)
        {
            var root = Holder("Props", site);
            foreach (var prop in Run.File.Site.Props)
            {
                var name = System.IO.Path.GetFileNameWithoutExtension(prop.File);
                var place = SiteBuilder.PlaceProp($"Props/{name}", root, prop.HeightM, halfTurn: true);
                if (place != null)
                {
                    Put(place.transform, prop.Pose);
                    _props.Add(place);
                }
            }
        }

        // A soft round spot: smoke has no edge.
        private Texture2D Spot()
        {
            if (_spot != null)
            {
                return _spot;
            }
            const int size = 64;
            _spot = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Smoke", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (var i = 0; i < pixels.Length; i++)
            {
                float x = (i % size + 0.5f) / size * 2 - 1, y = (i / size + 0.5f) / size * 2 - 1;
                var dense = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
                pixels[i] = new Color32(255, 255, 255, (byte)(255 * dense * dense * (3 - 2 * dense)));
            }
            _spot.SetPixels32(pixels);
            _spot.Apply();
            return _spot;
        }

        private void WriteSigns()
        {
            if (_font == null)
            {
                Debug.LogWarning("[Scene] no built-in font: the signs have no text");
                return;
            }
            // All letters first: asking for more later could move those already used.
            _font.RequestCharactersInTexture(string.Concat(_signs.Select(s => s.Sign.Text.Replace("\n", ""))), LetterPixels);
            foreach (var (sign, mesh) in _signs)
            {
                Fill(mesh, SignText.Letters(sign, LetterPixels, Letter).InUnity());
            }
        }

        private Glyph? Letter(char letter)
        {
            if (!_font!.GetCharacterInfo(letter, out var info, LetterPixels))
            {
                return null;
            }
            static Point2 At(Vector2 uv) => new Point2(uv.x, uv.y);
            return new Glyph(info.minX, info.maxX, info.minY, info.maxY, info.advance,
                new[] { At(info.uvBottomLeft), At(info.uvBottomRight), At(info.uvTopRight), At(info.uvTopLeft) });
        }

        // Unity made the picture of the font again (another text needed room): the letters are elsewhere in it now.
        private void OnFontRebuilt(Font font)
        {
            if (this == null)
            {
                Font.textureRebuilt -= OnFontRebuilt; // destroyed without OnDestroy (edit-mode tests)
                return;
            }
            if (font == _font)
            {
                WriteSigns();
            }
        }

        // The puffs of smoke face the camera: their front is +z in the file, so -z in Unity.
        private void LateUpdate()
        {
            var eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            foreach (var puff in _puffs)
            {
                if (puff.gameObject.activeInHierarchy)
                {
                    puff.rotation = eye.transform.rotation;
                }
            }
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            foreach (var mesh in _meshes)
            {
                SiteBuilder.DestroyNow(mesh);
            }
            foreach (var material in _looks != null ? _looks.Made : Enumerable.Empty<Material>())
            {
                SiteBuilder.DestroyNow(material);
            }
            SiteBuilder.DestroyNow(_spot);
        }

        private sealed class Shown
        {
            public Shown(SceneDrawing drawing, GameObject go, List<(string, MeshRenderer)> renderers)
            {
                Drawing = drawing;
                Object = go;
                Renderers = renderers;
            }

            public SceneDrawing Drawing { get; }

            public GameObject Object { get; }

            public List<(string Look, MeshRenderer Renderer)> Renderers { get; }
        }

        private sealed class Body
        {
            public Body(SceneBody what, Collider collider)
            {
                What = what;
                Collider = collider;
            }

            public SceneBody What { get; }

            public Collider Collider { get; }
        }
    }
}
