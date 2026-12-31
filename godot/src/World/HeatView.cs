#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.Ui;

namespace HvGame.World
{
    /// <summary>
    /// The thermographic camera's picture of the whole site (T-444): a second, small view of the same world that sees only the "heat" layer. There every
    /// part has a twin of its shape that carries its temperature (<see cref="HeatTable"/>) and shows it in the iron palette
    /// (<see cref="HeatScale"/>). It is drawn only in frames in which somebody looks through the camera (<see cref="Look"/>). For the
    /// eye only: no rule, collider, light or shadow; the player's own body, which holds the camera, is not in it. Fill it with
    /// <see cref="Bake"/> before the meshes are joined.
    /// </summary>
    public partial class HeatView : Node3D
    {
        /// <summary>The layer of the twins: the last one that a new camera would show, so every other camera must leave it out (<see cref="Leave"/>).</summary>
        public const uint Layer = 1u << 19;

        /// <summary>The name of a twin.</summary>
        public const string Twin = "Heat";

        private const string MarkMeta = "heat";
        private const double Settle = 1.5, OwnPerS = 5; // seconds until the veil has gone; the change of the scale

        private readonly List<ShaderMaterial> _materials = new();
        private readonly List<(FireEffect Fire, Node3D Flames, ShaderMaterial Look)> _fires = new();
        private readonly List<(int Station, ShaderMaterial Look)> _snowy = new();
        private readonly Dictionary<(HeatKind, Texture2D?), ShaderMaterial> _plain = new();
        private HeatWeather _weather = null!;
        private ShaderMaterial _solid = null!, _fence = null!, _air = null!;
        private ImageTexture _palette = null!;
        private SubViewport _picture = null!;
        private Camera3D _camera = null!;
        private double _clock, _veil, _own, _over;
        private bool _ownWanted;
        private (double Rain, double Wet) _shown = (-1, -1);

        /// <summary>For Godot only.</summary>
        public HeatView() { }

        /// <summary>The rain or snow falls now.</summary>
        public Func<bool> Falls { get; set; } = () => false;

        /// <summary>An active thunderstorm (T-449): how much it rains and how wet the ground is, each 0-1; null in a run without one.</summary>
        public Func<(double Rain, double Wet)>? Storm { get; set; }

        /// <summary>True if this frame's picture must wait for the next one (the headset's boards, T-308); null: never.</summary>
        public Func<bool>? Waits { get; set; }

        /// <summary>How much snow lies on a station's housings, 0-1 (<see cref="WeatherFilm.On"/>); only used in snow.</summary>
        public Func<int, double> SnowOn { get; set; } = _ => 1;

        /// <summary>The oil alarm of E01 runs: the tank and its radiators are hotter.</summary>
        public bool Overheated { get; set; }

        /// <summary>False only while the benchmark measures what the picture costs.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Drawn parts without a place in the table (a test wants none).</summary>
        public List<string> Unmarked { get; } = new();

        /// <summary>The picture, or null while it is off.</summary>
        public Texture2D? Picture => Enabled ? _picture.GetTexture() : null;

        /// <summary>The falling water hides everything.</summary>
        public bool Veiled => Hides && _veil > 0.5;

        private bool Hides => _weather.Veil || Storm != null;

        private double Falling() => !Falls() ? 0 : Storm != null ? _weather.InRain(Storm().Rain).Veil : 1;

