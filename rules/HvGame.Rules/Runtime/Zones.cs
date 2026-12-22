#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>Where a person is relative to a live part.</summary>
    public enum Zone
    {
        /// <summary>Outside the vicinity zone.</summary>
        Safe,
        /// <summary>In the vicinity zone (dl_m &lt; distance &lt;= dv_m).</summary>
        Vicinity,
        /// <summary>In the live working zone (distance &lt;= dl_m).</summary>
        Live,
    }

    /// <summary>What the game does about the player's position.</summary>
    public enum Verdict
    {
        /// <summary>Nothing to do.</summary>
        Ok,
        /// <summary>In the vicinity zone with the level's PPE.</summary>
        Warning,
        /// <summary>In the vicinity zone without the level's PPE.</summary>
        ViolationNoPpe,
        /// <summary>In the live working zone (never allowed).</summary>
        ViolationLiveZone,
    }

    /// <summary>
    /// Approach zones around live parts (EN 50110-1): the C# twin of src/hv_game/safety/zones.py and web/js/zones.js;
    /// change all three or none. The zone limits come from the pool's voltage levels, never from here.
    /// </summary>
    public static class Zones
    {
        /// <summary>Height a standing person can reach with a hand or tool, metres (as zones.py/zones.js).</summary>
        public const double ReachHeightM = 2.25;

        /// <summary>Horizontal half-width of the body, metres; horizontal distances are measured from its surface.</summary>
        public const double BodyRadiusM = 0.25;

        /// <summary>The zone for a distance to a live part of the given voltage level.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The distance is negative (as zones.py).</exception>
        public static Zone Classify(double distanceM, VoltageLevel level)
        {
            if (distanceM < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(distanceM), distanceM, "distance must not be negative");
            }
            if (distanceM <= level.DlM)
            {
                return Zone.Live;
            }
            return distanceM <= level.DvM ? Zone.Vicinity : Zone.Safe;
        }

        /// <summary>
        /// Judge the player's position: the live working zone is never allowed, the vicinity zone needs the level's
        /// <c>required_ppe</c>.
        /// </summary>
        public static Verdict Judge(double distanceM, VoltageLevel level, IEnumerable<string> equipped)
        {
            switch (Classify(distanceM, level))
            {
                case Zone.Live:
                    return Verdict.ViolationLiveZone;
                case Zone.Vicinity:
                    var have = new HashSet<string>(equipped);
                    return level.RequiredPpe.All(have.Contains) ? Verdict.Warning : Verdict.ViolationNoPpe;
                default:
                    return Verdict.Ok;
            }
        }

        /// <summary>
        /// Shortest distance from a standing person at (x, z) to an axis-aligned box, metres. The person is a vertical
        /// cylinder of radius <paramref name="bodyRadiusM"/> from the feet (at <paramref name="elevationM"/> above the
        /// ground: 0 on the floor, the standing height on a ladder) up to reach height, so horizontal distances are
        /// measured from the body's surface and vertical ones from the raised hand.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The elevation is negative (as both twins).</exception>
        public static double DistanceToBox(
            double x,
            double z,
            (double X, double Y, double Z) boxMin,
            (double X, double Y, double Z) boxMax,
            double bodyRadiusM = BodyRadiusM,
            double reachHeightM = ReachHeightM,
            double elevationM = 0.0)
        {
            if (elevationM < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(elevationM), elevationM, "elevation must not be negative");
            }
            var dx = Math.Max(Math.Max(boxMin.X - x, 0.0), x - boxMax.X);
            var dz = Math.Max(Math.Max(boxMin.Z - z, 0.0), z - boxMax.Z);
            var horizontal = Math.Max(Math.Sqrt(dx * dx + dz * dz) - bodyRadiusM, 0.0);
            var dy = Math.Max(Math.Max(boxMin.Y - (elevationM + reachHeightM), 0.0), elevationM - boxMax.Y);
            return Math.Sqrt(horizontal * horizontal + dy * dy);
        }
    }
}
