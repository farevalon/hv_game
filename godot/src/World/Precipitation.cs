#nullable enable

using System;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Falling rain with its splashes, falling snow (T-434) or fine volcanic ash (T-456): one still mesh of small cards each, which the graphics card moves and
    /// repeats around the camera, so the processor does nothing per drop. It thins out when the weather stops at a station and comes back at
    /// the next, never at once. Nothing falls below the kiosk's roof. Only to look at: no collider, no aim, no shadow.
    /// </summary>
    public partial class Precipitation : Node3D
    {
        /// <summary>Time until the rain or snow has stopped or is back, seconds.</summary>
        public const double FadeS = 3;

        /// <summary>Rain is made of more, thinner streaks than snow has flakes.</summary>
        private const double RainPerFlake = 1.8;

        /// <summary>Ash is finer and denser than snow.</summary>
        private const double AshPerFlake = 1.7;

        private const float ReachM = 60; // the meshes follow the camera in the shader: never cull them

        private ShaderMaterial _drops = null!;
        private ShaderMaterial? _splashes;
        private MeshInstance3D _falling = null!;
        private MeshInstance3D? _hits;
        private double _clock = 100; // the sky is full from the first picture on
        private int _count;
        private double _more = 1;

        /// <summary>For Godot only.</summary>
        public Precipitation() { }

        /// <summary>True while it falls (not where the weather has stopped).</summary>
        public Func<bool> Falls { get; set; } = () => true;

        /// <summary>How hard it falls while it does, 0-1 (a storm's rain grows, T-449).</summary>
        public Func<double> Strength { get; set; } = () => 1;

        /// <summary>The light on the drops, 1 in daylight (an outage dims it with the sky).</summary>
        public Func<float> Light { get; set; } = () => 1;

        /// <summary>How much falls now, 0-1.</summary>
        public double Amount { get; private set; } = 1;

        /// <summary>The drops of the quality (<see cref="GraphicsQuality.Drops"/>) shown now.</summary>
        public int Count => _count;

        /// <summary>Nothing falls yet.</summary>
        public void StartDry() => Amount = 0;

        /// <summary>It is over, at once (behind a black view).</summary>
        public void Dry()
        {
            (Falls, Amount, Visible) = (() => false, 0, false);
        }

        /// <summary>What falls in <paramref name="look"/> outside <paramref name="roof"/>, or null; <paramref name="wind"/> drives the rain aslant.</summary>
        public static Precipitation? For(WeatherLook look, GroundCover.Roof? roof, bool wind = false)
        {
            if (look.Falls == Falling.Nothing)
            {
                return null;
            }
            var rain = look.Falls == Falling.Rain;
            var node = new Precipitation { Name = look.Falls.ToString() };
            node._drops = look.Falls switch
            {
                Falling.Rain => Make(RainShader, 0xdde6eeu, roof),
                Falling.Ash => Make(AshShader, 0x655f57u, roof), // darker than the air, so that nobody takes it for snow
                _ => Make(SnowShader, 0xf8fafcu, roof),
            };
            node._more = rain ? RainPerFlake : look.Falls == Falling.Ash ? AshPerFlake : 1;
            if (rain)
            {
                node._drops.SetShaderParameter("fall", wind ? new Vector3(1.9f, -9.4f, 3.1f) : new Vector3(0.9f, -9f, -1.3f)); // the storm comes from the north
            }
            node._falling = Draw("Falling", node._drops);
            node.AddChild(node._falling);
            if (rain)
            {
                node._splashes = Make(SplashShader, 0xdfe7edu, roof);
                node._hits = Draw("Splashes", node._splashes);
                node.AddChild(node._hits);
            }
            return node;
        }

        /// <summary>Draws <paramref name="count"/> drops or flakes (the graphics quality).</summary>
        public void Show(int count)
        {
            if (count == _count)
            {
                return;
            }
            _count = count;
            _falling.Mesh = Cards((int)(_more * count));
            if (_hits != null)
            {
                _hits.Mesh = Cards(count / 5);
            }
        }

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            _clock += delta;
            Amount = Mathf.MoveToward(Amount, Falls() ? Strength() : 0, delta / FadeS);
            Visible = Amount > 0;
            foreach (var material in new[] { _drops, _splashes })
            {
                material?.SetShaderParameter("clock", (float)_clock);
                material?.SetShaderParameter("amount", (float)Amount);
                material?.SetShaderParameter("light", Light());
            }
        }

        private static ShaderMaterial Make(string code, uint colour, GroundCover.Roof? roof)
        {
            var m = new ShaderMaterial { Shader = new Shader { Code = Head + code }, RenderPriority = 1 }; // after smoke and glass
            m.SetShaderParameter("colour", Materials.Displayed(colour));
            if (roof is { } r)
            {
                m.SetShaderParameter("roof_at", new Vector4((float)r.X, (float)r.Z, (float)r.Cos, (float)r.Sin));
                m.SetShaderParameter("roof_size", new Vector3((float)r.HalfW, (float)r.HalfD, (float)r.Top));
            }
            return m;
        }

        private static MeshInstance3D Draw(string name, Material material) => new()
        {
            Name = name,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = new Aabb(-ReachM * Vector3.One, 2 * ReachM * Vector3.One),
        };

        /// <summary>Cards whose corners all lie at one random place of the unit cube; the shader spreads them.</summary>
        internal static ArrayMesh Cards(int count)
        {
            var random = new Random(434);
            var (at, corner, own, triangles) = (new Vector3[4 * count], new Vector2[4 * count], new Vector2[4 * count], new int[6 * count]);
            for (var i = 0; i < count; i++)
            {
                var place = new Vector3(random.NextSingle(), random.NextSingle(), random.NextSingle());
                var number = new Vector2(random.NextSingle(), random.NextSingle());
                for (var c = 0; c < 4; c++)
                {
                    (at[4 * i + c], own[4 * i + c], corner[4 * i + c]) = (place, number, new Vector2(c is 1 or 2 ? 1 : 0, c / 2));
                }
                new[] { 0, 1, 2, 0, 2, 3 }.CopyTo(triangles, 6 * i);
                for (var t = 0; t < 6; t++)
                {
                    triangles[6 * i + t] += 4 * i;
                }
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = at;
            arrays[(int)Mesh.ArrayType.TexUV] = corner;
            arrays[(int)Mesh.ArrayType.TexUV2] = own;
            arrays[(int)Mesh.ArrayType.Index] = triangles;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        // UV = the card's corner, UV2 = two random numbers of the drop. A card narrower than a pixel is drawn one pixel wide and
        // fainter instead: thin lines would flicker. CAMERA_POSITION_WORLD is the middle of both eyes in a headset.
        private const string Head = """
            shader_type spatial;
            render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, blend_mix;

            uniform vec4 colour : source_color = vec4(1.0);
            uniform float clock = 0.0;
            uniform float amount = 1.0;
            uniform float light = 1.0;
            uniform vec4 roof_at = vec4(0.0, 0.0, 1.0, 0.0);
            uniform vec3 roof_size = vec3(0.0);
            varying float seen;

            bool under_roof(vec3 p) {
                vec2 d = p.xz - roof_at.xy;
                vec2 q = abs(vec2(d.x * roof_at.z - d.y * roof_at.w, d.x * roof_at.w + d.y * roof_at.z));
                return p.y < roof_size.z && q.x < roof_size.x && q.y < roof_size.y;
            }

            """;

        private const string RainShader = """
            const vec3 BOX = vec3(16.0, 9.0, 16.0);
            uniform vec3 fall = vec3(0.9, -9.0, -1.3);

            void vertex() {
                vec3 eye = CAMERA_POSITION_WORLD;
                vec3 p = VERTEX * BOX + fall * (0.86 + 0.28 * UV2.x) * clock;
                p.xz = eye.xz + mod(p.xz - eye.xz, BOX.xz) - 0.5 * BOX.xz;
                p.y = mod(p.y, BOX.y);
                float away = distance(p, eye);
                float pixel = 2.0 * away / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
                float width = 0.0035;
                float drawn = max(width, 1.1 * pixel);
                seen = 0.46 * mix(0.4, 1.0, width / drawn) * smoothstep(0.5, 1.6, away)
                    * (1.0 - smoothstep(0.42 * BOX.x, 0.5 * BOX.x, length(p.xz - eye.xz))) * step(UV2.y, amount);
                if (amount <= 0.0 || under_roof(p)) {
                    seen = 0.0;
                }
                vec3 along = normalize(fall);
                vec3 side = normalize(cross(along, p - eye));
                VERTEX = seen > 0.0 ? p + side * (UV.x - 0.5) * drawn + along * (UV.y - 0.5) * (0.3 + 0.25 * UV2.x) : p;
            }

            void fragment() {
                ALBEDO = colour.rgb * light;
                ALPHA = seen * smoothstep(0.0, 0.35, UV.y) * smoothstep(1.0, 0.9, UV.y) * (1.0 - abs(2.0 * UV.x - 1.0) * 0.6);
            }
            """;

        private const string SnowShader = """
            const vec3 BOX = vec3(15.0, 7.0, 15.0);
            const vec3 FALL = vec3(0.25, -0.95, -0.35);

            void vertex() {
                vec3 eye = CAMERA_POSITION_WORLD;
                vec3 p = VERTEX * BOX + FALL * (0.7 + 0.6 * UV2.x) * clock;
                p.x += 0.22 * sin(clock * (0.7 + UV2.y) + 40.0 * UV2.x);
                p.z += 0.22 * cos(clock * (0.6 + UV2.x) + 40.0 * UV2.y);
                p.xz = eye.xz + mod(p.xz - eye.xz, BOX.xz) - 0.5 * BOX.xz;
                p.y = mod(p.y, BOX.y);
                float away = distance(p, eye);
                float pixel = 2.0 * away / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
                float size = 0.016 + 0.018 * UV2.x;
                float drawn = max(size, 2.4 * pixel);
                seen = 0.95 * smoothstep(0.35, 1.1, away)
                    * (1.0 - smoothstep(0.4 * BOX.x, 0.5 * BOX.x, length(p.xz - eye.xz))) * step(fract(7.13 * UV2.y), amount);
                if (amount <= 0.0 || under_roof(p)) {
                    seen = 0.0;
                }
                vec3 look = normalize(p - eye);
                vec3 side = normalize(cross(look, vec3(0.0, 1.0, 0.001)));
                VERTEX = seen > 0.0 ? p + (side * (UV.x - 0.5) + cross(side, look) * (UV.y - 0.5)) * drawn : p;
            }

            void fragment() {
                ALBEDO = colour.rgb * light;
                ALPHA = seen * smoothstep(1.0, 0.35, 2.0 * length(UV - 0.5));
            }
            """;

        // Fine, dry grains: small, dark and many. They sink straight and slowly, carried a little by the air, and never tumble like flakes.
        private const string AshShader = """
            const vec3 BOX = vec3(12.0, 6.5, 12.0);
            const vec3 FALL = vec3(0.13, -0.62, -0.19);

            void vertex() {
                vec3 eye = CAMERA_POSITION_WORLD;
                vec3 p = VERTEX * BOX + FALL * (0.75 + 0.5 * UV2.x) * clock;
                p.x += 0.05 * sin(clock * 0.5 + 40.0 * UV2.y);
                p.xz = eye.xz + mod(p.xz - eye.xz, BOX.xz) - 0.5 * BOX.xz;
                p.y = mod(p.y, BOX.y);
                float away = distance(p, eye);
                float pixel = 2.0 * away / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
                float size = 0.004 + 0.004 * UV2.x;
                float drawn = max(size, 1.7 * pixel);
                seen = 0.8 * mix(0.5, 1.0, size / drawn) * smoothstep(0.4, 1.2, away)
                    * (1.0 - smoothstep(0.4 * BOX.x, 0.5 * BOX.x, length(p.xz - eye.xz))) * step(fract(7.13 * UV2.y), amount);
                if (amount <= 0.0 || under_roof(p)) {
                    seen = 0.0;
                }
                vec3 look = normalize(p - eye);
                vec3 side = normalize(cross(look, vec3(0.0, 1.0, 0.001)));
                VERTEX = seen > 0.0 ? p + (side * (UV.x - 0.5) + cross(side, look) * (UV.y - 0.5)) * drawn : p;
            }

            void fragment() {
                ALBEDO = colour.rgb * light;
                ALPHA = seen * smoothstep(1.0, 0.45, 2.0 * length(UV - 0.5));
            }
            """;

        private const string SplashShader = """
            const float AREA = 13.0;
            const float HEIGHT = 0.035; // just above the walkway
            varying float age;
            varying float kind;

            float number(vec2 p) {
                return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
            }

            void vertex() {
                vec3 eye = CAMERA_POSITION_WORLD;
                float turn = clock * (2.6 + 1.2 * UV2.y) + UV2.x;
                float count = mod(floor(turn), 997.0);
                age = fract(turn);
                kind = step(0.5, UV2.y);
                vec2 place = vec2(number(VERTEX.xy + count * 0.017), number(VERTEX.yz + count * 0.013)) * AREA;
                vec3 p = vec3(0.0, HEIGHT, 0.0);
                p.xz = eye.xz + mod(place - eye.xz, AREA) - 0.5 * AREA;
                float away = distance(p, eye);
                seen = 0.55 * (1.0 - age) * (1.0 - smoothstep(0.35 * AREA, 0.5 * AREA, length(p.xz - eye.xz))) * step(fract(7.13 * UV2.x), amount);
                if (amount <= 0.0 || under_roof(p)) {
                    seen = 0.0;
                }
                float size = 0.03 + 0.11 * age;
                vec2 corner = UV - 0.5;
                vec3 side = normalize(vec3(p.z - eye.z, 0.0, eye.x - p.x));
                vec3 ring = vec3(corner.x, 0.0, corner.y) * size;
                vec3 crown = side * corner.x * 0.05 + vec3(0.0, UV.y * 0.07 * sin(3.14159 * age), 0.0);
                VERTEX = seen > 0.0 ? p + mix(ring, crown, kind) : p;
            }

            void fragment() {
                float r = 2.0 * length(UV - 0.5);
                float ring = smoothstep(0.55, 0.8, r) * smoothstep(1.0, 0.85, r);
                vec2 q = vec2(2.0 * UV.x - 1.0, UV.y);
                float crown = smoothstep(0.35, 0.0, abs(abs(q.x) - 0.25 - 0.6 * q.y)) * (1.0 - q.y);
                ALBEDO = colour.rgb * light;
                ALPHA = seen * mix(ring, crown, kind);
            }
            """;
    }
}
