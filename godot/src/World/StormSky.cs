#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// The sky of an active thunderstorm (T-449) in front of the painted one: a round screen around the camera that fades from the far
    /// storm's sky to the near one's and lights up inside the clouds, and the thin lines of lightning between clouds
    /// (<see cref="StormStrike"/>). It is behind everything else, never reaches the ground and is hidden while it shows nothing.
    /// The brightness of the lightning is only the rules' <c>StormFrame.Light</c>. No light, shadow, collider or aim.
    /// </summary>
    public partial class StormSky : Node3D
    {
        /// <summary>Radius of the screen, metres: beyond the volcano and before the end of the camera's sight.</summary>
        public const double RadiusM = 192;

        /// <summary>Below the volcano's plume, the first of what is see-through.</summary>
        private const int Priority = -20;

        private ShaderMaterial _clouds = null!, _bolt = null!;
        private MeshInstance3D _screen = null!;
        private readonly List<MeshInstance3D?> _lines = new();

        /// <summary>For Godot only.</summary>
        public StormSky() { }

        /// <summary>The screen between two pictures, which may come later (<see cref="Use"/>).</summary>
        public static StormSky Build()
        {
            var sky = new StormSky { Name = "Storm sky" };
            sky._clouds = new ShaderMaterial { Shader = new Shader { Code = Head + CloudShader }, RenderPriority = Priority };
            sky._bolt = new ShaderMaterial { Shader = new Shader { Code = Head + BoltShader }, RenderPriority = Priority + 1 };
            foreach (var material in new[] { sky._clouds, sky._bolt })
            {
                material.SetShaderParameter("flash_colour", Materials.Displayed(0xdfe6ff));
                if (material == sky._clouds)
                {
                    material.SetShaderParameter("most", (float)StormShow.CloudLight);
                }
            }
            sky._screen = Draw("Clouds", new SphereMesh { Radius = 1, Height = 2, RadialSegments = 32, Rings = 16 }, sky._clouds);
            sky.AddChild(sky._screen);
            foreach (var strike in StormStrike.All)
            {
                var line = strike.Lines.Count == 0 ? null : Draw("Lightning", Ribbons(strike), sky._bolt);
                sky._lines.Add(line);
                if (line != null)
                {
                    line.Visible = false;
                    sky.AddChild(line);
                }
            }
            sky._screen.Visible = false;
            return sky;
        }

        /// <summary>The two skies.</summary>
        public void Use(Texture2D far, Texture2D near)
        {
            _clouds.SetShaderParameter("far_sky", far);
            _clouds.SetShaderParameter("near_sky", near);
        }

        /// <summary>
        /// Shows the sky between far (<paramref name="near"/> 0) and near (1) in the <paramref name="day"/> light left (1; less after
        /// an outage), with lightning number <paramref name="strike"/> at brightness <paramref name="light"/>. "Reduce flashing" shows no lines.
        /// </summary>
        public void Show(double near, double day, double light, int strike, bool reduced)
        {
            _screen.Visible = near > 0 || light > 0;
            _clouds.SetShaderParameter("near", (float)near);
            _clouds.SetShaderParameter("day", (float)day);
            _clouds.SetShaderParameter("light", (float)light);
            var place = StormStrike.Of(strike);
            _clouds.SetShaderParameter("towards", Towards(place.AzimuthDeg, place.UpDeg));
            _bolt.SetShaderParameter("light", (float)light);
            for (var i = 0; i < _lines.Count; i++)
            {
                if (_lines[i] is { } line)
                {
                    line.Visible = light > 0 && !reduced && strike >= 0 && i == strike % _lines.Count;
                }
            }
        }

        /// <summary>The unit vector to an azimuth (from north to east) and elevation, degrees.</summary>
        private static Vector3 Towards(double azimuth, double up)
        {
            var (sin, cos) = Math.SinCos(azimuth * Math.PI / 180);
            var (rise, flat) = Math.SinCos(up * Math.PI / 180);
            return new Vector3((float)(sin * flat), (float)rise, (float)(-cos * flat));
        }

        private static MeshInstance3D Draw(string name, Mesh mesh, Material material) => new()
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(-300 * Vector3.One, 600 * Vector3.One), // the shader puts it around the camera
        };

        /// <summary>A strip of the unit sphere along each line: thin at the ends, the branches thinner; across it UV.x runs from -1 to 1.</summary>
        private static ArrayMesh Ribbons(StormStrike strike)
        {
            const double half = 0.55; // degrees: the soft shine; the core is a tenth of it
            var (at, uv, triangles) = (new List<Vector3>(), new List<Vector2>(), new List<int>());
            for (var n = 0; n < strike.Lines.Count; n++)
            {
                var points = strike.Lines[n].Select(p => Towards(p.AzimuthDeg, p.UpDeg)).ToList();
                var first = at.Count;
                for (var i = 0; i < points.Count; i++)
                {
                    var along = points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)];
                    var side = points[i].Cross(along).Normalized() * (float)(half * Math.PI / 180 * (n == 0 ? 1 : 0.6));
                    var t = (float)i / (points.Count - 1);
                    var share = (n == 0 ? 1 : 0.55f) * Mathf.SmoothStep(0, 0.12f, t) * (n == 0 ? Mathf.SmoothStep(1, 0.8f, t) : 1 - t);
                    foreach (var s in new[] { -1, 1 })
                    {
                        at.Add(points[i] + s * side);
                        uv.Add(new Vector2(s, share));
                    }
                    if (i > 0)
                    {
                        var a = first + 2 * i;
                        triangles.AddRange(new[] { a - 2, a - 1, a + 1, a - 2, a + 1, a });
                    }
                }
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = at.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = triangles.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        // The corners are directions; CAMERA_POSITION_WORLD is the middle of both eyes in a headset, so the sky has no depth.
        private const string Head = """
            shader_type spatial;
            render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, blend_mix, world_vertex_coords;

            uniform vec4 flash_colour : source_color = vec4(1.0);
            uniform float light = 0.0;
            varying vec3 way;

            """;

        // The pictures are laid out as in Godot's sky.glsl. Only clouds light up: near the place of the lightning much, elsewhere a little,
        // and their own folds stay visible, because the light multiplies them.
        private const string CloudShader = """
            uniform sampler2D far_sky : source_color, filter_linear, repeat_enable;
            uniform sampler2D near_sky : source_color, filter_linear, repeat_enable;
            uniform float most = 0.0;
            uniform float near = 0.0;
            uniform float day = 1.0;
            uniform vec3 towards = vec3(0.0, 0.26, -0.97);

            void vertex() {
                way = VERTEX;
                VERTEX = CAMERA_POSITION_WORLD + 192.0 * VERTEX;
            }

            void fragment() {
                vec3 d = normalize(way);
                vec2 at = vec2(atan(d.x, -d.z) / TAU, acos(clamp(d.y, -1.0, 1.0)) / PI);
                vec3 own = mix(textureLod(far_sky, at, 0.0).rgb, textureLod(near_sky, at, 0.0).rgb, near) * day;
                float close = max(dot(d, towards), 0.0);
                float cloud = smoothstep(0.04, 0.16, d.y);
                float shine = light * cloud * (0.12 + 0.33 * pow(close, 6.0) + 0.55 * pow(close, 40.0));
                float fold = clamp(dot(own, vec3(0.2126, 0.7152, 0.0722)) * 9.0, 0.35, 1.0);
                ALBEDO = own + vec3(0.87, 0.92, 1.0) * most * shine * fold; // at most `most`: StormShow.CloudLight
            }
            """;

        private const string BoltShader = """
            void vertex() {
                way = vec3(0.0);
                VERTEX = CAMERA_POSITION_WORLD + 190.0 * VERTEX;
            }

            void fragment() {
                float off = abs(UV.x);
                float line = smoothstep(0.17, 0.05, off) + 0.16 * pow(1.0 - off, 2.0);
                ALBEDO = flash_colour.rgb;
                ALPHA = clamp(line, 0.0, 1.0) * UV.y * smoothstep(0.25, 1.0, light) * 0.85;
            }
            """;
    }
}
