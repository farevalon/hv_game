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
    /// <para>What moves or glows by itself is in <see cref="SceneEffects"/> (T-417).</para>
    /// </summary>
    public sealed class SceneView : MonoBehaviour
    {
        // The size the letters are drawn at in the picture of the font, pixels.
        private const int LetterPixels = 64;

        /// <summary>The letters on the signs: the panels' font (T-482), the same on every computer.</summary>
        private const string SignFont = "Fonts/HvTrainerSans-OnDarkBold";

        // BOLD_WIDER_EM of scripts/unity_font.py.
        private const double BoldWiderEm = 0.0125;

        // The dirt lies this far before the surface: less would flicker in the distance.
        private const double DirtLiftM = 0.002;

        private readonly List<Shown> _site = new List<Shown>();
        private readonly List<List<Shown>> _stations = new List<List<Shown>>();
        private readonly List<List<Body>> _bodies = new List<List<Body>>();
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private readonly List<(SceneSign Sign, Mesh Mesh)> _signs = new List<(SceneSign, Mesh)>();
        private readonly List<GameObject> _props = new List<GameObject>();
        private SceneLooks _looks = null!;
        private SceneCards _cards = null!;
        private WeatherGround _ground = null!;
        private Font? _font;
        private RenderTexture? _letters;

        /// <summary>The run it shows.</summary>
        public SceneRun Run { get; private set; } = null!;

        /// <summary>What moves or glows by itself.</summary>
        public SceneEffects Effects { get; private set; } = null!;

        /// <summary>The land outside the fence.</summary>
        public LandView Land { get; private set; } = null!;

        /// <summary>Sky, sun and haze.</summary>
        public SceneAtmosphere Atmosphere { get; private set; } = null!;

        /// <summary>The volcano on the horizon.</summary>
        public VolcanoView Volcano { get; private set; } = null!;

        /// <summary>The pictures that threads paint are in the scene: the sky, what mirrors it, the volcano and the plants (T-570).</summary>
        internal bool Painted => Atmosphere.Painted && Atmosphere.Mirrors && Volcano.Painted && Land.Painted;

        /// <summary>The thermographic camera's picture of it all.</summary>
        public HeatView Heat { get; private set; } = null!;

        /// <summary>The rain, snow or ash in the air, or null.</summary>
        public FallingView? Falling { get; private set; }

        /// <summary>The film of volcanic ash or the snow on the equipment, or null in a run without either.</summary>
        internal WeatherFilm? Film { get; private set; }

        /// <summary>The shimmering air, or null in a weather without it.</summary>
        internal ShimmerView? Shimmer { get; private set; }

        /// <summary>The thunderstorm with the van, or null in a run without one.</summary>
        public StormView? Storm { get; private set; }

        /// <summary>The yellow line on the ground.</summary>
        public GameObject RouteLine { get; private set; } = null!;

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

        /// <summary>The seconds of this frame for what moves in the scene: none while the play stands still, as fire and smoke do.</summary>
        internal static float PlaySeconds => GameRunner.Current is { Running: false } ? 0 : Time.deltaTime;

        /// <summary>
        /// For the benchmark: draws a feature of <see cref="BenchmarkPlan"/> or not. "heat" only stops the picture; who holds the camera is the caller's matter.
        /// </summary>
        internal void Draw(string feature, bool on)
        {
            static void Set(GameObject? thing, bool on)
            {
                if (thing != null)
                {
                    thing.SetActive(on);
                }
            }
            switch (feature)
            {
                case "surroundings":
                    Set(Land.gameObject, on);
                    break;
                case "volcano":
                    Set(Volcano.gameObject, on);
                    break;
                case "weather":
                    Set(Falling != null ? Falling.gameObject : null, on);
                    break;
                case "ash" when Film is { Snow: false }:
                case "snow" when Film is { Snow: true }:
                    Film.Shown = on;
                    Land.Covered = on;
                    Set(_ground.Drawn, on);
                    break;
                case "shimmer":
                    if (Shimmer != null)
                    {
                        Shimmer.Shown = on;
                    }
                    break;
                case "storm":
                    Set(Storm != null ? Storm.gameObject : null, on);
                    break;
                case "heat":
                    Heat.Enabled = on;
                    break;
            }
        }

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
            Effects.Refresh(station);
            if (Atmosphere != null) // not while the scene is still being built
            {
                Atmosphere.Shade(Run);
            }
            Physics.SyncTransforms();
        }

        private void Make(SceneRun run)
        {
            Run = run;
            var air = SceneData.Atmosphere.Of(run.Game.Weather?.Id, run.File.Light); // of a storm: the look after it
            var storm = run.Game.StormPhase is { } phase && phase != "passed";
            var roof = GroundRoof.Of(run.Stations);
            _looks = new SceneLooks(run.File, air);
            _ground = new WeatherGround(air, _looks, GroundLook.ClearSpots(run.File.Site.Gate, run.Game.Stations), roof);
            _cards = new SceneCards(_looks);
            _font = Resources.Load<Font>(SignFont);
            Font.textureRebuilt += OnFontRebuilt;
            var shapes = new ShapeBook(run.File);
            Heat = HeatView.Build(run.File, run.Game.Weather?.Id, _looks, shapes, transform);
            Heat.Falls = () => !run.Game.WeatherStopped;
            var site = Holder("Site", transform);
            _site.Add(Show(SceneDrawing.Of(run.File, run.Site), shapes, site));
            var line = Show(SceneDrawing.RouteLine(run.Site), shapes, site);
            _site.Add(line);
            RouteLine = line.Object;
            var emergency = run.Game.EmergencyIndex;
            var cases = run.Game.Cases.Where((_, i) => i != emergency).Select(c => c.Id).ToList();
            var trench = SceneDrawing.Trench(run.File, cases, emergency >= 0 ? run.Game.Cases[emergency].Id : null);
            Draw(trench, Holder("Trench covers", site));
            _ground.Add(run.File, trench, ScenePose.Origin);
            Heat.Add(trench.Values, HeatKind.Concrete);
            foreach (var body in SceneBody.Of(run.Site))
            {
                Place(Add(body, SceneAiming.Of(body, null), site));
            }
            BuildProps(site);
            Heat.Land = Land = LandView.Build(run.File, _looks, transform, air, _ground, Heat);
            Effects = SceneEffects.Build(run, _looks, _cards, transform);
            Heat.Overheats = () => Effects.Emergency.Overheats;
            for (var i = 0; i < run.Stations.Count; i++)
            {
                var station = run.Stations[i];
                var root = Holder($"Station {i + 1} {station.Case.Id}", transform);
                _stations.Add(SceneDrawing.Of(station).Select(d => Show(d, shapes, root, i)).ToList());
                _bodies.Add(SceneBody.Of(station).Select(b => Add(b, SceneAiming.Of(b, i), root)).ToList());
                Refresh(i);
            }
            Heat.AddLiving(Effects, run.Stations.Count); // the kiosk's smoke came with its station
            WriteSigns();
            Atmosphere = SceneAtmosphere.Build(storm ? SceneData.Atmosphere.Storm("distant", run.File.Light) : air, run, _looks, transform);
            Heat.Volcano = Volcano = VolcanoView.Build(Atmosphere, air, _looks, transform);
            _ground.Draw(transform);
            Film = WeatherFilm.Build(this, air, _looks, shapes, transform);
            if (Film is { Snow: true } snow)
            {
                Heat.SnowOn = snow.On;
            }
            Shimmer = ShimmerView.Build(air, run.File.Layout.AreaM / 2, _looks, transform);
            Falling = FallingView.Build(this, storm ? SceneData.Atmosphere.Storm("near", run.File.Light) : air, roof, _looks, transform, storm);
            if (run.Game.Shelter is { } shelter)
            {
                var body = SceneBody.Of(shelter);
                Place(Add(body, SceneAiming.Of(body, null), site));
                Storm = StormView.Build(this, shelter, _looks, transform);
            }
            Atmosphere.Cast(transform, _looks);
        }

        /// <summary>How wet the ground is, as a share of the weather's look (T-450).</summary>
        internal void Soak(double share)
        {
            _looks.Soak(share);
            _ground.Soak(share);
        }

        internal static Transform Holder(string name, Transform parent)
        {
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            return holder;
        }

        private Shown Show(SceneDrawing drawing, ShapeBook shapes, Transform parent, int? station = null)
        {
            var root = Holder(drawing.Name, parent);
            var meshes = drawing.Meshes(shapes);
            var shown = new Shown(drawing, root.gameObject, Draw(meshes, root));
            if (drawing.OnGround)
            {
                Soil(meshes, root);
                _ground.Add(Run.File, meshes, drawing.Pose);
            }
            // The file's puffs are one in the other; the game lets smoke of their look rise from there.
            var puffs = drawing.Puffs(shapes).ToList();
            if (puffs.Count > 0)
            {
                Effects.Emergency.Rise(root, _looks.ColourOf(puffs[0].Look), puffs.Max(p => ((PuffShape)Run.File.Shapes[p.Shape]).Size));
            }
            foreach (var (sign, at) in drawing.Signs)
            {
                var mesh = new Mesh { name = $"Text {sign.Text}" };
                _meshes.Add(mesh);
                _signs.Add((sign, mesh));
                var text = Renderer("Text", root, mesh);
                text.shadowCastingMode = ShadowCastingMode.Off;
                text.sharedMaterial = _font != null ? _looks.Letters(sign.Ink, _font.material.mainTexture) : null; // see CopyLetters
                Put(text.transform, at);
            }
            Heat.Add(drawing, root, station);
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

        // Rain splashes dirt at the foot of steel.
        private void Soil(Dictionary<string, ShapeMesh> meshes, Transform parent)
        {
            foreach (var skins in meshes.Select(m => (Dirt: _looks.DirtOn(m.Key), Mesh: m.Value)).Where(m => m.Dirt != null).GroupBy(m => m.Dirt!, m => m.Mesh))
            {
                var all = new ShapeMesh();
                foreach (var mesh in skins)
                {
                    all.Add(mesh.Foot(SurfacePictures.DirtTopM, DirtLiftM), ScenePose.Origin);
                }
                if (all.Triangles.Count > 0)
                {
                    var made = ToMesh("Dirt", all.InUnity());
                    _meshes.Add(made);
                    var renderer = Renderer("Dirt", parent, made);
                    renderer.sharedMaterial = skins.Key;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        internal static MeshRenderer Renderer(string name, Transform parent, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            return go.AddComponent<MeshRenderer>();
        }

        internal static Mesh ToMesh(string name, ShapeMesh shape)
        {
            var mesh = new Mesh { name = name };
            Fill(mesh, shape);
            mesh.RecalculateTangents(); // for the normal maps
            return mesh;
        }

        internal static Mesh ToMesh(string name, LandMesh shape)
        {
            static Vector3 Of(System.Numerics.Vector3 p) => new Vector3(p.X, p.Y, p.Z);
            var mesh = new Mesh { name = name, indexFormat = shape.Points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(shape.Points.Select(Of).ToList());
            mesh.SetNormals(shape.Normals.Select(Of).ToList());
            mesh.SetUVs(0, shape.Uvs.Select(uv => new Vector2(uv.X, uv.Y)).ToList());
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateBounds();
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

        internal static void Put(Transform what, ScenePose pose)
        {
            var there = SceneAxes.Pose(pose);
            what.localPosition = ToUnity(there.At);
            what.localRotation = new Quaternion((float)there.Turn.X, (float)there.Turn.Y, (float)there.Turn.Z, (float)there.Turn.W);
        }

        internal static Vector3 ToUnity(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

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
                    Heat.Add(place, HeatKind.Unloaded);
                }
            }
        }

        private void WriteSigns()
        {
            if (_font == null)
            {
                Debug.LogWarning("[Scene] the font Resources/" + SignFont + " is missing: the signs have no text");
                return;
            }
            // All letters first: asking for more later could move those already used.
            _font.RequestCharactersInTexture(string.Concat(_signs.Select(s => s.Sign.Text.Replace("\n", ""))), LetterPixels, FontStyle.Normal);
            foreach (var (sign, mesh) in _signs)
            {
                Fill(mesh, SignText.Letters(sign, LetterPixels, Letter).InUnity());
            }
            CopyLetters();
        }

        // Unity's picture of the font has no smaller sizes, so distant letters break up. The signs use a copy that has them.
        private void CopyLetters()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return;
            }
            var font = _font!.material.mainTexture;
            SiteBuilder.DestroyNow(_letters);
            _letters = new RenderTexture(font.width, font.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Letters",
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            Graphics.Blit(font, _letters);
            foreach (var ink in _signs.Select(s => s.Sign.Ink).Distinct())
            {
                _looks.Letters(ink, font)!.mainTexture = _letters;
            }
        }

        private Glyph? Letter(char letter)
        {
            if (!_font!.GetCharacterInfo(letter, out var info, LetterPixels, FontStyle.Normal))
            {
                return null;
            }
            static Point2 At(Vector2 uv) => new Point2(uv.x, uv.y);
            // Version 3 makes these letters bold with a rim, which leaves them as far apart as regular ones.
            const double wider = BoldWiderEm * LetterPixels;
            return new Glyph(info.minX - wider / 2, info.maxX - wider / 2, info.minY, info.maxY, info.advance - wider,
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

        private void OnDestroy()
        {
            Font.textureRebuilt -= OnFontRebuilt;
            foreach (var mesh in _meshes)
            {
                SiteBuilder.DestroyNow(mesh);
            }
            _looks?.Dispose();
            _ground?.Dispose();
            SiteBuilder.DestroyNow(_letters);
            _cards.Dispose();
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
