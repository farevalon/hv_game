#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Stations;

namespace HvGame.World
{
    /// <summary>What lies on the ground, for <see cref="GroundCover.On"/>.</summary>
    public enum GroundKind
    {
        /// <summary>The gravel of the section.</summary>
        Gravel,

        /// <summary>The walkway: kept free of snow and ash.</summary>
        Walkway,

        /// <summary>Slabs and plinths.</summary>
        Slab,

        /// <summary>The meadow outside.</summary>
        Grass,

        /// <summary>Road, earth and masts outside.</summary>
        Land,

        /// <summary>Wires and insulators of the line outside: with ash as <see cref="Land"/>, but never snowy, and in the rain as those of the stations, which do not darken.</summary>
        Line,

        /// <summary>The buildings outside.</summary>
        Walls,

        /// <summary>Trees, bushes and tall grass.</summary>
        Plants,
    }

    /// <summary>
    /// Where the ground is wet, white or gray in a <see cref="WeatherLook"/> (T-434): shares per kind of ground, the places cleared of snow
    /// and the picture of the patches. A look only: the ground's height and every footprint stay. Pure (no Godot types).
    /// </summary>
    public static class GroundCover
    {
        /// <summary>Side of the patches' picture, pixels, and its size on the ground, metres.</summary>
        public const int Size = 128;

        /// <inheritdoc cref="Size"/>
        public const double TileM = 9;

        /// <summary>Snow and ash are cleared this far around each working place, metres; its edge is <see cref="EdgeM"/> wide.</summary>
        public const double ClearM = 1.3, EdgeM = 0.6;

        /// <summary>The most cleared places (the shader's list).</summary>
        public const int MostSpots = 8;

        /// <summary>
        /// The ash's own colour as the shaders take it: a light to medium gray, lighter than the gravel; the yellow light gives it its slight brown tint.
        /// Set by measured pictures (T-456): 0.38 still looked darker than the gravel, see <c>SceneLightTests.InThePicture</c>.
        /// </summary>
        public static readonly (double R, double G, double B) AshColour = (0.68, 0.68, 0.675);

        /// <summary>How much of a surface the thickest film hides: less than 1 mm, so the ground and the paint stay recognisable.</summary>
        public const double AshHides = 0.8;

        /// <summary>
        /// The snow's own colour as the shaders take it (like <see cref="AshColour"/>): on the ground, and on level tops, where it is thicker and whiter. Shown it
        /// is clearly lighter than the gray sky and galvanised steel (<c>SceneLightTests</c>). The first one, 0.62 0.65 0.69, was as gray-blue as the steel (T-459).
        /// </summary>
        public static readonly (double R, double G, double B) SnowColour = (0.84, 0.862, 0.89), SnowOnTops = (0.975, 0.985, 1);

        /// <summary>How far snow and ash reach down at most over the edge of the building's roof outside the fence, metres.</summary>
        public const double EavesSnowM = 0.075, EavesAshM = 0.045;

        /// <summary>The factor on the cover's colour at the upper and the lower end of that rim: its lower edge lies in its own shade, so it stands out from the sky.</summary>
        public static readonly (double Upper, double Lower) EavesTone = (1.15, 0.72);

        /// <summary>Wetness, the share under puddles, the share under snow, the film of ash, and the factor on the colour.</summary>
        public readonly record struct Cover(double Wet, double Puddles, double Snow, double Ash, (double R, double G, double B) Tint);

        /// <summary>The cover of <paramref name="kind"/> in the weather <paramref name="look"/>.</summary>
        public static Cover On(WeatherLook look, GroundKind kind)
        {
            var (wet, puddles, snow, ash) = kind switch
            {
                GroundKind.Gravel => (1, 1, 1, 1),
                GroundKind.Walkway => (1, 0.7, 0.1, 0.08), // cleared: only remains
                GroundKind.Slab => (0.9, 0, 0.45, 0.8),
                GroundKind.Grass => (0.6, 0.15, 1.05, 0.7),
                GroundKind.Land => (0.9, 0.5, 1, 0.9),
                GroundKind.Line => (0, 0, 0, 0.9),
                GroundKind.Walls => (0.4, 0, 0.9, 0.9),
                GroundKind.Plants => (0.5, 0, 0.6, 0.6),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
            };
            var tint = kind switch
            {
                GroundKind.Grass => look.DryGrass,
                GroundKind.Plants => look.DryPlants,
                GroundKind.Gravel or GroundKind.Land => look.Dry,
                _ => (1.0, 1.0, 1.0),
            };
            return new Cover(look.Wet * wet, look.Puddles * puddles, Math.Min(look.Snow * snow, 1), look.Ash * ash, tint);
        }