        /// <summary>An empty view for a run in the weather <paramref name="weather"/>.</summary>
        public static HeatView For(string? weather)
        {
            var view = new HeatView { Name = "Heat view", _weather = HeatWeather.Of(weather) };
            view._palette = Palette();
            view._solid = view.Make(SolidCode);
            view._fence = view.Make(MeshCode);
            view._fence.SetShaderParameter("tile_m", (float)Surfaces.TileM(Surface.ChainLink));
            view._fence.SetShaderParameter("mip_boost", (float)Surfaces.ChainLinkMipBoost);
            view._fence.SetShaderParameter("wire", ((ShaderMaterial)Materials.ChainLink()).GetShaderParameter("wire"));
            view._picture = new SubViewport
            {
                Name = "Picture",
                Size = SizeOf(GraphicsQuality.Default),
                RenderTargetUpdateMode = SubViewport.UpdateMode.Once, // builds the programs behind the start screen
                GuiDisableInput = true,
                PositionalShadowAtlasSize = 0,
            };
            view.AddChild(view._picture);
            var sky = ViewfinderModel.ColourAt(HeatScale.Share(view._weather.SkyK));
            view._camera = new Camera3D
            {
                Name = "Camera",
                Current = true,
                CullMask = Layer,
                Near = 0.05f,
                Far = 260,
                Position = new Vector3(0, 12, 16),
                Rotation = new Vector3(-0.6f, 0, 0),
                Environment = new Godot.Environment
                {
                    BackgroundMode = Godot.Environment.BGMode.Color,
                    BackgroundColor = Color.Color8(sky[0], sky[1], sky[2]),
                    TonemapMode = Godot.Environment.ToneMapper.Linear, // the palette's colours come out as they are
                    AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
                    ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                },
            };
            view._picture.AddChild(view._camera);
            view._air = view.Make(AirCode);
            view._air.RenderPriority = 100;
            view._camera.AddChild(new MeshInstance3D
            {
                Name = "Air",
                Mesh = new QuadMesh { Size = Vector2.One * 2 },
                MaterialOverride = view._air,
                Layers = Layer,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0, 0, -1),
                ExtraCullMargin = 100, // it fills the picture wherever its corners are
            });
            return view;
        }

        /// <summary>Keeps the twins out of what <paramref name="camera"/> shows.</summary>
        public static T Leave<T>(T camera) where T : Camera3D
        {
            camera.CullMask &= ~Layer;
            return camera;
        }

        /// <summary>Says what <paramref name="node"/>, with everything below it, is to the thermographic camera.</summary>
        public static void Mark(Node node, HeatMark mark, HeatCoat coat = HeatCoat.Light) =>
            node.SetMeta(MarkMeta, new float[] { (float)mark.Kind, (float)mark.FromM, (float)mark.HeightM, (float)mark.Share, (float)coat });

        // ---- The twins -------------------------------------------------------------------------------------------

        /// <summary>
        /// Adds the twins of all marked meshes below <paramref name="root"/>, whose own transform is its place in the world: one mesh for what stands still,
        /// and one for each node that <paramref name="moves"/> names, that is hidden or that is in the group <see cref="StaticMeshes.Moving"/>.
        /// <paramref name="station"/>: its number in the route, so that its housings warm up when their snow is wiped off.
        /// </summary>
        public void Bake(Node3D root, Func<Node, bool>? moves = null, int? station = null)
        {
            var look = _solid;
            if (station is { } number && _weather.Covered)
            {
                look = Make(_solid.Shader);
                _snowy.Add((number, look));
            }
            var frames = new Dictionary<Node3D, (HeatMesh Solid, HeatMesh Fence)>();
            foreach (var child in root.GetChildren())
            {
                Walk(child, new Place(root, Transform3D.Identity, root.Transform, null, default, Transform3D.Identity), moves, frames);
            }
            foreach (var (frame, (solid, fence)) in frames)
            {
                Add(frame, solid.Build(), look);
                Add(frame, fence.Build(), _fence);
            }
        }

        private readonly record struct Place(Node3D Frame, Transform3D InFrame, Transform3D InWorld, HeatMark? Mark, HeatCoat Coat, Transform3D InPart);

