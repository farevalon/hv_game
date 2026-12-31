#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using Godot;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Stations;

namespace HvGame.World
{
    /// <summary>
    /// What the weather leaves on the equipment: the gray film of volcanic ash (T-456) or a thin cover of snow (T-459, <see cref="SnowPlan"/>). A second, thin
    /// layer over the still and moving parts that covers only what looks up, so signs, doors and texts stay readable. The ground has its own
    /// (<see cref="WeatherGround"/>). Where people work it is wiped off (<see cref="AshPlan"/>), slowly. Only to look at.
    /// </summary>
    public partial class WeatherFilm : Node
    {
        private readonly List<(int Station, ShaderMaterial[] Materials, List<GeometryInstance3D> Meshes)> _stations = new();
        private readonly List<GeometryInstance3D> _ofSite = new();
        private float[] _amounts = System.Array.Empty<float>();
        private Game _game = null!;
        private bool _shown = true;

        /// <summary>For Godot only.</summary>
        public WeatherFilm() { }

        private bool _snow, _spare;

        /// <summary>
        /// The ash or snow of <paramref name="look"/> on <paramref name="site"/> and <paramref name="stations"/> (null: not built), or null in a look without either;
        /// add it to the world. <paramref name="spare"/> (the headset, T-308): where nothing is left of it, it is not drawn at all; it could not be seen there,
        /// but every mesh under it would be drawn twice.
        /// </summary>
        public static WeatherFilm? For(WeatherLook look, RunPlan run, Node site, IReadOnlyList<BuiltStation?> stations, bool spare = false)
        {
            if (look.Ash <= 0 && look.Snow <= 0)
            {
                return null;
            }
            var snow = look.Snow > 0;
            var film = new WeatherFilm { Name = snow ? "Snow cover" : "Ash film", _game = run.Game, _amounts = new float[stations.Count], _snow = snow, _spare = spare };
            var shader = new Shader { Code = snow ? SnowCode : AshCode };
            var sky = snow ? Highest(run) : null;
            // The second one is for signs: no rim hangs over their faces.
            ShaderMaterial[] Pair() => new[] { Material(1), Material(0) };
            ShaderMaterial Material(float rim)
            {
                var m = new ShaderMaterial { Shader = shader, RenderPriority = -1 }; // before smoke and glass
                m.SetShaderParameter("thick", (float)(snow ? SnowPlan.Hides : look.Ash * AshPlan.EquipmentHides));
                m.SetShaderParameter("patches", WeatherGround.Patches);
                m.SetShaderParameter("low", (float)AshPlan.LowestM);
                if (sky != null)
                {
                    m.SetShaderParameter("highest", sky);
                    m.SetShaderParameter("rim", rim);
                }
                return m;
            }
            film.Cover(site, Pair(), film._ofSite);
            for (var i = 0; i < stations.Count; i++)
            {
                if (stations[i] is { } station)
                {
                    var own = Pair();
                    var meshes = new List<GeometryInstance3D>();
                    film._stations.Add((i, own, meshes));
                    film.Cover(station.Root, own, meshes);
                }
            }
            film.Step(1000);
            foreach (var (i, _, meshes) in film._stations)
            {
                film.Lay(meshes, film.Lies(i));
            }
            return film;
        }

        /// <summary><see cref="SnowPlan.Highest"/> as a picture.</summary>
        private static ImageTexture Highest(RunPlan run)
        {
            var bytes = MemoryMarshal.AsBytes<float>(SnowPlan.Highest(run.Site, run.RouteStations)).ToArray();
            return ImageTexture.CreateFromImage(Image.CreateFromData(SnowPlan.Cells, SnowPlan.Cells, false, Image.Format.Rf, bytes));
        }

        /// <summary>How many meshes carry the film.</summary>
        public int Count => _materials.Count;

        /// <summary>The film left on station <paramref name="index"/>, 0-1.</summary>
        public double On(int index) => _amounts[index];

        /// <summary>False takes the film away (<c>--off=ash</c>, <c>--off=snow</c>).</summary>
        public bool Shown
        {
            get => _shown;
            set
            {
                if (value == _shown)
                {
                    return;
                }
                _shown = value;
                Lay(_ofSite, value);
                foreach (var (i, _, meshes) in _stations)
                {
                    Lay(meshes, value && Lies(i));
                }
            }
        }

        private bool Lies(int station) => !_spare || _amounts[station] > 0;

        private void Lay(List<GeometryInstance3D> meshes, bool on)
        {
            foreach (var one in meshes)
            {
                one.MaterialOverlay = on ? _materials[one] : null;
            }
        }

        private readonly Dictionary<GeometryInstance3D, ShaderMaterial> _materials = new();

        /// <inheritdoc/>
        public override void _Process(double delta) => Step(delta);

