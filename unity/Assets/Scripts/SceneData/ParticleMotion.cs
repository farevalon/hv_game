#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>One particle now: its place from where it comes, metres, its size, and its opacity (0: not there).</summary>
    public readonly struct Particle
    {
        /// <summary>Create it.</summary>
        public Particle(double x, double y, double z, double size, double opacity)
        {
            X = x;
            Y = y;
            Z = z;
            Size = size;
            Opacity = opacity;
        }

        /// <summary>x, metres.</summary>
        public double X { get; }

        /// <summary>y, metres.</summary>
        public double Y { get; }

        /// <summary>z, metres.</summary>
        public double Z { get; }

        /// <summary>Its size in sizes of a new one (smoke) or metres.</summary>
        public double Size { get; }

        /// <summary>Its opacity, 0..1.</summary>
        public double Opacity { get; }
    }

    /// <summary>
    /// Smoke, sparks and the extinguisher's cloud (T-417) as functions of the time, pure: a particle has no memory, so a paused run holds them
    /// still, and every picture of a moment is the same.
    /// </summary>
    public static class ParticleMotion
    {
        /// <summary>How often a puff of smoke rises in a second.</summary>
        public const double PlumeRate = 0.35;

        /// <summary>
        /// Puff <paramref name="i"/> of <paramref name="count"/> of a plume (version 3's <c>FireEffect</c>): it rises
        /// <paramref name="riseM"/>, drifts <paramref name="driftM"/> towards −z and grows, comes and goes softly. With a
        /// <paramref name="density"/> below 1 only that share of the puffs is there.
        /// </summary>
        public static Particle Smoke(int i, int count, double t, double riseM, double driftM, double density = 1)
        {
            var offset = (double)i / count;
            var k = (t * PlumeRate + offset) % 1; // 0 at the foot, 1 at the top
            var opacity = offset < density ? Math.Min(1, k / 0.12) * Math.Min(1, (1 - k) / 0.6) : 0;
            return new Particle(0.15 * Math.Sin((offset + k) * 6), k * riseM, -k * driftM, 0.6 + 2.2 * k, opacity);
        }

        /// <summary>
        /// Spark <paramref name="i"/> of <paramref name="count"/> that fly off one after the other for <paramref name="seconds"/>, up to
        /// <paramref name="speed"/> m/s to all sides and up, and fall; each lives at most 0.8 s.
        /// </summary>
        public static Particle Spark(int i, int count, double t, double seconds, double speed)
        {
            var age = t - seconds * i / count;
            var life = 0.8 * (0.6 + 0.4 * Any(i, 1));
            if (age < 0 || age >= life)
            {
                return default;
            }
            double turn = 2 * Math.PI * Any(i, 2), up = Any(i, 3), v = speed * (0.5 + 0.8 * Any(i, 4));
            var level = Math.Sqrt(1 - up * up) * v * age;
            return new Particle(Math.Cos(turn) * level, up * v * age - 3 * age * age, Math.Sin(turn) * level, 0.05, 1 - age / life);
        }

        /// <summary>
        /// Puff <paramref name="i"/> of <paramref name="count"/> of the white cloud from the extinguisher's horn, along +z for
        /// <paramref name="reachM"/>, <paramref name="t"/> seconds after the start; it stops coming after <paramref name="seconds"/>.
        /// </summary>
        public static Particle Spray(int i, int count, double t, double seconds, double reachM)
        {
            const double life = 0.6;
            var offset = (double)i / count * life;
            var born = Math.Floor((t - offset) / life) * life + offset; // each comes again and again
            if (born < 0 || born > seconds || t < born)
            {
                return default;
            }
            var k = (t - born) / life;
            var far = reachM * (1 - (1 - k) * (1 - k)); // slowed down by the air
            double turn = 2 * Math.PI * Any(i, 5), wide = 0.14 * far * Any(i, 6); // 8 degrees
            return new Particle(Math.Cos(turn) * wide, Math.Sin(turn) * wide - 0.1 * k * k, far, 0.1 + 0.35 * k, 0.45 * Math.Min(1, k / 0.1) * (1 - k));
        }

        // The same number in 0..1 for the same particle, always.
        private static double Any(int i, int what)
        {
            var v = Math.Sin(i * 12.9898 + what * 78.233) * 43758.5453;
            return v - Math.Floor(v);
        }
    }
}
