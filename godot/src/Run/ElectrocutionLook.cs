#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using HvGame.Ui;

namespace HvGame.Run
{
    /// <summary>The worker's body in one frame of the electrocution (player.js <c>animateModelElectrocution</c>).</summary>
    /// <param name="ShockSeconds">Time in the shock clip, which loops.</param>
    /// <param name="CollapseSeconds">Time in the collapse clip.</param>
    /// <param name="Collapse">Weight of the collapse over the shock, 0..1.</param>
    /// <param name="Offset">The body's shift in the rig's frame, metres: a tremor, then thrown back from the part to the ground.</param>
    /// <param name="Yaw">The body's direction in the rig's frame, radians.</param>
    /// <param name="Glow">Brightness of the blue glow over the body, 0..1.</param>
    public readonly record struct ElectrocutionBody(double ShockSeconds, double CollapseSeconds, double Collapse,
        (double X, double Y, double Z) Offset, double Yaw, double Glow)
    {
        /// <summary>Turn around the lying body's long axis, radians (<see cref="BurnLook"/>).</summary>
        public double Roll { get; init; }

        /// <summary>How far the hands are over the face, 0..1.</summary>
        public double Fold { get; init; }

        /// <summary>Soot on the clothes, 0..1.</summary>
        public double Soot { get; init; }
    }

    /// <summary>What the electrocution does to the camera (main.js <c>animateDeath</c>, controls.js <c>effect</c>).</summary>
    /// <param name="Fall">Share of the way from the player's view to the view of the end of the fall, 0..1.</param>
    /// <param name="Pivot">Where the pivot goes, in the rig's frame, metres.</param>
    /// <param name="Pitch">The pitch at the end, radians.</param>
    /// <param name="Yaw">The turn around the body at the end, radians.</param>
    public readonly record struct ElectrocutionCamera(double ShakeX, double ShakeY, double Fall,
        (double X, double Y, double Z) Pivot, double Pitch, double Yaw, double Roll, double PullOut)
    {
        /// <summary><paramref name="from"/> moved towards <paramref name="to"/> by <see cref="Fall"/>.</summary>
        public double Towards(double from, double to) => from + (to - from) * Fall;
    }

    /// <summary>
    /// The electrocution sequence in the scene as a function of the seconds since its start, pure: the arc and its light,
    /// the body and the camera. Everything that pulses (light, the body's glow) is
    /// <see cref="FlashSchedule.Opacity"/>, so it pulses together with the full-view flash: at most 2.5 flashes a second, or
    /// one steady fade with "Reduce flashing" (WCAG 2.3.1). v1's body flickers at random each frame; that is left out.
    /// </summary>
    public static class ElectrocutionLook
    {
        /// <summary>The arc's length in time (main.js <c>lightning.strike(..., 0.6)</c>).</summary>
        public const double ArcSeconds = 0.6;

        /// <summary>The arc ends this far above the feet (main.js: the chest).</summary>
        public const double ChestM = 1.25;

        /// <summary>
        /// The arc's light at full brightness, in Godot's units (1 shows a white face as white): it lights the
        /// surroundings up without bleaching them (v1's 70 at 12 m turned cabinet, ground and worker white).
        /// </summary>
        public const double LightEnergy = 0.5;

        /// <summary>Reach of the arc's light, metres.</summary>
        public const double LightRangeM = 5;

        /// <summary>Strength of the glow over the body: the worker's clothes stay recognisable.</summary>
        public const double BodyGlow = 0.25;

        /// <summary>Bolts of the arc; the first is the thick one.</summary>
        public const int Bolts = 3;

        /// <summary>Straight pieces of a bolt (a power of two: it is halved again and again).</summary>
        public const int Segments = 16;

        /// <summary>Side branches of a bolt, and the pieces of each.</summary>
        public const int Branches = 2, BranchSegments = 5;

        /// <summary>Pieces of the whole arc.</summary>
        public const int Pieces = Bolts * (Segments + Branches * BranchSegments);