        /// <summary>The cover of a part of an overhead line, by what it is.</summary>
        public static GroundKind Of(LineKind kind) => SnowPlan.Holds(kind) ? GroundKind.Land : GroundKind.Line;

        /// <summary>The places kept free of snow and ash: the gate and where people stand to work.</summary>
        public static IReadOnlyList<(double X, double Z)> ClearSpots(SitePlan site, IEnumerable<StationPlan?> stations) =>
            stations.OfType<StationPlan>().Select(s => s.Approach).Prepend((site.Gate.X, site.Gate.Z - 1.2)).Take(MostSpots).ToList();

        /// <summary>A roof that keeps the rain off: its middle, the cosine and sine of its turn, half its width and depth, its height.</summary>
        public readonly record struct Roof(double X, double Z, double Cos, double Sin, double HalfW, double HalfD, double Top)
        {
            /// <summary>True below the roof (the shader's formula).</summary>
            public bool Covers(double x, double y, double z)
            {
                var (dx, dz) = (x - X, z - Z);
                return y < Top && Math.Abs(dx * Cos - dz * Sin) < HalfW && Math.Abs(dx * Sin + dz * Cos) < HalfD;
            }
        }

        /// <summary>The name of the part that is a roof.</summary>
        public const string RoofPart = "Canopy";

        /// <summary>The kiosk's canopy, or null if no station has one.</summary>
        public static Roof? RoofOf(IEnumerable<StationPlan?> stations)
        {
            foreach (var plan in stations.OfType<StationPlan>())
            {
                if (plan.Parts.FirstOrDefault(p => p.Name == RoofPart) is { } roof)
                {
                    var (x, y, z) = plan.ToWorld(roof.X, roof.Y, roof.Z);
                    return new Roof(x, z, Math.Cos(plan.Yaw), Math.Sin(plan.Yaw), roof.W / 2, roof.D / 2, y);
                }
            }
            return null;
        }

        /// <summary>
        /// Soft patches as grey bytes that repeat without a seam. Every value is equally frequent, so a threshold of 1 - share
        /// covers exactly that share of the ground.
        /// </summary>
        public static byte[] Paint()
        {
            var heights = new double[Size * Size];
            for (var i = 0; i < heights.Length; i++)
            {
                double sum = 0, weight = 0.5;
                for (var cells = 8; cells <= 64; cells *= 2)
                {
                    sum += weight * Noise((double)(i % Size) / Size * cells, (double)(i / Size) / Size * cells, cells);
                    weight *= 0.48;
                }
                heights[i] = sum;
            }
            var pixels = new byte[heights.Length];
            var order = Enumerable.Range(0, heights.Length).OrderBy(i => heights[i]).ToArray();
            for (var rank = 0; rank < order.Length; rank++)
            {
                pixels[order[rank]] = (byte)(256L * rank / order.Length);
            }
            return pixels;
        }

        private static double Noise(double x, double y, int period)
        {
            var (ix, iy) = ((int)x, (int)y);
            static double Ease(double t) => t * t * (3 - 2 * t);
            var (fx, fy) = (Ease(x - ix), Ease(y - iy));
            double At(int dx, int dy) => Hash((ix + dx) % period, (iy + dy) % period, period);
            var (top, bottom) = (At(0, 0) + (At(1, 0) - At(0, 0)) * fx, At(0, 1) + (At(1, 1) - At(0, 1)) * fx);
            return top + (bottom - top) * fy;
        }

        private static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                var h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return (h ^ (h >> 13)) / 4294967296.0;
            }
        }
    }
}
