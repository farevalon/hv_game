#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HvGame.Game
{
    /// <summary>
    /// The thermographic camera's picture of the whole site (T-445, version 3's HeatView): a second, small camera sees only the <see cref="Layer"/>. There every
    /// drawn thing has a twin of its shape that carries its temperature (<see cref="HeatMesh"/>, <see cref="HeatTable"/>) and shows it in the iron palette
    /// (<see cref="HeatScale"/>). It draws only in frames in which somebody looks through the camera (<see cref="Look"/>). For the eye only: no rule,
    /// collider, light or shadow; the player's own body, which holds the camera, is not in it. Twins are made from the scene's data, or
    /// for things that the data does not draw named one by one, never by going through the scene: a twin never gets one of its own.
    /// </summary>
    [DefaultExecutionOrder(-150)] // it stops its camera before the panels ask for a picture of this frame
    public sealed class HeatView : MonoBehaviour
    {
        /// <summary>The layer of the twins: every other camera must leave it out (<see cref="Leave"/>).</summary>
        public const int Layer = 20;

        /// <summary>The name of a twin.</summary>
        public const string Twin = "Heat";

        private const float Settle = 1.5f, OwnPerSecond = 5, OverSeconds = 3; // the veil goes, the scale changes, the oil gets hot
        private const float Near = 0.05f, Far = 260;
        private const int FirstFrames = 3; // drawn behind the start screen's last picture, so that the programs are built

        private enum Solid { Corners, Whole, Leaves, Picture }

        private enum Clear { Fence, Smoke, Flame, Volcano, Falling }

        private static readonly int KindId = Shader.PropertyToID("_Kind"), KelvinId = Shader.PropertyToID("_Kelvin"), CutoffId = Shader.PropertyToID("_Cutoff"), SweptId = Shader.PropertyToID("_Swept"),
            RiseId = Shader.PropertyToID("_Rise"), DenseId = Shader.PropertyToID("_Dense"), CullId = Shader.PropertyToID("_Cull"), ZTestId = Shader.PropertyToID("_ZTest"),
            BaseMapId = Shader.PropertyToID("_BaseMap"), HeatMapId = Shader.PropertyToID("_HeatMap"), PaletteId = Shader.PropertyToID("_HeatPalette"),
            PatchesId = Shader.PropertyToID("_HeatPatches"), EndsId = Shader.PropertyToID("_HeatEnds"), OwnEndsId = Shader.PropertyToID("_HeatOwnEnds"),
            AirId = Shader.PropertyToID("_HeatAir"), ExtraId = Shader.PropertyToID("_HeatExtra"), FallingId = Shader.PropertyToID("_HeatFalling");

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly Dictionary<HeatKind, Material?> _whole = new Dictionary<HeatKind, Material?>();
        private readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
        private readonly List<Renderer> _leaves = new List<Renderer>();
        private readonly Dictionary<int, Material?> _snowy = new Dictionary<int, Material?>(); // by station, only in snow
        private SceneFile _scene = null!;
        private SceneLooks _looks = null!;
        private HeatWeather _weather = null!;
        private ShapeBook _shapes = null!;
        private Material? _solid, _fence;
        private Texture2D _palette = null!, _patches = null!;
        private Camera _camera = null!;
        private Transform _air = null!;
        private RenderTexture? _picture;
        private int _looked = -2; // the frame in which somebody last looked through the camera
        private Vector2 _ownEnds = new Vector2(0, 80);
        private float _clock, _veil, _own, _over;
        private bool _ownWanted, _volcano, _begun;
        private int _frames;

        /// <summary>The rain or snow falls now.</summary>
        internal Func<bool> Falls { get; set; } = () => false;

        /// <summary>The oil alarm of E01 runs: the tank and its radiators are hotter.</summary>
        internal Func<bool> Overheats { get; set; } = () => false;

        /// <summary>An active thunderstorm: how much it rains and how wet the ground is, each 0-1; null in a run without one.</summary>
        internal Func<(double Rain, double Wet)>? Storm { get; set; }

        /// <summary>How much snow lies on a station's housings, 0-1 (<see cref="WeatherFilm.On"/>); only used in snow.</summary>
        internal Func<int, float> SnowOn { get; set; } = _ => 1;

        /// <summary>Where the plants' picture comes from.</summary>
        internal LandView? Land { get; set; }

        /// <summary>Where the volcano's picture comes from.</summary>
        internal VolcanoView? Volcano { get; set; }

        /// <summary>The picture, or null before the first <see cref="Look"/> and without a graphics card.</summary>
        public RenderTexture? Picture => _picture;

        /// <summary>The falling water hides everything.</summary>
        public bool Veiled => Hides && _veil > 0.5f;

        /// <summary>Its camera draws in this frame.</summary>
        public bool Drawing => _camera.enabled;

        /// <summary>How much of the oil alarm the tank shows, 0-1.</summary>
        internal float Overheat => _over;

        /// <summary>The number of twins.</summary>
        public int Twins { get; private set; }

        private bool Hides => _weather.Veil || Storm != null;

        private float Falling() => !Falls() ? 0 : Storm != null ? (float)_weather.InRain(Storm().Rain).Veil : 1;

        /// <summary>An empty picture for a run in the weather <paramref name="weather"/> under a new object "Heat view".</summary>
        internal static HeatView Build(SceneFile scene, string? weather, SceneLooks looks, ShapeBook shapes, Transform parent)
        {
            var view = SceneView.Holder("Heat view", parent).gameObject.AddComponent<HeatView>();
            view.Make(scene, HeatWeather.Of(weather), looks, shapes);
            return view;
        }

        /// <summary>Keeps the twins out of what <paramref name="camera"/> shows.</summary>
        public static void Leave(Camera camera) => camera.cullingMask &= ~(1 << Layer);

        private void Make(SceneFile scene, HeatWeather weather, SceneLooks looks, ShapeBook shapes)
        {
            (_scene, _weather, _looks, _shapes) = (scene, weather, looks, shapes);
            _palette = Texture("Iron", 256, 1, TextureFormat.RGB24, false, TextureWrapMode.Clamp,
                Enumerable.Range(0, 256).SelectMany(i => ViewfinderModel.ColourAt(i / 255.0)).ToArray());
            _patches = Texture("Patches", GroundLook.PatchSide, GroundLook.PatchSide, TextureFormat.R8, true, TextureWrapMode.Repeat, GroundLook.PatchPicture());
            _solid = Of("Heat", Solid.Corners);
            _fence = Of("Heat of the fence", Clear.Fence);
            if (_fence != null)
            {
                _fence.SetFloat(CullId, (float)CullMode.Back);
                _fence.mainTexture = Wires();
                _fence.mainTextureScale = Vector2.one * (float)(1 / _scene.Looks.Values.First(l => l.Surface == SceneSurface.ChainLink).TileM!.Value);
            }
            _camera = SceneView.Holder("Camera", transform).gameObject.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.cullingMask = 1 << Layer;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            var sky = ViewfinderModel.ColourAt(HeatScale.Share(weather.SkyK));
            _camera.backgroundColor = new Color32(sky[0], sky[1], sky[2], 255);
            (_camera.nearClipPlane, _camera.farClipPlane) = (Near, Far);
            (_camera.allowHDR, _camera.useOcclusionCulling) = (false, false);
            _camera.depth = -10; // before the game's own, whose panels show the picture
            var more = _camera.GetUniversalAdditionalCameraData();
            (more.renderShadows, more.renderPostProcessing) = (false, false);
            (more.requiresColorOption, more.requiresDepthOption) = (CameraOverrideOption.Off, CameraOverrideOption.Off);
            _camera.transform.SetPositionAndRotation(new Vector3(0, 12, -16), Quaternion.Euler(34, 0, 0));
            var falling = Of("Heat of the rain", Clear.Falling);
            if (falling != null)
            {
                falling.SetFloat(ZTestId, (float)CompareFunction.Always);
                falling.renderQueue += 100;
            }
            var quad = new Mesh { name = "Air" };
            quad.SetVertices(new List<Vector3> { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) });
            quad.SetNormals(Enumerable.Repeat(Vector3.back, 4).ToList());
            quad.SetUVs(0, new List<Vector2> { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });
            quad.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
            quad.RecalculateBounds();
            _made.Add(quad);
            _air = Show(_camera.transform, quad, falling).transform;
            _air.localPosition = Vector3.forward;
        }

        // ---- The twins -------------------------------------------------------------------------------------------

        /// <summary>The twin of <paramref name="drawing"/>, which moves and hides with its object <paramref name="there"/>. <paramref name="station"/>: its number in the route, so that its
        /// housings show their own temperature when their snow is wiped off.</summary>
        internal void Add(SceneDrawing drawing, Transform there, int? station = null)
        {
            var (solid, fence) = drawing.Heat(_shapes, _scene, _weather);
            var look = _solid;
            if (station is { } number && _weather.Covered && !_snowy.TryGetValue(number, out look))
            {
                look = _snowy[number] = Of($"Heat of station {number + 1}", Solid.Corners);
            }
            Show(there, solid, look);
            Show(there, fence, _fence);
        }

        /// <summary>Pieces in the world that are all of one kind: the covers of the cable trench.</summary>
        internal void Add(IEnumerable<ShapeMesh> meshes, HeatKind kind)
        {
            var heat = new HeatMesh(_weather, _scene.Light.ToSun);
            foreach (var mesh in meshes)
            {
                heat.Add(mesh, ScenePose.Origin, ScenePose.Origin, ScenePose.Origin, new SceneHeat(kind));
            }
            Show(transform, heat, _solid);
        }

        /// <summary>A model file, all of one kind.</summary>
        internal void Add(GameObject model, HeatKind kind)
        {
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.gameObject.layer != Layer && f.sharedMesh != null).ToList())
            {
                Show(filter.transform, filter.sharedMesh, Whole(kind), filter.sharedMesh.subMeshCount);
            }
        }

        /// <summary>The land, whose plants are cut out with their picture once it is painted.</summary>
        internal void AddLand(Land land, Mesh grass, IEnumerable<Mesh> plants, Point3 toSun)
        {
            Show(transform, land.Heat(_weather, toSun), _solid);
            Show(transform, grass, Whole(HeatKind.Plants));
            var leaves = Of("Heat of the leaves", Solid.Leaves);
            if (leaves != null)
            {
                leaves.SetFloat(KelvinId, Kelvin(HeatKind.Plants));
                leaves.SetFloat(CutoffId, (float)PlantPictures.Threshold);
            }
            foreach (var mesh in plants)
            {
                var twin = Show(transform, mesh, leaves);
                twin.enabled = false;
                _leaves.Add(twin);
            }
        }

        /// <summary>The fires, the smoke of an emergency and the casualty.</summary>
        internal void AddLiving(SceneEffects effects, int stations)
        {
            for (var i = 0; i < stations; i++)
            {
                if (effects.Fire(i) is { } fire)
                {
                    var (flames, smoke) = fire.Cards;
                    foreach (var card in flames)
                    {
                        AddFlame(card);
                    }
                    AddSmoke(smoke, HeatKind.HotSmoke, fire.SmokeRise);
                }
                if (effects.Casualty(i)?.Worker is { } worker)
                {
                    AddPerson(worker);
                }
            }
            AddSmoke(effects.Emergency.Cards, HeatKind.Smoke, (0, 1));
        }

        // As hot as the scale goes, in the shape of the flame's own picture.
        private void AddFlame(SceneCards.Card card)
        {
            var twin = card.Twin = Show(card.Renderer.transform, card.Renderer.GetComponent<MeshFilter>().sharedMesh, Of("Heat of a flame", Clear.Flame));
            if (twin.sharedMaterial != null && card.Material != null)
            {
                twin.sharedMaterial.mainTexture = card.Material.mainTexture;
            }
            twin.enabled = card.Shown;
        }

        private void AddSmoke(IEnumerable<SceneCards.Card> cards, HeatKind kind, (float From, float Rise) rise)
        {
            Material? look = null;
            foreach (var card in cards)
            {
                if (look == null && (look = Of($"Heat of {kind}", Clear.Smoke)) != null)
                {
                    var row = HeatTable.Rows[kind];
                    look.SetVector(KelvinId, new Vector4((float)row.Bottom, (float)row.Top));
                    look.SetVector(RiseId, new Vector4(rise.From, rise.Rise));
                }
                var twin = Show(card.Renderer.transform, card.Renderer.GetComponent<MeshFilter>().sharedMesh, look);
                twin.enabled = card.Shown;
                card.Twin = twin;
                var dense = new MaterialPropertyBlock();
                card.Faded = opacity =>
                {
                    dense.SetFloat(DenseId, opacity);
                    twin.SetPropertyBlock(dense);
                };
            }
        }

        // The same meshes on the same bones. They are bent only while they are seen, as that costs time on every frame.
        private void AddPerson(WorkerFigure worker)
        {
            foreach (var (skin, finishes) in worker.Finishes)
            {
                if (!skin.enabled)
                {
                    continue; // its part is in another one's mesh
                }
                var twin = Child(transform).AddComponent<SkinnedMeshRenderer>();
                (twin.sharedMesh, twin.bones, twin.rootBone) = (skin.sharedMesh, skin.bones, skin.rootBone);
                twin.updateWhenOffscreen = true;
                twin.sharedMaterials = finishes.Select(f => Whole(f is WorkerFinish.Skin or WorkerFinish.Face ? HeatKind.Skin
                    : f == WorkerFinish.Plastic ? HeatKind.ArcSuit : HeatKind.Clothing)!).ToArray();
                Quiet(twin);
                twin.enabled = false;
                _skins.Add(twin);
            }
        }

        /// <summary>A picture that is itself one of temperatures (C06), as it is.</summary>
        internal void AddPicture(Renderer shown, Texture picture)
        {
            var look = Of("Heat picture", Solid.Picture);
            if (look != null)
            {
                look.mainTexture = picture;
            }
            Show(shown.transform, shown.GetComponent<MeshFilter>().sharedMesh, look);
        }

        private void AddVolcano(Mesh screen, Texture picture, Texture? heat)
        {
            var air = Volcano!.Air;
            var look = Of("Heat of the volcano", Clear.Volcano);
            if (look != null)
            {
                look.SetTexture(BaseMapId, picture);
                look.SetTexture(HeatMapId, heat);
                look.SetVector(KelvinId, new Vector4((float)HeatTable.MountainK, heat != null ? (float)(HeatTable.LavaK * air.VolcanoGlow) : 0));
                look.SetFloat(DenseId, (float)((1 - air.VolcanoGone) * (1 - air.VolcanoHaze)));
                look.renderQueue -= 10; // behind smoke and fence
            }
            Show(transform, screen, look);
        }

        private GameObject Child(Transform there)
        {
            var go = SceneView.Holder(Twin, there).gameObject;
            go.layer = Layer;
            Twins++;
            return go;
        }

        private static void Quiet(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            (renderer.lightProbeUsage, renderer.reflectionProbeUsage) = (LightProbeUsage.Off, ReflectionProbeUsage.Off);
        }

        private MeshRenderer Show(Transform there, Mesh mesh, Material? material, int submeshes = 1)
        {
            var go = Child(there);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = Enumerable.Repeat(material!, submeshes).ToArray();
            Quiet(renderer);
            return renderer;
        }

        private void Show(Transform there, HeatMesh heat, Material? material)
        {
            if (heat.Triangles.Count == 0)
            {
                return;
            }
            static Vector3 Of(System.Numerics.Vector3 p) => new Vector3(p.X, p.Y, p.Z);
            static Vector2 Pair(System.Numerics.Vector2 p) => new Vector2(p.X, p.Y);
            var mesh = new Mesh { name = Twin, indexFormat = heat.Points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(heat.Points.ConvertAll(Of));
            mesh.SetNormals(heat.Normals.ConvertAll(Of));
            mesh.SetUVs(0, heat.Heat.ConvertAll(Pair));
            mesh.SetUVs(1, heat.More.ConvertAll(Pair));
            mesh.SetTriangles(heat.Triangles, 0);
            mesh.RecalculateBounds();
            _made.Add(mesh);
            Show(there, mesh, material);
        }

        /// <summary>It draws when somebody looks through the camera (<c>--benchmark --off=heat</c>).</summary>
        internal bool Enabled { get; set; } = true;

        // ---- The picture -----------------------------------------------------------------------------------------

        /// <summary>
        /// Draws this frame's picture: the middle part of the view of <paramref name="eye"/> with the vertical field of view <paramref name="fovDeg"/> and
        /// <paramref name="aspect"/>, as <see cref="ViewfinderModel.Project"/> has it. <paramref name="own"/>: the ends of a station's own scale, K over the air, or null.
        /// </summary>
        public void Look(Transform eye, float fovDeg, float aspect, (double From, double To)? own)
        {
            if (!Enabled)
            {
                return;
            }
            _ownWanted = own != null;
            if (own is { } ends)
            {
                _ownEnds = new Vector2((float)ends.From, (float)ends.To);
            }
            _looked = Time.frameCount;
            Aim(eye.position, eye.rotation, (float)ViewfinderModel.HeatFovDeg(fovDeg, aspect));
        }

        /// <summary>
        /// Draws the panel's picture at once, if somebody looks through the camera: without a window the renderer draws no camera by itself, and the panel stayed
        /// black in the pictures of <see cref="DesktopPlaythrough"/> (T-463). In a headset it has its turn only once in some frames. False if the renderer cannot.
        /// </summary>
        internal bool DrawPanelNow()
        {
            if (_picture == null || Time.frameCount - _looked > (Headset.Is ? XrBoards.PlayFrames : 1))
            {
                return true;
            }
            foreach (var skin in _skins)
            {
                skin.enabled = true;
            }
            return CameraPicture.Draw(_camera, _picture);
        }

        /// <summary>Draws into <paramref name="target"/> at once what the camera of the picture mode sees (<see cref="SceneShots"/>); false if the renderer cannot.</summary>
        internal bool DrawNow(Transform eye, float fovDeg, RenderTexture target)
        {
            _ownWanted = false;
            Aim(eye.position, eye.rotation, fovDeg);
            return CameraPicture.Draw(_camera, target);
        }

        private void Aim(Vector3 from, Quaternion turn, float fovDeg)
        {
            if (!CameraPicture.CanDraw)
            {
                return;
            }
            Fit();
            _camera.transform.SetPositionAndRotation(from, turn);
            _camera.fieldOfView = fovDeg;
            _camera.aspect = (float)ViewfinderModel.ImageWidth / ViewfinderModel.Height;
            var half = Mathf.Tan(fovDeg * Mathf.Deg2Rad / 2) * 1.01f;
            _air.localScale = new Vector3(half * _camera.aspect, half, 1);
            Use();
            _camera.enabled = true;
            foreach (var skin in _skins)
            {
                skin.enabled = true;
            }
        }

        // The renderer draws every camera at its share of the size (the game's 3D resolution), so the texture is larger by as much.
        private void Fit()
        {
            var quality = SceneQuality.Current;
            var share = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline ? Mathf.Clamp(pipeline.renderScale, 0.25f, 1) : 1;
            var rows = Mathf.RoundToInt(quality.HeatRows / share);
            var samples = quality.Msaa > 1 ? 2 : 1;
            if (_picture != null && _picture.height == rows && _picture.antiAliasing == samples)
            {
                return;
            }
            Drop();
            _picture = new RenderTexture(Mathf.RoundToInt((float)rows * ViewfinderModel.ImageWidth / ViewfinderModel.Height), rows, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Heat",
                antiAliasing = samples,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _camera.targetTexture = _picture;
        }

        private void Drop()
        {
            if (_picture != null)
            {
                _camera.targetTexture = null;
                _picture.Release();
                SiteBuilder.DestroyNow(_picture);
                _picture = null;
            }
        }

        private void Update()
        {
            Tick(SceneView.PlaySeconds);
            if (_frames < FirstFrames)
            {
                _frames++;
                Aim(_camera.transform.position, _camera.transform.rotation, 60);
            }
        }

        /// <summary>One frame: nobody has looked through the camera yet. Tests call it.</summary>
        internal void Tick(float dt)
        {
            _camera.enabled = false;
            foreach (var skin in _skins)
            {
                skin.enabled = false;
            }
            _veil = _begun ? Mathf.MoveTowards(_veil, Falling(), dt / Settle) : Falling();
            _begun = true;
            _own = Mathf.MoveTowards(_own, _ownWanted ? 1 : 0, dt * OwnPerSecond);
            _over = Mathf.MoveTowards(_over, Overheats() ? 1 : 0, dt / OverSeconds);
            _clock = (_clock + dt) % 600;
            foreach (var (station, look) in _snowy)
            {
                look?.SetFloat(SweptId, 1 - SnowOn(station));
            }
            if (_leaves.Count > 0 && Land?.Leaves is { } picture)
            {
                foreach (var twin in _leaves)
                {
                    if (twin.sharedMaterial != null)
                    {
                        twin.sharedMaterial.mainTexture = picture;
                        twin.enabled = true;
                    }
                }
                _leaves.Clear();
            }
            if (!_volcano && Volcano?.Seen is { } seen)
            {
                _volcano = true;
                AddVolcano(seen.Screen, seen.Picture, seen.Heat);
            }
        }

        // The values of the whole picture.
        private void Use()
        {
            var storm = Storm?.Invoke();
            var (from, to) = storm is { } now ? _weather.InRain(now.Rain).Air : _weather.Air;
            Shader.SetGlobalTexture(PaletteId, _palette);
            Shader.SetGlobalTexture(PatchesId, _patches);
            Shader.SetGlobalVector(EndsId, new Vector4((float)HeatScale.LowK, (float)HeatScale.HighK, (float)HeatScale.StretchK, _own));
            Shader.SetGlobalVector(OwnEndsId, _ownEnds);
            Shader.SetGlobalVector(AirId, new Vector4((float)from, (float)to, (float)Math.Max(_weather.SkyK, HeatTable.MountainK)));
            Shader.SetGlobalVector(ExtraId, new Vector4(_over, storm is { } wet ? 1 - (float)wet.Wet : 0));
            Shader.SetGlobalVector(FallingId, new Vector4(_clock, Hides ? _veil : 0, _weather.Flecks ? _veil : 0));
        }

        // ---- Materials and pictures ------------------------------------------------------------------------------

        private Material? Of(string name, Solid kind) => Of(name, SceneLooks.HeatResource, (float)kind);

        private Material? Of(string name, Clear kind) => Of(name, SceneLooks.HeatSeeThroughResource, (float)kind);

        private Material? Of(string name, string resource, float kind)
        {
            var material = _looks.Own(name, resource);
            if (material != null)
            {
                material.SetFloat(KindId, kind);
            }
            return material;
        }

        private float Kelvin(HeatKind kind) => (float)HeatTable.Kelvin(new SceneHeat(kind), 0, _weather);

        private Material? Whole(HeatKind kind)
        {
            if (!_whole.TryGetValue(kind, out var material))
            {
                material = _whole[kind] = Of($"Heat of {kind}", Solid.Whole);
                if (material != null)
                {
                    material.SetFloat(KelvinId, Kelvin(kind));
                }
            }
            return material;
        }

        private Texture2D Texture(string name, int width, int height, TextureFormat format, bool plain, TextureWrapMode wrap, byte[] pixels)
        {
            var texture = new Texture2D(width, height, format, plain, plain) { name = $"Heat {name}", wrapMode = wrap }; // numbers have smaller sizes and are not sRGB
            texture.SetPixelData(pixels, 0);
            texture.Apply(plain, true);
            _made.Add(texture);
            return texture;
        }

        // As SceneSurfaces.Fence, without the correction for the tone mapping, which this picture does not have.
        private Texture2D Wires()
        {
            var size = SurfacePictures.WireSize;
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Heat wires", anisoLevel = 8 };
            var wires = SurfacePictures.Wires();
            for (var level = 0; level < picture.mipmapCount; level++)
            {
                var at = level;
                picture.SetPixels32(Array.ConvertAll(wires, w => new Color32(255, 255, 255, SurfacePictures.Boosted(w, at))), level);
                wires = size > 1 ? SurfacePictures.Half(wires, size) : wires;
                size /= 2;
            }
            picture.Apply(false, true);
            _made.Add(picture);
            return picture;
        }

        private void OnDestroy()
        {
            Drop();
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }
}
