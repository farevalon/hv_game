#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The free-spot search of controls.js <c>pushOut</c> (T-91), pure: if the body at (x, z) overlaps an obstacle,
    /// find the nearest free spot in rings of <see cref="StepM"/> up to <see cref="MaxRadiusM"/>, preferring spots that
    /// <c>accept</c> allows (GameRunner's callers pass "not in a violation" from the rules' <c>VerdictAt</c>); if none is
    /// accepted, the nearest free one. No rules here: what counts as free and acceptable comes from the caller.
    /// </summary>
    public static class PushOut
    {
        /// <summary>Ring spacing and spacing along a ring, metres (controls.js: 5 cm).</summary>
        public const double StepM = 0.05;

        /// <summary>Largest ring, metres (controls.js: 3 m).</summary>
        public const double MaxRadiusM = 3.0;

        /// <summary>
        /// Where to put the body standing at (<paramref name="x"/>, <paramref name="z"/>): null if it is already free
        /// (nothing to do) or no free spot exists within <see cref="MaxRadiusM"/>.
        /// </summary>
        public static (double X, double Z)? Find(double x, double z, Func<double, double, bool> isFree,
            Func<double, double, bool>? accept = null)
        {
            if (isFree == null)
            {
                throw new ArgumentNullException(nameof(isFree));
            }
            if (isFree(x, z))
            {
                return null;
            }
            (double X, double Z)? fallback = null;
            // controls.js: for (let r = 0.05; r <= 3; r += 0.05) — the same float steps.
            for (var r = StepM; r <= MaxRadiusM; r += StepM)
            {
                var n = (int)Math.Ceiling(2 * Math.PI * r / StepM);
                for (var i = 0; i < n; i++)
                {
                    var a = 2 * Math.PI * i / n;
                    var px = x + r * Math.Cos(a);
                    var pz = z + r * Math.Sin(a);
                    if (!isFree(px, pz))
                    {
                        continue;
                    }
                    if (accept == null || accept(px, pz))
                    {
                        return (px, pz);
                    }
                    fallback ??= (px, pz);
                }
            }
            return fallback;
        }
    }
}