        /// <summary>
        /// The shader of a piece: a card along the instance's y axis that turns its face to the camera, white in the middle with a
        /// blue-violet glow that fades out softly to both sides. <c>level</c> is <see cref="BoltLevel"/>.
        /// </summary>
        public const string Shader = @"
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled;

uniform float level = 1.0;
uniform vec3 edge : source_color;

void vertex() {
	vec3 along = MODEL_MATRIX[1].xyz;
	vec3 eye = CAMERA_POSITION_WORLD - MODEL_MATRIX[3].xyz;
	vec3 side = normalize(cross(along, eye) + vec3(0.000001, 0.0, 0.0));
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
		vec4(side * length(MODEL_MATRIX[0].xyz), 0.0),
		vec4(along, 0.0),
		vec4(normalize(cross(side, along)), 0.0),
		MODEL_MATRIX[3]);
}

void fragment() {
	float off = abs(UV.x * 2.0 - 1.0);
	float core = 1.0 - smoothstep(0.1, 0.24, off);
	float glow = (1.0 - off) * (1.0 - off);
	ALBEDO = mix(edge, vec3(1.0), core);
	ALPHA = level * max(core, 0.6 * glow);
}
";

        /// <summary>How far the body is thrown back, metres.</summary>
        public const double ThrownBackM = 1.1;

        /// <summary>Brightness of the arc's light and the body's glow at <paramref name="t"/>.</summary>
        public static double ArcLevel(double t, bool reduced) => FlashSchedule.Opacity(t, reduced, ArcSeconds);

        /// <summary>
        /// Opacity of the bolts at <paramref name="t"/>: they stand steadily for the arc's whole time and fade out once, so
        /// that they can be seen between the pulses of the flash and add no flash of their own.
        /// </summary>
        public static double BoltLevel(double t, bool reduced) => t < 0 || t >= ArcSeconds ? 0
            : reduced ? ArcLevel(t, true) / FlashSchedule.ReducedPeak : Math.Min(1, (ArcSeconds - t) / 0.15);

        /// <summary>
        /// The corners of bolt <paramref name="bolt"/> in its jagged shape number <paramref name="shape"/>
        /// (<see cref="FlashSchedule.BoltShape"/>). It starts exactly at the live part; the first ends at the chest, the
        /// others bow out to either side and end at the arms, so that the worker's body does not cover them from behind.
        /// </summary>
        public static Vector3[] Bolt(Vector3 from, Vector3 to, int bolt, int shape)
        {
            var random = new Random(shape * Bolts + bolt + 1);
            var away = Vector3.Cross(to - from, Vector3.UnitY);
            var side = (away.LengthSquared() > 1e-6f ? Vector3.Normalize(away) : Vector3.UnitX) * (bolt switch { 0 => 0, 1 => 1, _ => -1 });
            var points = new Vector3[Segments + 1];
            (points[0], points[Segments]) = (from, to + side * 0.24f);
            // Large bends first, then ever smaller ones between them, as a real discharge.
            var jag = Math.Max(0.1f, Vector3.Distance(from, to) * 0.16f);
            for (var step = Segments; step > 1; step /= 2, jag *= 0.55f)
            {
                for (var i = step / 2; i < Segments; i += step)
                {
                    points[i] = (points[i - step / 2] + points[i + step / 2]) / 2 + jag * Any(random);
                }
            }
            for (var i = 1; i < Segments; i++)
            {
                points[i] += side * (0.25f * MathF.Sin(MathF.PI * i / Segments));
            }
            return points;
        }

        /// <summary>
        /// Every piece of the arc in shape <paramref name="shape"/>: the bolts, thinner towards the worker, and their side
        /// branches, which thin out to nothing. <c>Width</c> is that of the glow, metres; the bright core is a sixth of it.
        /// </summary>
        public static IReadOnlyList<(Vector3 From, Vector3 To, float Width)> Arc(Vector3 from, Vector3 to, int shape)
        {
            var pieces = new List<(Vector3, Vector3, float)>(Pieces);
            for (var bolt = 0; bolt < Bolts; bolt++)
            {
                var points = Bolt(from, to, bolt, shape);
                var random = new Random(shape * Bolts + bolt + 101);
                float Width(float share) => (bolt == 0 ? 0.11f : 0.07f) * (1 - 0.5f * share);
                for (var i = 0; i < Segments; i++)
                {
                    pieces.Add((points[i], points[i + 1], Width((float)i / Segments)));
                }
                for (var branch = 0; branch < Branches; branch++)
                {
                    var at = Segments / 4 + branch * Segments / 3 + random.Next(3);
                    var along = points[at + 1] - points[at - 1];
                    var length = MathF.Max(0.05f, Vector3.Distance(from, to) / Segments);
                    var way = Vector3.Normalize(along + 1.4f * along.Length() * Any(random) * 2 + new Vector3(0, 1e-4f, 0)) * length;
                    var tip = points[at];
                    for (var i = 0; i < BranchSegments; i++)
                    {
                        var next = tip + way + length * 0.7f * Any(random);
                        pieces.Add((tip, next, Width((float)at / Segments) * 0.6f * (1 - (float)i / BranchSegments)));
                        tip = next;
                    }
                }
            }
            return pieces;
        }