        private void Step(double delta)
        {
            foreach (var (i, materials, meshes) in _stations)
            {
                var next = Mathf.MoveToward(_amounts[i], AshPlan.Clean(_game, i) ? 0f : 1f, (float)(delta / AshPlan.WipeS));
                if (next != _amounts[i])
                {
                    var lay = Lies(i);
                    _amounts[i] = next;
                    if (_shown && Lies(i) != lay)
                    {
                        Lay(meshes, !lay);
                    }
                    foreach (var material in materials)
                    {
                        material.SetShaderParameter("amount", next);
                    }
                }
            }
        }

        private void Cover(Node node, ShaderMaterial[] materials, List<GeometryInstance3D> meshes)
        {
            // People and fire carry none; the yellow line and the ground are not equipment.
            if (node is CasualtyEffect or FireEffect || node.Name == SiteBuilder.RouteLine)
            {
                return;
            }
            if (node is MeshInstance3D { Layers: not HeatView.Layer, MaterialOverride: StandardMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } own } mesh
                && (_snow ? SnowPlan.Holds(Materials.SurfaceOf(own)) || Materials.IsSignBoard(own) : own.ShadingMode != BaseMaterial3D.ShadingModeEnum.Unshaded))
            {
                var material = materials[Materials.IsSignBoard(own) ? 1 : 0];
                mesh.MaterialOverlay = material;
                meshes.Add(mesh);
                _materials[mesh] = material;
            }
            foreach (var child in node.GetChildren())
            {
                Cover(child, materials, meshes);
            }
        }

        private static string Colour((double R, double G, double B) c) => string.Create(CultureInfo.InvariantCulture, $"vec3({c.R:0.000}, {c.G:0.000}, {c.B:0.000})");

        private static readonly string AshCode = Head + $"const vec3 COLOUR = {Colour(GroundCover.AshColour)};\n" + Shared + """

            void fragment() {
                float place = texture(patches, at.xz / 1.7).r;
                ALBEDO = COLOUR * (0.9 + 0.2 * place);
                ROUGHNESS = 0.9;
                SPECULAR = 0.15;
                ALPHA = thick * amount * smoothstep(0.42, 0.88, up) * (0.92 + 0.12 * place) * step(low, at.y);
            }
            """;

        // Snow lies thicker and has an uneven edge; under a roof and on warm transformers there is none (SnowPlan.Open).
        private static readonly string SnowCode = Head + string.Create(CultureInfo.InvariantCulture, $"""
            const vec3 COLOUR = {Colour(GroundCover.SnowOnTops)};
            const float HALF = {SnowPlan.HalfM:0.0###};
            const float TOLERANT = {SnowPlan.TolerantM:0.0###};
            const vec2 UP = vec2({SnowPlan.UpFrom:0.0###}, {SnowPlan.UpFull:0.0###});
            const float WARM = {SnowPlan.Warm:0.0};
            const vec2 HANGS = vec2({SnowPlan.RimFromM:0.0###}, {SnowPlan.RimToM:0.0###});
            uniform sampler2D highest : filter_nearest, repeat_disable;
            uniform float rim = 1.0;

            """) + Shared + """

            void fragment() {
                float place = texture(patches, at.xz / 1.3).r;
                vec2 on = at.xz - 0.03 * side; // a little inside the edge
                float roof = max(abs(on.x), abs(on.y)) < HALF ? textureLod(highest, (on + HALF) / (2.0 * HALF), 0.0).r : 0.0;
                float lies = smoothstep(UP.x, UP.y, up + 0.12 * (place - 0.5)) * step(roof - TOLERANT, at.y);
                // Over the edge of a wide top hangs a thin uneven rim, soft at its lower end.
                float hang = mix(HANGS.x, HANGS.y, texture(patches, vec2((at.x + at.z) / 1.1, 0.37)).r);
                float below = roof - at.y;
                float hangs = rim * step(0.05, roof) * step(roof, 0.5 * WARM) * step(-0.01, below) * (1.0 - smoothstep(hang - 0.012, hang, below)) * step(-0.1, up);
                ALBEDO = COLOUR * (0.96 + 0.04 * place);
                ROUGHNESS = 0.9;
                SPECULAR = 0.2;
                ALPHA = thick * amount * max(lies, hangs) * step(low, at.y);
            }
            """;

        private const string Head = """
            shader_type spatial;
            render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley;

            """;

        private const string Shared = """

            uniform float thick = 0.7;
            uniform float amount = 1.0;
            uniform float low = 0.05;
            uniform sampler2D patches : hint_default_white, filter_linear_mipmap, repeat_enable;
            varying vec3 at;
            varying float up;
            varying vec2 side; // where the face looks, seen from above

            void vertex() {
                at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                vec3 n = mat3(MODEL_MATRIX) * NORMAL;
                n /= max(length(n), 1e-4); // flat sign shapes may have none
                up = n.y;
                side = n.xz;
                VERTEX += NORMAL * 0.0006; // on the paint, not in it
            }
            """;
    }
}
