#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Player
{
    /// <summary>
    /// Moves the body (a circle of the rules' <see cref="Zones.BodyRadiusM"/>) over the floor among obstacle footprints,
    /// a port of controls.js <c>tryMove</c>, <c>blocked</c>, <c>isFree</c> and <c>pushOut</c> (T-295). A move into an
    /// obstacle stops with the body touching it (bisection) and sets <see cref="Bumped"/>, so the gap to conductors
    /// inside a collider is exactly what game.js's contact rule (<c>CONTACT_M</c>) relies on; the physics engine's
    /// margins would change it. Pure: the rig hands it the plans' footprints.
    /// </summary>
    public sealed class FootprintMover
    {
        private List<Box> _obstacles = new List<Box>();

        /// <summary>A mover limited to |x|, |z| ≤ <paramref name="limit"/> (main.js <c>area_m / 2 - 0.3</c>).</summary>
        public FootprintMover(double limit)
        {
            Limit = limit;
        }

        /// <summary>The movement limit, metres.</summary>
        public double Limit { get; }

        /// <summary>Feet x, metres.</summary>
        public double X { get; set; }

        /// <summary>Feet z, metres.</summary>
        public double Z { get; set; }

        /// <summary>True if an obstacle stopped the body in the last <see cref="Move"/> (reset by each move).</summary>
        public bool Bumped { get; private set; }

        /// <summary>The obstacle footprints (main.js <c>updateObstacles</c>: re-read after an effect moves one).</summary>
        public IReadOnlyList<Box> Obstacles
        {
            get => _obstacles;
            set => _obstacles = value.ToList();
        }

        /// <summary>
        /// Moves by (dx, dz), per axis so the body slides along walls (controls.js:186-187), and returns the distance
        /// moved. <see cref="Bumped"/> tells whether an obstacle stopped it.
        /// </summary>
        public double Move(double dx, double dz)
        {
            Bumped = false;
            double x0 = X, z0 = Z;
            TryMove(dx, 0);
            TryMove(0, dz);
            return Math.Sqrt((X - x0) * (X - x0) + (Z - z0) * (Z - z0));
        }

        /// <summary>controls.js:244 <c>tryMove</c>: the move within the bounds, or the largest free part of it.</summary>
        private void TryMove(double dx, double dz)
        {
            var nx = Clamp(X + dx);
            var nz = Clamp(Z + dz);
            if (!Blocked(X, Z, nx, nz))
            {
                X = nx;
                Z = nz;
                return;
            }
            Bumped = true;
            double lo = 0, hi = 1;
            for (var i = 0; i < 16; i++)
            {
                var mid = (lo + hi) / 2;
                if (Blocked(X, Z, X + (nx - X) * mid, Z + (nz - Z) * mid))
                {
                    hi = mid;
                }
                else
                {
                    lo = mid;
                }
            }
            (X, Z) = (X + (nx - X) * lo, Z + (nz - Z) * lo);
        }

        /// <summary>
        /// True if moving from (x0, z0) to (x, z) runs into an obstacle: it would overlap the box, unless the move gets
        /// out of an overlap it is already in (controls.js:271 <c>blocked</c>).
        /// </summary>
        public bool Blocked(double x0, double z0, double x, double z)
        {
            // Loops, here and in IsFree, instead of questions to the list: they run in every frame and would leave garbage each time.
            foreach (var b in _obstacles)
            {
                var after = FootprintDistance(x, z, b);
                if (after < Zones.BodyRadiusM && after <= FootprintDistance(x0, z0, b))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>True if the body at (x, z) is inside the bounds and clear of every obstacle.</summary>
        public bool IsFree(double x, double z)
        {
            if (!(Math.Abs(x) <= Limit && Math.Abs(z) <= Limit))
            {
                return false;
            }
            foreach (var b in _obstacles)
            {
                if (!(FootprintDistance(x, z, b) >= Zones.BodyRadiusM))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// If the body overlaps an obstacle, move it to the nearest free spot (rings of 5 cm up to 3 m) that
        /// <paramref name="accept"/> takes, else the nearest free one (controls.js:290 <c>pushOut</c>). True if moved.
        /// </summary>
        public bool PushOut(Func<double, double, bool>? accept = null)
        {
            if (IsFree(X, Z))
            {
                return false;
            }
            (double X, double Z)? fallback = null;
            for (var r = 0.05; r <= 3; r += 0.05)
            {
                var n = (int)Math.Ceiling(2 * Math.PI * r / 0.05);
                for (var i = 0; i < n; i++)
                {
                    var a = 2 * Math.PI * i / n;
                    double x = X + r * Math.Cos(a), z = Z + r * Math.Sin(a);
                    if (!IsFree(x, z))
                    {
                        continue;
                    }
                    if (accept == null || accept(x, z))
                    {
                        (X, Z) = (x, z);
                        return true;
                    }
                    fallback ??= (x, z);
                }
            }
            if (fallback is not { } f)
            {
                return false;
            }
            (X, Z) = f;
            return true;
        }

        /// <summary>Signed horizontal distance from (x, z) to a footprint: negative inside (controls.js:318).</summary>
        public static double FootprintDistance(double x, double z, Box b)
        {
            var inside = x > b.Min.X && x < b.Max.X && z > b.Min.Z && z < b.Max.Z;
            if (inside)
            {
                return -Math.Min(Math.Min(x - b.Min.X, b.Max.X - x), Math.Min(z - b.Min.Z, b.Max.Z - z));
            }
            var cx = Math.Max(b.Min.X, Math.Min(b.Max.X, x));
            var cz = Math.Max(b.Min.Z, Math.Min(b.Max.Z, z));
            return Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
        }

        private double Clamp(double v) => Math.Max(-Limit, Math.Min(Limit, v));
    }
}