        /// <summary>A random offset, ±0.5 on each axis.</summary>
        private static Vector3 Any(Random random) => new(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);

        /// <summary>From here on the worker lies still on the ground, seconds; well before the fade to black (2.5 s).</summary>
        public const double DownSeconds = ArcSeconds + 0.9;

        /// <summary>The body at <paramref name="t"/>: it jerks while the arc burns, then falls as <paramref name="plan"/> says and stays down.</summary>
        public static ElectrocutionBody Body(double t, FallPlan plan, bool reduced)
        {
            var glow = ArcLevel(t, reduced);
            var shock = Math.Max(0, t) * 3;
            if (t < ArcSeconds)
            {
                return new ElectrocutionBody(shock, 0, 0,
                    (0.04 * Tremor(t, 71), 0.05 + 0.04 * Tremor(t, 83), 0.04 * Tremor(t, 97)), plan.Facing, glow);
            }
            var since = t - ArcSeconds;
            var thrown = FlashSchedule.Smooth(since / 0.6);
            var air = Math.Sin(Math.PI * Math.Min(since / 0.6, 1)) * 0.25;
            var drop = Math.Min(plan.Elevation, 4.905 * since * since); // free fall from a ladder
            var yaw = plan.Facing + plan.Turn * thrown;
            var back = plan.Back * thrown;
            return new ElectrocutionBody(shock, since * 1.2, Math.Min(1, since / 0.15),
                (Math.Sin(plan.Facing + plan.Turn) * back, air - drop, Math.Cos(plan.Facing + plan.Turn) * back), yaw, glow);
        }

        /// <summary>
        /// The camera at <paramref name="t"/>. Third person: it follows the body and looks down at it from the plan's free
        /// side. First person: the view sinks to the ground where the body lies and tilts. With "Reduce flashing" it does
        /// not shake (v1 shakes it), and the first-person view sinks more slowly and tilts less.
        /// </summary>
        public static ElectrocutionCamera Camera(double t, FallPlan plan, bool firstPerson, bool reduced)
        {
            var shake = reduced || t < 0 || t >= 0.9 ? 0 : 0.02 + 0.07 * (1 - t / 0.9);
            var fall = FlashSchedule.Smooth((t - ArcSeconds) / (reduced ? 1.6 : 1.0));
            var (x, y) = (shake * Tremor(t, 89), shake * Tremor(t, 107));
            return Follow(plan, firstPerson, fall, (reduced ? 0.5 : 1.2) * fall, x, y);
        }

        /// <summary>The camera <paramref name="fall"/> of the way to the lying body of <paramref name="plan"/>.</summary>
        internal static ElectrocutionCamera Follow(FallPlan plan, bool firstPerson, double fall, double roll, double x, double y)
        {
            var (mx, mz) = plan.Middle;
            return firstPerson
                ? new ElectrocutionCamera(x, y, fall, (mx, 0.3 - plan.Elevation, mz), -0.3, 0, roll, 0)
                : new ElectrocutionCamera(x, y, fall, (mx, 0.6 - plan.Elevation, mz), -0.6, plan.CameraTurn, 0, 1.2 * fall);
        }

        /// <summary>A quick irregular wobble in −1..1 (v1: random numbers each frame).</summary>
        private static double Tremor(double t, double rate) => 0.6 * Math.Sin(t * rate) + 0.4 * Math.Sin(t * rate * 1.7 + rate);
    }
}