        private void Walk(Node node, Place at, Func<Node, bool>? moves, Dictionary<Node3D, (HeatMesh Solid, HeatMesh Fence)> frames)
        {
            if (node is not Node3D n || n is MeshInstance3D { Layers: Layer }) // a picture made here (the smoke's) is no part of its own
            {
                return;
            }
            var own = n.IsInGroup(StaticMeshes.Moving) || !n.Visible || (moves?.Invoke(n) ?? false);
            at = at with
            {
                Frame = own ? n : at.Frame,
                InFrame = own ? Transform3D.Identity : at.InFrame * n.Transform,
                InWorld = at.InWorld * n.Transform,
                InPart = at.InPart * n.Transform,
            };
            if (n.HasMeta(MarkMeta))
            {
                var m = n.GetMeta(MarkMeta).AsFloat32Array();
                at = at with { Mark = new HeatMark((HeatKind)(int)m[0], m[1], m[2], m[3]), Coat = (HeatCoat)(int)m[4], InPart = Transform3D.Identity };
            }
            if (n is MeshInstance3D { Mesh: { } mesh } one)
            {
                switch (at.Mark?.Kind)
                {
                    case null:
                        Unmarked.Add(n.GetParent()?.Name + "/" + n.Name);
                        break;
                    case HeatKind.None or HeatKind.Thermogram: // the station's own picture shows itself
                        break;
                    case HeatKind.Smoke:
                        n.AddChild(Shown(mesh, Puff(HeatTable.Rows[HeatKind.Smoke], 0, 1)));
                        break;
                    default:
                        if (!frames.TryGetValue(at.Frame, out var frame))
                        {
                            frames[at.Frame] = frame = (new HeatMesh(_weather), new HeatMesh(_weather));
                        }
                        (one.MaterialOverride == Materials.ChainLink() ? frame.Fence : frame.Solid).Add(mesh, at.InFrame, at.InWorld.Basis, at.InPart, at.Mark.Value, at.Coat);
                        break;
                }
            }
            foreach (var child in n.GetChildren())
            {
                Walk(child, at, moves, frames);
            }
        }

        /// <summary>A mesh that only the thermographic camera sees.</summary>
        public static MeshInstance3D Shown(Mesh mesh, Material? material) => new()
        {
            Name = Twin,
            Mesh = mesh,
            MaterialOverride = material,
            Layers = Layer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };

        private static void Add(Node3D frame, ArrayMesh? mesh, Material material)
        {
            if (mesh != null)
            {
                frame.AddChild(Shown(mesh, material));
            }
        }

        /// <summary>The land, the lines and the volcano.</summary>
        public void AddLand(SitePlan site, SurroundingsView view, WeatherLook look)
        {
            var land = new Surroundings(site.Half, site.Gate.X);
            var (still, phases) = (new SceneryMesh(), new SceneryMesh());
            land.Draw(still);
            land.DrawWalls(still);
            foreach (var line in new[] { PowerLines.Feeder(), PowerLines.Background() })
            {
                line.DrawStill(still);
                line.DrawPhases(phases);
            }
            var mesh = new HeatMesh(_weather);
            mesh.Add(still, new HeatMark(HeatKind.Unloaded));
            mesh.Add(phases, new HeatMark(HeatKind.Conductor));
            Add(this, mesh.Build(), _solid);
            foreach (var (shape, kind) in view.Grounds())
            {
                if (kind is GroundKind.Grass or GroundKind.Plants)
                {
                    var leaves = kind == GroundKind.Plants && shape.MaterialOverride is StandardMaterial3D m ? m.AlbedoTexture : null;
                    AddChild(Shown(shape.Mesh, Plain(HeatKind.Plants, leaves)));
                }
            }
            var volcano = Make(FarCode);
            var (picture, heat) = VolcanoView.Painted(look);
            volcano.SetShaderParameter("picture", picture);
            volcano.SetShaderParameter("heat", heat);
            volcano.SetShaderParameter("mountain", (float)HeatTable.MountainK);
            volcano.SetShaderParameter("lava", (float)(HeatTable.LavaK * (look.Erupts ? look.VolcanoGlow : 0)));
            volcano.SetShaderParameter("seen", (float)((1 - look.VolcanoGone) * (1 - look.VolcanoHaze)));
            volcano.RenderPriority = -10;
            AddChild(Shown(VolcanoView.Picture(), volcano));
        }

