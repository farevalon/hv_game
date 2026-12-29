#nullable enable

using System.Collections.Generic;
using Godot;
using HvGame.Rules;
using HvGame.Stations;

namespace HvGame.World
{
    /// <summary>
    /// The gray film of volcanic ash on the equipment (T-456): a second, thin layer over every still and moving part that covers only what looks up,
    /// so signs, doors and texts stay readable and only their upper edges are gray. The ground has its own (<see cref="WeatherGround"/>).
    /// Where people work it is wiped off (<see cref="AshPlan"/>), slowly. Only to look at.
    /// </summary>
    public partial class AshFilm : Node
    {
        private readonly List<(int Station, ShaderMaterial Material)> _stations = new();
        private readonly List<GeometryInstance3D> _covered = new();
        private float[] _amounts = System.Array.Empty<float>();
        private Game _game = null!;
        private bool _shown = true;

        /// <summary>For Godot only.</summary>
        public AshFilm() { }

        /// <summary>The film on <paramref name="site"/> and <paramref name="stations"/> (null: not built), or null in a look without ash; add it to the world.</summary>
        public static AshFilm? For(WeatherLook look, Game game, Node site, IReadOnlyList<BuiltStation?> stations)
        {
            if (look.Ash <= 0)
            {
                return null;
            }
            var film = new AshFilm { Name = "Ash film", _game = game, _amounts = new float[stations.Count] };
            var shader = new Shader { Code = Code };
            film.Cover(site, Make(shader, look.Ash));
            for (var i = 0; i < stations.Count; i++)
            {
                if (stations[i] is { } station)
                {
                    var own = Make(shader, look.Ash);
                    film._stations.Add((i, own));
                    film.Cover(station.Root, own);
                }
            }
            film.Step(1000);
            return film;
        }

        /// <summary>How many meshes carry the film.</summary>
        public int Count => _covered.Count;

        /// <summary>The film left on station <paramref name="index"/>, 0-1.</summary>
        public double On(int index) => _amounts[index];

        /// <summary>False takes the film away (<c>--off=ash</c>).</summary>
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
            if (node is MeshInstance3D { Layers: not HeatView.Layer, MaterialOverride: StandardMaterial3D
                { Transparency: BaseMaterial3D.TransparencyEnum.Disabled, ShadingMode: not BaseMaterial3D.ShadingModeEnum.Unshaded } } mesh)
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

        private static ShaderMaterial Make(Shader shader, double ash)
        {
            var m = new ShaderMaterial { Shader = shader, RenderPriority = -1 }; // before smoke and glass
            m.SetShaderParameter("thick", (float)(ash * AshPlan.EquipmentHides));
            m.SetShaderParameter("patches", WeatherGround.Patches);
            m.SetShaderParameter("low", (float)AshPlan.LowestM);
            return m;
        }

        private static readonly string Code = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"""
            shader_type spatial;
            render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley;

            const vec3 COLOUR = vec3({GroundCover.AshColour.R:0.000}, {GroundCover.AshColour.G:0.000}, {GroundCover.AshColour.B:0.000});

            """) + """

            uniform float thick = 0.7;
            uniform float amount = 1.0;
            uniform float low = 0.05;
            uniform sampler2D patches : hint_default_white, filter_linear_mipmap, repeat_enable;
            varying vec3 at;
            varying float up;

            void vertex() {
                at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                up = normalize(mat3(MODEL_MATRIX) * NORMAL).y;
                VERTEX += NORMAL * 0.0006; // on the paint, not in it
            }

            void fragment() {
                float place = texture(patches, at.xz / 1.7).r;
                ALBEDO = COLOUR * (0.9 + 0.2 * place);
                ROUGHNESS = 0.9;
                SPECULAR = 0.15;
                ALPHA = thick * amount * smoothstep(0.42, 0.88, up) * (0.92 + 0.12 * place) * step(low, at.y);
            }
            """;
    }
}
