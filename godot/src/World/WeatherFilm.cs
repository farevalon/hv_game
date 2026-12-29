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
        private readonly List<(int Station, ShaderMaterial Material)> _stations = new();
        private readonly List<GeometryInstance3D> _covered = new();
        private float[] _amounts = System.Array.Empty<float>();
        private Game _game = null!;
        private bool _shown = true;

        /// <summary>For Godot only.</summary>
        public WeatherFilm() { }

        private bool _snow;

        /// <summary>
        /// The ash or snow of <paramref name="look"/> on <paramref name="site"/> and <paramref name="stations"/> (null: not built), or null in a look without either;
        /// add it to the world.
        /// </summary>
        public static WeatherFilm? For(WeatherLook look, RunPlan run, Node site, IReadOnlyList<BuiltStation?> stations)
        {
            if (look.Ash <= 0 && look.Snow <= 0)
            {
                return null;
            }
            var snow = look.Snow > 0;
            var film = new WeatherFilm { Name = snow ? "Snow cover" : "Ash film", _game = run.Game, _amounts = new float[stations.Count], _snow = snow };
            var shader = new Shader { Code = snow ? SnowCode : AshCode };
            var sky = snow ? Highest(run) : null;
            ShaderMaterial Material()
            {
                var m = new ShaderMaterial { Shader = shader, RenderPriority = -1 }; // before smoke and glass
                m.SetShaderParameter("thick", (float)(snow ? SnowPlan.Hides : look.Ash * AshPlan.EquipmentHides));
                m.SetShaderParameter("patches", WeatherGround.Patches);
                m.SetShaderParameter("low", (float)AshPlan.LowestM);
                if (sky != null)
                {
                    m.SetShaderParameter("highest", sky);
                }
                return m;
            }
            film.Cover(site, Material());
            for (var i = 0; i < stations.Count; i++)
            {
                if (stations[i] is { } station)
                {
                    var own = Material();
                    film._stations.Add((i, own));
                    film.Cover(station.Root, own);
                }
            }
            film.Step(1000);
            return film;
        }

        /// <summary><see cref="SnowPlan.Highest"/> as a picture.</summary>
        private static ImageTexture Highest(RunPlan run)
        {
            var bytes = MemoryMarshal.AsBytes<float>(SnowPlan.Highest(run.Site, run.RouteStations)).ToArray();
            return ImageTexture.CreateFromImage(Image.CreateFromData(SnowPlan.Cells, SnowPlan.Cells, false, Image.Format.Rf, bytes));
        }

        /// <summary>How many meshes carry the film.</summary>
        public int Count => _covered.Count;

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
                foreach (var one in _covered)
                {
                    one.MaterialOverlay = value ? _materials[one] : null;
                }
            }
        }

        private readonly Dictionary<GeometryInstance3D, ShaderMaterial> _materials = new();

        /// <inheritdoc/>
        public override void _Process(double delta) => Step(delta);

        private void Step(double delta)
        {
            foreach (var (i, material) in _stations)
            {
                var next = Mathf.MoveToward(_amounts[i], AshPlan.Clean(_game, i) ? 0f : 1f, (float)(delta / AshPlan.WipeS));
                if (next != _amounts[i])
                {
                    _amounts[i] = next;
                    material.SetShaderParameter("amount", next);
                }
            }
        }

        private void Cover(Node node, ShaderMaterial material)
        {
            // People and fire carry none; the yellow line and the ground are not equipment.
            if (node is CasualtyEffect or FireEffect || node.Name == SiteBuilder.RouteLine)
            {
                return;
            }
            if (node is MeshInstance3D { Layers: not HeatView.Layer, MaterialOverride: StandardMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } own } mesh
                && (_snow ? SnowPlan.Holds(Materials.SurfaceOf(own)) || Materials.IsSignBoard(own) : own.ShadingMode != BaseMaterial3D.ShadingModeEnum.Unshaded))
            {
                mesh.MaterialOverlay = material;
                _covered.Add(mesh);
                _materials[mesh] = material;
            }
            foreach (var child in node.GetChildren())
            {
                Cover(child, material);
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
            const vec3 COLOUR = {Colour(GroundCover.SnowColour)};
            const float HALF = {SnowPlan.HalfM:0.0###};
            const float TOLERANT = {SnowPlan.TolerantM:0.0###};
            const vec2 UP = vec2({SnowPlan.UpFrom:0.0###}, {SnowPlan.UpFull:0.0###});
            uniform sampler2D highest : filter_nearest, repeat_disable;

            """) + Shared + """

            void fragment() {
                float place = texture(patches, at.xz / 1.3).r;
                float roof = max(abs(at.x), abs(at.z)) < HALF ? textureLod(highest, (at.xz + HALF) / (2.0 * HALF), 0.0).r : 0.0;
                ALBEDO = COLOUR * (0.93 + 0.07 * place);
                ROUGHNESS = 0.9;
                SPECULAR = 0.2;
                ALPHA = thick * amount * smoothstep(UP.x, UP.y, up + 0.12 * (place - 0.5)) * step(low, at.y) * step(roof - TOLERANT, at.y);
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

            void vertex() {
                at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                vec3 n = mat3(MODEL_MATRIX) * NORMAL;
                up = n.y / max(length(n), 1e-4); // flat sign shapes may have none
                VERTEX += NORMAL * 0.0006; // on the paint, not in it
            }
            """;
    }
}