        /// <summary>The fire and the casualty of <paramref name="stations"/>, which build themselves when they enter the tree.</summary>
        public void AddLiving(IEnumerable<BuiltStation> stations)
        {
            foreach (var station in stations)
            {
                if (station.Fire is { } fire)
                {
                    AddFire(fire);
                }
                if (station.Casualty is { } casualty)
                {
                    if (casualty.Rig is { } rig)
                    {
                        rig.AddTwins(finish => Plain(finish is WorkerFinish.Skin or WorkerFinish.Face ? HeatKind.Skin
                            : finish == WorkerFinish.Plastic ? HeatKind.ArcSuit : HeatKind.Clothing));
                    }
                    else
                    {
                        foreach (var part in All<MeshInstance3D>(casualty.Figure).ToList())
                        {
                            part.AddChild(Shown(part.Mesh, Plain(part.Name == "Face" ? HeatKind.Skin : HeatKind.Clothing)));
                        }
                    }
                }
            }
        }

        private void AddFire(FireEffect fire)
        {
            var hottest = ViewfinderModel.ColourAt(1);
            var look = World.Flames.Material(byPlace: true);
            foreach (var colour in new[] { "tip", "middle", "base" })
            {
                look.SetShaderParameter(colour, Color.Color8(hottest[0], hottest[1], hottest[2]));
            }
            var flames = new Node3D { Name = "Heat of the flames" };
            fire.AddChild(flames);
            foreach (var tongue in fire.Flames.GetChildren().OfType<MeshInstance3D>())
            {
                var twin = Shown(tongue.Mesh, look);
                twin.Transform = fire.Flames.Transform * tongue.Transform;
                twin.ExtraCullMargin = tongue.ExtraCullMargin;
                flames.AddChild(twin);
            }
            _fires.Add((fire, flames, look));
            if (fire.GetNodeOrNull<MultiMeshInstance3D>("Smoke") is { } smoke)
            {
                fire.AddChild(new MultiMeshInstance3D
                {
                    Name = "Heat of the smoke",
                    Transform = smoke.Transform,
                    Multimesh = smoke.Multimesh, // the same puffs
                    MaterialOverride = Puff(HeatTable.Rows[HeatKind.HotSmoke], fire.GlobalPosition.Y + smoke.Position.Y, FlameLook.RiseM),
                    CustomAabb = smoke.CustomAabb,
                    Layers = Layer,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
        }

        private static IEnumerable<T> All<T>(Node node) where T : Node =>
            node.GetChildren().SelectMany(All<T>).Concat(node is T t ? new[] { t } : Array.Empty<T>());

        // ---- The picture -----------------------------------------------------------------------------------------

        private static Vector2I SizeOf(QualityLevel level)
        {
            var rows = GraphicsQuality.Of(level).HeatRows;
            return new Vector2I((int)Math.Round((double)rows * ViewfinderModel.ImageWidth / ViewfinderModel.Height), rows);
        }

        /// <summary>The picture's size and smooth edges in the quality <paramref name="level"/>.</summary>
        public void Show(QualityLevel level)
        {
            _picture.Size = SizeOf(level);
            _picture.Msaa3D = level == QualityLevel.Low ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X;
            _picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }

        /// <summary>
        /// Draws this frame's picture: the middle part of a view from <paramref name="pose"/> with the vertical field of view <paramref name="fovDeg"/> and
        /// <paramref name="aspect"/>, as <see cref="ViewfinderModel.Project"/> has it. <paramref name="own"/>: the ends of a station's own scale, K over the air, or null.
        /// </summary>
        public void Look(Transform3D pose, double fovDeg, double aspect, (double From, double To)? own)
        {
            if (!Enabled)
            {
                return;
            }
            _camera.GlobalTransform = pose.Orthonormalized();
            _camera.Fov = (float)ViewfinderModel.HeatFovDeg(fovDeg, aspect);
            _ownWanted = own != null;
            if (own is { } ends)
            {
                Set("own_ends", new Vector2((float)ends.From, (float)ends.To));
            }
            _picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        }

        /// <inheritdoc/>
        public override void _Ready() => _veil = Falling();

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            if (Waits?.Invoke() == true)
            {
                _picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
            }
            _clock += delta;
            static double Towards(double x, double to, double step) => x < to ? Math.Min(x + step, to) : Math.Max(x - step, to);
            _veil = Towards(_veil, Falling(), delta / Settle);
            _own = Towards(_own, _ownWanted ? 1 : 0, delta * OwnPerS);
            _over = Towards(_over, Overheated ? 1 : 0, delta / 3);
            Set("own", (float)_own);
            _solid.SetShaderParameter("overheat", (float)_over);
            foreach (var (station, look) in _snowy)
            {
                look.SetShaderParameter("dry", (float)(1 - SnowOn(station)));
            }
            _air.SetShaderParameter("clock", (float)(_clock % 600));
            _air.SetShaderParameter("veil", (float)(Hides ? _veil : 0)); // over a station's own reading too: in heavy rain there is none
            _air.SetShaderParameter("flecks", (float)(_weather.Flecks ? _veil : 0));
            if (Storm != null && Storm() is var now && now != _shown)
            {
                _shown = now;
                var air = _weather.InRain(now.Rain).Air;
                Set("air_m", new Vector2((float)air.From, (float)air.To));
                _solid.SetShaderParameter("dry", (float)(1 - now.Wet));
            }
            foreach (var (fire, flames, look) in _fires)
            {
                flames.Visible = !fire.IsOut;
                World.Flames.SetClock(look, fire.Reduced() ? 0 : _clock);
            }
        }

        private void Set(string name, Variant value)
        {
            foreach (var m in _materials)
            {
                m.SetShaderParameter(name, value);
            }
        }

        // ---- The materials ---------------------------------------------------------------------------------------

        private static ImageTexture Palette()
        {
            var rgb = Enumerable.Range(0, 256).SelectMany(i => ViewfinderModel.ColourAt(i / 255.0)).ToArray();
            using var image = Image.CreateFromData(256, 1, false, Image.Format.Rgb8, rgb);
            return ImageTexture.CreateFromImage(image);
        }

        private ShaderMaterial Make(string code) => Make(new Shader { Code = code });

        private ShaderMaterial Make(Shader shader)
        {
            var m = new ShaderMaterial { Shader = shader };
            m.SetShaderParameter("palette", _palette);
            m.SetShaderParameter("patches", WeatherGround.Patches);
            m.SetShaderParameter("ends", new Vector2((float)HeatScale.LowK, (float)HeatScale.HighK));
            m.SetShaderParameter("stretch", (float)HeatScale.StretchK);
            m.SetShaderParameter("air_m", new Vector2((float)_weather.Air.From, (float)_weather.Air.To));
            m.SetShaderParameter("far_k", (float)Math.Max(_weather.SkyK, HeatTable.MountainK)); // the air at the horizon
            _materials.Add(m);
            return m;
        }

        /// <summary>One temperature for a whole mesh with coordinates of its own; <paramref name="leaves"/>: a picture whose clear parts are cut out.</summary>
        private ShaderMaterial Plain(HeatKind kind, Texture2D? leaves = null)
        {
            if (!_plain.TryGetValue((kind, leaves), out var m))
            {
                _plain[(kind, leaves)] = m = Make(leaves == null ? WholeCode : LeavesCode);
                m.SetShaderParameter("kelvin", (float)HeatTable.Kelvin(new HeatMark(kind), 0, _weather, HeatCoat.Light));
                if (leaves != null)
                {
                    m.SetShaderParameter("leaves", leaves);
                    m.SetShaderParameter("threshold", (float)PlantPictures.Threshold);
                }
            }
            return m;
        }

        private ShaderMaterial Puff(HeatRow row, double fromY, double riseM)
        {
            var m = Make(SoftCode);
            m.SetShaderParameter("kelvin", new Vector2((float)row.Bottom, (float)row.Top));
            m.SetShaderParameter("rise", new Vector2((float)fromY, (float)riseM));
            m.RenderPriority = 1;
            return m;
        }

        private const string HeadCode = """
            uniform sampler2D palette : source_color, filter_linear, repeat_disable;
            uniform sampler2D patches : hint_default_white, filter_linear_mipmap, repeat_enable;
            uniform vec2 ends = vec2(-10.0, 40.0);
            uniform float stretch = 3.0;
            uniform vec2 own_ends = vec2(0.0, 80.0);
            uniform float own = 0.0;
            uniform vec2 air_m = vec2(50.0, 400.0);
            uniform float far_k = -3.0;

            // HeatScale.Share, or the even scale of a station's own reading.
            float share(float k) {
                float low = asinh(ends.x / stretch);
                float wide = (asinh(k / stretch) - low) / (asinh(ends.y / stretch) - low);
                return clamp(mix(wide, (k - own_ends.x) / (own_ends.y - own_ends.x), own), 0.0, 1.0);
            }

            vec3 colour(float s) {
                return texture(palette, vec2((clamp(s, 0.0, 1.0) * 255.0 + 0.5) / 256.0, 0.5)).rgb;
            }

            // Far things take on the temperature of the air before them.
            float through_air(float k, float away) {
                return mix(k, far_k, smoothstep(air_m.x, air_m.y, away));
            }

            // Every surface radiates a little less towards the side: that draws the edges between parts that are equally warm.
            float seen_from(float s, float facing) {
                float aside = 1.0 - abs(facing);
                return s - (0.075 + 0.045 * own) * aside * aside;
            }

            """;

        private const string StartCode = "shader_type spatial;\nrender_mode unshaded, fog_disabled, shadows_disabled, cull_disabled";

        // UV = temperature and how much it mirrors, UV2.x = what the oil alarm adds, UV2.y = what a dry surface has more than a wet one, or a swept one more than a snowy one.
        private const string SolidCode = StartCode + ";\n" + HeadCode + """
            uniform float overheat = 0.0;
            uniform float dry = 0.0;
            varying vec3 at;

            void vertex() {
                at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            }

            void fragment() {
                float facing = dot(NORMAL, VIEW);
                float k = UV.x + UV2.x * overheat + UV2.y * dry;
                if (UV.y > 0.0) { // bare metal: a shimmer, colder where it mirrors the sky
                    vec3 seen = mat3(INV_VIEW_MATRIX) * reflect(-VIEW, NORMAL);
                    float spot = texture(patches, at.xz * 0.6 + at.y * vec2(0.43, 0.71)).r - 0.5;
                    k += UV.y * (0.9 * spot - 1.4 * smoothstep(0.0, 0.7, seen.y));
                }
                ALBEDO = colour(seen_from(share(through_air(k, -VERTEX.z)), facing));
            }
            """;

        private const string WholeCode = StartCode + ";\n" + HeadCode + """
            uniform float kelvin = 0.0;

            void fragment() {
                ALBEDO = colour(seen_from(share(through_air(kelvin, -VERTEX.z)), dot(NORMAL, VIEW)));
            }
            """;

        private const string LeavesCode = StartCode + ";\n" + HeadCode + """
            uniform float kelvin = 0.0;
            uniform sampler2D leaves : filter_linear_mipmap, repeat_disable;
            uniform float threshold = 0.5;

            void fragment() {
                if (texture(leaves, UV).a < threshold) {
                    discard;
                }
                float spot = texture(patches, UV * 7.0).r - 0.5;
                ALBEDO = colour(share(through_air(kelvin + 0.8 * spot, -VERTEX.z)));
            }
            """;

        // As Materials.ChainLink: the thin wires fade into a veil with the distance.
        private const string MeshCode = StartCode + ", depth_draw_never, blend_mix;\n" + HeadCode + """
            uniform sampler2D wire : repeat_enable, filter_linear_mipmap_anisotropic;
            uniform float mip_boost = 0.6;
            uniform float tile_m = 0.5;
            varying vec3 at;
            varying vec3 out_of_it;

            void vertex() {
                at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                out_of_it = mat3(MODEL_MATRIX) * NORMAL;
            }

            void fragment() {
                vec3 facing = abs(out_of_it);
                vec2 uv = (facing.x > facing.z ? at.zy : at.xy) / tile_m;
                vec2 texel = uv * vec2(textureSize(wire, 0));
                vec2 dx = dFdx(texel);
                vec2 dy = dFdy(texel);
                float level = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.000001)));
                ALBEDO = colour(share(UV.x - 0.7));
                ALPHA = clamp(texture(wire, uv).r * (1.0 + mip_boost * level), 0.0, 1.0) * step(facing.y, 0.5) * (FRONT_FACING ? 1.0 : 0.0);
            }
            """;

        private const string SoftCode = StartCode + ", depth_draw_never, blend_mix;\n" + HeadCode + """
            uniform vec2 kelvin = vec2(15.0); // near its source and away from it
            uniform vec2 rise = vec2(0.0, 1.0);
            varying float warm;
            varying float dense;

            void vertex() {
                warm = mix(kelvin.x, kelvin.y, clamp((MODEL_MATRIX[3].y - rise.x) / rise.y * 1.6, 0.0, 1.0));
                dense = COLOR.a;
                MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * length(MODEL_MATRIX[0].xyz), INV_VIEW_MATRIX[1] * length(MODEL_MATRIX[1].xyz),
                    INV_VIEW_MATRIX[2] * length(MODEL_MATRIX[2].xyz), MODEL_MATRIX[3]);
            }

            void fragment() {
                float away = 2.0 * length(UV - 0.5);
                ALBEDO = colour(share(warm));
                ALPHA = 0.7 * dense * smoothstep(1.0, 0.25, away);
            }
            """;

        private const string FarCode = StartCode + ", depth_draw_never, blend_mix;\n" + HeadCode + """
            uniform sampler2D picture : filter_linear_mipmap, repeat_disable;
            uniform sampler2D heat : filter_linear_mipmap, repeat_disable;
            uniform float mountain = -3.0;
            uniform float lava = 0.0;
            uniform float seen = 1.0;

            void fragment() {
                float hot = lava > 0.0 ? smoothstep(0.05, 0.7, texture(heat, UV).r) : 0.0;
                ALBEDO = colour(share(mix(mountain, lava, hot)));
                ALPHA = texture(picture, UV).a * max(seen, hot);
            }
            """;

        // Over the whole picture: the grey veil of heavy rain with its streaks, the cold flecks of snow.
        private const string AirCode = StartCode + ", depth_draw_never, depth_test_disabled, blend_mix;\n" + HeadCode + """
            uniform float clock = 0.0;
            uniform float veil = 0.0;
            uniform float flecks = 0.0;

            float hash(vec2 p) {
                vec3 q = fract(vec3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return fract((q.x + q.y) * q.z);
            }

            void vertex() {
                POSITION = vec4(VERTEX.xy, 0.5, 1.0);
            }

            void fragment() {
                float streak = texture(patches, vec2(UV.x * 5.0, UV.y * 0.35 - clock * 0.5)).r - 0.5;
                vec3 grey = mix(colour(share(0.6 * streak)), vec3(0.17 + 0.07 * streak), 0.8);
                vec2 grid = UV * vec2(34.0, 30.0) + vec2(0.4 * sin(clock * 0.6), -clock * 5.0);
                vec2 cell = floor(grid);
                vec2 off = fract(grid) - 0.3 - 0.4 * vec2(hash(cell + 3.7), hash(cell + 9.1));
                float flake = flecks * step(0.86, hash(cell)) * smoothstep(0.16, 0.06, length(off));
                ALBEDO = mix(grey, colour(share(-4.0)), step(veil, 0.001));
                ALPHA = max(0.93 * veil, 0.75 * flake);
            }
            """;

        /// <summary>Collects triangles with the temperature of each corner.</summary>
        private sealed class HeatMesh
        {
            private readonly HeatWeather _weather, _dry;
            private readonly List<Vector3> _points = new(), _normals = new();
            private readonly List<Vector2> _heat = new(), _more = new();
            private readonly List<int> _triangles = new();

            public HeatMesh(HeatWeather weather) => (_weather, _dry) = (weather, weather.Covered ? weather.Swept : weather.Dry);

            private static readonly Vector3 ToSun = new((float)SceneLight.ToSun.X, (float)SceneLight.ToSun.Y, (float)SceneLight.ToSun.Z);

            public void Add(Mesh mesh, Transform3D at, Basis inWorld, Transform3D inPart, HeatMark mark, HeatCoat coat)
            {
                for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
                {
                    var arrays = mesh is PrimitiveMesh primitive ? primitive.GetMeshArrays() : mesh.SurfaceGetArrays(surface);
                    if (arrays.Count == 0)
                    {
                        continue; // nothing to read back without a renderer (headless)
                    }
                    var points = arrays[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array();
                    var normals = arrays[(int)Godot.Mesh.ArrayType.Normal].AsVector3Array();
                    var triangles = arrays[(int)Godot.Mesh.ArrayType.Index].AsInt32Array();
                    var first = _points.Count;
                    for (var i = 0; i < points.Length; i++)
                    {
                        var normal = i < normals.Length ? normals[i] : Vector3.Back; // flat sign shapes
                        var height = mark.HeightM > 0 ? (inPart * points[i]).Y : 0;
                        Corner(at * points[i], (at.Basis * normal).Normalized(), (inWorld * normal).Normalized(), mark, coat, height);
                    }
                    _triangles.AddRange((triangles.Length > 0 ? triangles : Enumerable.Range(0, points.Length)).Select(t => first + t));
                }
            }

            public void Add(SceneryMesh mesh, HeatMark mark)
            {
                var first = _points.Count;
                for (var i = 0; i < mesh.Vertices.Count; i++)
                {
                    var (p, n) = (mesh.Vertices[i], mesh.Normals[i]);
                    var normal = new Vector3(n.X, n.Y, n.Z);
                    Corner(new Vector3(p.X, p.Y, p.Z), normal, normal, mark, HeatCoat.Light, 0);
                }
                _triangles.AddRange(mesh.Triangles.Select(t => first + t));
            }

            private void Corner(Vector3 point, Vector3 normal, Vector3 inWorld, HeatMark mark, HeatCoat coat, double height)
            {
                _points.Add(point);
                _normals.Add(normal);
                var share = mark.HeightM > 0 ? (height - mark.FromM) / mark.HeightM : 0;
                double Warm(HeatWeather weather) => HeatTable.Kelvin(mark, share, weather, coat, inWorld.Y, inWorld.Dot(ToSun) * 1.4);
                var wet = Warm(_weather);
                _heat.Add(new Vector2((float)wet, (float)HeatTable.Shimmer(mark.Kind)));
                _more.Add(new Vector2((float)(HeatTable.Overheat(mark.Kind, _weather) * mark.Share), (float)(Warm(_dry) - wet)));
            }

            public ArrayMesh? Build()
            {
                if (_triangles.Count == 0)
                {
                    return null;
                }
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Godot.Mesh.ArrayType.Max);
                arrays[(int)Godot.Mesh.ArrayType.Vertex] = _points.ToArray();
                arrays[(int)Godot.Mesh.ArrayType.Normal] = _normals.ToArray();
                arrays[(int)Godot.Mesh.ArrayType.TexUV] = _heat.ToArray();
                arrays[(int)Godot.Mesh.ArrayType.TexUV2] = _more.ToArray();
                arrays[(int)Godot.Mesh.ArrayType.Index] = _triangles.ToArray();
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
                return mesh;
            }
        }
    }
}
