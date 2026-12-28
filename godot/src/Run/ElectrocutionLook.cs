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
    /// <param name="Offset">The body's shift in the rig's frame, metres: a tremor, then thrown back from the part.</param>
    /// <param name="Glow">Brightness of the blue glow over the body, 0..1.</param>
    public readonly record struct ElectrocutionBody(double ShockSeconds, double CollapseSeconds, double Collapse,
        (double X, double Y, double Z) Offset, double Glow);

    /// <summary>What the electrocution does to the camera (main.js <c>animateDeath</c>, controls.js <c>effect</c>).</summary>
    public readonly record struct ElectrocutionCamera(double ShakeX, double ShakeY, double Drop, double Roll, double Pitch, double PullOut);

    /// <summary>
    /// The electrocution sequence in the scene as a function of the seconds since its start, pure: the arc and its light,
    /// the body and the camera. Everything that changes brightness (arc, light, the body's glow) is
    /// <see cref="FlashSchedule.Opacity"/>, so it pulses together with the full-view flash: at most 2.5 flashes a second, or
    /// one steady fade with "Reduce flashing" (WCAG 2.3.1). v1's body flickers at random each frame; that is left out.
    /// </summary>
    public static class ElectrocutionLook
    {
        /// <summary>The arc's length in time (main.js <c>lightning.strike(..., 0.6)</c>).</summary>
        public const double ArcSeconds = 0.6;

        /// <summary>The arc ends this far above the feet (main.js: the chest).</summary>
        public const double ChestM = 1.25;

        /// <summary>Intensity of the arc's light at full brightness (scene.js: 70), in three.js' units.</summary>
        public const double LightIntensity = 70;

        /// <summary>Reach of the arc's light, metres.</summary>
        public const double LightRangeM = 12;

        /// <summary>Bolts of the arc; the first is the thick one.</summary>
        public const int Bolts = 3;

        /// <summary>Straight pieces of a bolt.</summary>
        public const int Segments = 14;

        /// <summary>How far the body is thrown back, metres.</summary>
        public const double ThrownBackM = 1.1;

        /// <summary>Brightness of the arc, its light and the body's glow at <paramref name="t"/>.</summary>
        public static double ArcLevel(double t, bool reduced) => FlashSchedule.Opacity(t, reduced, ArcSeconds);

        /// <summary>Core and glow radius of bolt <paramref name="bolt"/>.</summary>
        public static (float Core, float Glow) Radius(int bolt) => bolt == 0 ? (0.018f, 0.06f) : (0.009f, 0.03f);

        /// <summary>
        /// The corners of bolt <paramref name="bolt"/> from the live part to the chest in its jagged shape number
        /// <paramref name="shape"/> (<see cref="FlashSchedule.BoltShape"/>); the ends are exact.
        /// </summary>
        public static Vector3[] Bolt(Vector3 from, Vector3 to, int bolt, int shape)
        {
            var random = new Random(shape * Bolts + bolt + 1);
            var jag = Vector3.Distance(from, to) * (bolt == 0 ? 0.08f : 0.14f);
            var points = new Vector3[Segments + 1];
            for (var i = 0; i <= Segments; i++)
            {
                points[i] = Vector3.Lerp(from, to, (float)i / Segments);
                if (i > 0 && i < Segments)
                {
                    points[i] += jag * new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
                }
            }
            return points;
        }

        /// <summary>The body at <paramref name="t"/>, facing the part at <paramref name="facing"/> (radians in the rig's frame).</summary>
        public static ElectrocutionBody Body(double t, double facing, bool reduced)
        {
            var glow = ArcLevel(t, reduced);
            var shock = Math.Max(0, t) * 3;
            if (t < ArcSeconds)
            {
                return new ElectrocutionBody(shock, 0, 0,
                    (0.04 * Tremor(t, 71), 0.05 + 0.04 * Tremor(t, 83), 0.04 * Tremor(t, 97)), glow);
            }
            var since = t - ArcSeconds;
            var back = ThrownBackM * FlashSchedule.Smooth(since / 0.6);
            var air = Math.Sin(Math.PI * Math.Min(since / 0.6, 1)) * 0.25;
            return new ElectrocutionBody(shock, since * 1.2, Math.Min(1, since / 0.15),
                (Math.Sin(facing) * back, air, Math.Cos(facing) * back), glow);
        }

        /// <summary>The camera at <paramref name="t"/>; it does not shake with "Reduce flashing" (v1 shakes it).</summary>
        public static ElectrocutionCamera Camera(double t, bool firstPerson, bool reduced)
        {
            var shake = reduced || t >= 0.9 ? 0 : 0.02 + 0.07 * (1 - t / 0.9);
            var fall = FlashSchedule.Smooth((t - ArcSeconds) / 1.0);
            var (x, y) = (shake * Tremor(t, 89), shake * Tremor(t, 107));
            return firstPerson
                ? new ElectrocutionCamera(x, y, 1.3 * fall, 1.2 * fall, -0.3 * fall, 0)
                : new ElectrocutionCamera(x, y, 0, 0, -0.55 * fall, 2.5 * FlashSchedule.Smooth((t - 0.5) / 2.0));
        }

        /// <summary>A quick irregular wobble in −1..1 (v1: random numbers each frame).</summary>
        private static double Tremor(double t, double rate) => 0.6 * Math.Sin(t * rate) + 0.4 * Math.Sin(t * rate * 1.7 + rate);
    }
}
