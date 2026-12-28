#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.World
{
    /// <summary>
    /// The look of flames and smoke as data, pure (T-378): the shader of a soft flame on a card that turns towards the
    /// camera, where C11's flames stand, and the shape of a smoke puff. <see cref="Flames"/> makes the Godot resources.
    /// </summary>
    public static class FlameLook
    {
        /// <summary>
        /// The edge's coarse pattern climbs by this many noise cells in a second, the fine one by twice as many. A place gets
        /// brighter and darker once in two cells at most, so 1.2 and 2.4 times a second: below 3 (WCAG 2.3.1).
        /// </summary>
        public const double CellsPerSecond = 2.4;

        /// <summary>Fine cells for each coarse one.</summary>
        public const double Fine = 2;

        /// <summary>Colours at the tip and edge, in the middle and at the base.</summary>
        public const uint Tip = 0xc24a0f, Middle = 0xff8b26, Base = 0xffe695;

        /// <summary>
        /// The flame's shader: the unit card stands on its origin (x ±0.5, y 0 to 1) and turns about the vertical axis. <c>clock</c> moves the
        /// edge; standing still it is a still picture ("Reduce flashing"). Each instance of a MultiMesh looks different, and
        /// with <c>by_place</c> 1 each place does (for flames that do not move).
        /// </summary>
        public static readonly string Shader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform float clock = 0.0;
uniform float by_place = 0.0;
uniform vec3 tip : source_color;
uniform vec3 middle : source_color;
uniform vec3 base : source_color;
varying float seed;

float hash(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	vec3 foot = MODEL_MATRIX[3].xyz;
	vec3 eye = CAMERA_POSITION_WORLD - foot;
	vec3 side = normalize(vec3(eye.z, 0.0, -eye.x) + vec3(0.00001, 0.0, 0.0));
	seed = float(INSTANCE_ID) * 0.37 + by_place * dot(foot.xz, vec2(1.7, 2.3));
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		vec4(side * length(MODEL_MATRIX[0].xyz), 0.0),
		vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
		vec4(cross(side, vec3(0.0, 1.0, 0.0)), 0.0),
		MODEL_MATRIX[3]);
}

void fragment() {
	float x = UV.x * 2.0 - 1.0;
	float y = 1.0 - UV.y;
	vec2 p = vec2(x * 1.1 + seed * 5.0 + 40.0, y * 2.0 - clock * CELLS + seed * 11.0 + 800.0);
	float n = noise(p) * 0.65 + noise(p * FINE) * 0.35;
	x += (n - 0.5) * 1.3 * y;
	float half_width = 0.95 * (0.6 + 0.4 * smoothstep(0.0, 0.25, y)) * pow(1.0 - y, 0.7);
	float inside = 1.0 - abs(x) / max(half_width, 0.001);
	float body = smoothstep(0.0, 0.75, inside - (n - 0.35) * 0.6 * y);
	float heat = clamp(body * (1.1 - y), 0.0, 1.0);
	ALBEDO = mix(mix(tip, middle, smoothstep(0.05, 0.45, heat)), base, smoothstep(0.45, 1.0, heat));
	ALPHA = 0.92 * body * (1.0 - smoothstep(0.75, 1.0, y)) * smoothstep(0.0, 0.1, y);
}
".Replace("CELLS", FormattableString.Invariant($"{CellsPerSecond:0.0###}")).Replace("FINE", FormattableString.Invariant($"{Fine:0.0###}"));

        /// <summary>The clock wraps after this many seconds, so that the noise stays exact in a long run.</summary>
        public const double ClockSeconds = 300;

        /// <summary>Half the width of one of C11's flames, metres; they overlap.</summary>
        public const float CabinetRadius = 0.14f;

        /// <summary>
        /// C11's five flames at rest in the frame of stations.js:910 <c>flames</c>: x, z and height, metres. Together they
        /// fill the box of the heat rule (<c>StationPlan.Flames</c>), like v1's cones.
        /// </summary>
        public static readonly IReadOnlyList<(float X, float Z, float Height)> Cabinet = MakeCabinet();

        private static (float, float, float)[] MakeCabinet()
        {
            var flames = new (float, float, float)[5];
            for (var i = 0; i < flames.Length; i++)
            {
                flames[i] = ((i - 2) * 0.145f, 0.03f, 0.45f + 0.25f * (float)Math.Pow(Math.Sin(i * 2.3), 2));
            }
            return flames;
        }

        /// <summary>Where the foot of C11's flames, the foot of its smoke and its light are in the station's frame (stations.js:977-996), metres.</summary>
        public static readonly System.Numerics.Vector3 FlamesAt = new(0, 0.22f, 0.25f), SmokeAt = new(0, 0.9f, 0.1f), LightAt = new(0, 0.6f, 0.6f);

        /// <summary>The firelight's colour (stations.js:992 <c>PointLight(0xff7a1a, 2.5, 4, 2)</c>).</summary>
        public const uint LightColour = 0xff7a1a;

        /// <summary>The firelight's reach, metres.</summary>
        public const float LightRangeM = 4;

        /// <summary>The smoke's size of a puff, how far it rises, and how far the wind takes it towards -z, metres.</summary>
        public const float PuffM = 0.54f, RiseM = 2.2f, DriftM = 0.9f; // v1's balls of 0.36 m; the outer third of a card is nearly clear

        /// <summary>Height factor of flame <paramref name="i"/>: it sways twice a second by a tenth; steady with "Reduce flashing".</summary>
        public static double Sway(double t, int i, bool reduced) => reduced ? 1 : 1 + 0.1 * Math.Sin(t * 12 + i * 1.7);

        /// <summary>Opacity of a smoke puff at (<paramref name="x"/>, <paramref name="y"/>) in −1..1: ragged and soft, nothing at the rim.</summary>
        public static double Puff(double x, double y)
        {
            var wave = 0.5 + 0.25 * Math.Sin(5.1 * x + 1.3 * Math.Sin(3.7 * y)) + 0.25 * Math.Sin(6.3 * y + 2.1 * Math.Sin(2.9 * x) + 1);
            var fall = Math.Max(0, 1 - Math.Sqrt(x * x + y * y));
            return fall * fall * (3 - 2 * fall) * (0.55 + 0.45 * wave);
        }
    }
}
