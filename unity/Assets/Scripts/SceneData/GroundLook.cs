#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>What lies on the ground, for <see cref="GroundLook"/>.</summary>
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

        /// <summary>The buildings and all other solid things outside.</summary>
        Walls,

        /// <summary>Wires and insulators of the lines outside: wet or with ash as <see cref="Walls"/>, but never snowy.</summary>
        Line,

        /// <summary>Trees, bushes and tall grass.</summary>
        Plants,
    }

    /// <summary>A roof that keeps rain and snow off: its middle, the cosine and sine of its turn, half its width and depth, its underside.</summary>
    public sealed class GroundRoof
    {
        /// <summary>The part of a station that is a roof: the kiosk's canopy.</summary>
        public const string Part = "Canopy";

        private GroundRoof(ScenePose pose, Point3 size)
        {
            var right = pose.Turn.Apply(new Point3(1, 0, 0));
            (X, Z, Cos, Sin, HalfW, HalfD, Under) = (pose.At.X, pose.At.Z, right.X, -right.Z, size.X / 2, size.Z / 2, pose.At.Y);
        }

        /// <summary>Its middle and its turn, in the pool's axes.</summary>
        public double X { get; }

        /// <inheritdoc cref="X"/>
        public double Z { get; }

        /// <inheritdoc cref="X"/>
        public double Cos { get; }

        /// <inheritdoc cref="X"/>
        public double Sin { get; }

        /// <summary>Half its width and depth, and the height of its underside, metres.</summary>
        public double HalfW { get; }

        /// <inheritdoc cref="HalfW"/>
        public double HalfD { get; }

        /// <inheritdoc cref="HalfW"/>
        public double Under { get; }

        /// <summary>The roof among the stations of a run, or null.</summary>
        public static GroundRoof? Of(IEnumerable<StationScene> stations) => stations.SelectMany(s => s.Parts)
            .Where(p => p.Id == Part && p.Size != null).Select(p => new GroundRoof(p.World, p.Size!)).FirstOrDefault();

        /// <summary>True below the roof (the formula of <c>Falling.shader</c>).</summary>
        public bool Covers(double x, double y, double z)
        {
            var (dx, dz) = (x - X, z - Z);
            return y < Under && Math.Abs(dx * Cos - dz * Sin) < HalfW && Math.Abs(dx * Sin + dz * Cos) < HalfD;
        }
    }

    /// <summary>
    /// Where the ground is wet, white or gray in an <see cref="Atmosphere"/> (T-435): shares and formulas of version 3's <c>GroundCover</c> and its shader, as
    /// pictures that lie on the ground. A look only: the ground's height and every footprint stay, and neither snow nor ash covers walkways and working
    /// places (docs/weather.md). Pure, in the pool's axes.
    /// </summary>
    public static class GroundLook
    {
        /// <summary>The pictures of the site's ground cover this many metres and repeat without a seam.</summary>
        public const double SiteM = 32;

        /// <summary>Their pixels: three centimetres each.</summary>
        public const int SitePixels = 1024;

        /// <summary>How far snow and ash hang at most over the edge of the roof of the building outside, metres, and how thick that roof is above its walls.</summary>
        public const double EavesSnowM = 0.075, EavesAshM = 0.045, RoofThickM = 0.22;

        /// <summary>The factor on their colour at the upper and the lower end of that rim: its lower edge lies in its own shade, so it stands out from the sky.</summary>
        public static readonly (double Upper, double Lower) EavesTone = (1.15, 0.72);

        /// <summary>Snow and ash are cleared this far around each working place, metres; its edge is <see cref="EdgeM"/> wide.</summary>
        public const double ClearM = 1.3, EdgeM = 0.6;

        /// <summary>The places kept free of snow and ash in a run: inside the <paramref name="gate"/>, and where people stand to work.</summary>
        public static IReadOnlyList<Point2> ClearSpots(Point2 gate, IEnumerable<StationData> stations) =>
            stations.Select(s => new Point2(s.Approach.X, s.Approach.Z)).Prepend(new Point2(gate.A, gate.B - 1.2)).ToList();

        /// <summary>
        /// The snow's own colour, linear, on the ground and on level tops, where it is thicker and whiter. They show as version 3's do, about 205 and 228 of 255: this
        /// renderer's curve flattens near white, so the numbers are higher than its and may be above 1.
        /// </summary>
        public static readonly Point3 SnowColour = new Point3(1.02, 1.07, 1.15), SnowOnTops = new Point3(1.7, 1.77, 1.88);

        /// <summary>
        /// The ash's own colour, linear: gray, lighter than the gravel, so that the site shows as version 3's does; the yellow light gives it its slight brown
        /// tint.
        /// </summary>
        public static readonly Point3 AshColour = new Point3(0.48, 0.47, 0.46);

        /// <summary>How much of a surface the thickest film hides: less than 1 mm, so the ground and the paint stay recognisable.</summary>
        public const double AshHides = 0.8;

        /// <summary>
        /// What soaked ground keeps of its light, and its roughness. Version 3's shader takes 0.56, but its curve lets dark ground sink nearly to black, which
        /// this renderer's does not: gravel shows 18 of 255 there below a near storm and 60 after it.
        /// </summary>
        public const double WetShare = 0.08, WetRoughness = 0.42;

        // Walls and leaves are lighter, there the two agree.
        private const double WetShareAbove = 0.56;

        // The patches repeat every 8 m, the small ones 13 times in 16 m: whole numbers of both fit in either picture.
        private const int PatchPixels = 128;
        private const double LargeM = 8, SmallM = 16.0 / 13, WideM = 29.7;

        private static readonly Lazy<double[]> Patches = new Lazy<double[]>(PaintPatches);

        /// <summary>The soft patches as a picture of <see cref="PatchSide"/> x <see cref="PatchSide"/> bytes that repeats, for the thermographic camera's shimmer.</summary>
        public static byte[] PatchPicture() => Array.ConvertAll(Patches.Value, v => (byte)Math.Round(255 * v));

        /// <summary>Side of <see cref="PatchPicture"/>, pixels.</summary>
        public const int PatchSide = PatchPixels;

        /// <summary>How wet it is, the share under puddles, the share under snow and the film of ash of a kind of ground.</summary>
        public static (double Wet, double Puddles, double Snow, double Ash) On(Atmosphere air, GroundKind kind)
        {
            var (wet, puddles, snow, ash) = kind switch
            {
                GroundKind.Gravel => (1.0, 1.0, 1.0, 1.0),
                GroundKind.Walkway => (1, 0.7, 0.1, 0.08), // cleared: only remains
                GroundKind.Slab => (0.9, 0, 0.45, 0.8),
                GroundKind.Grass => (0.6, 0.15, 1.05, 0.7),
                GroundKind.Walls => (0.4, 0, 0.9, 0.9),
                GroundKind.Line => (0.4, 0, 0, 0.9),
                GroundKind.Plants => (0.5, 0, 0.6, 0.6),
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
            };
            return (air.Wetness * wet, air.Puddles * puddles, Math.Min(air.Snow * snow, 1), air.Ash * ash);
        }

        /// <summary>The ground that a part of an overhead line is drawn as, by what it is. Version 3 has steel as <c>Land</c>, which is <see cref="GroundKind.Walls"/> here.</summary>
        public static GroundKind Of(LineKind kind) => SnowPlan.Holds(kind) ? GroundKind.Walls : GroundKind.Line;

        /// <summary>The factor on the colour of a kind of ground, linear: darker when wet, bleached in the heat.</summary>
        public static Point3 Tint(Atmosphere air, GroundKind kind)
        {
            var share = On(air, kind).Wet;
            var wet = kind is GroundKind.Walls or GroundKind.Line or GroundKind.Plants ? 1 + (WetShareAbove - 1) * share : Math.Pow(WetShare, share);
            var dry = kind switch
            {
                GroundKind.Grass => air.DryGrass,
                GroundKind.Plants => air.DryPlants,
                GroundKind.Gravel => air.Dry,
                _ => new Point3(1, 1, 1),
            };
            return new Point3(wet * dry.X, wet * dry.Y, wet * dry.Z);
        }

        /// <summary>The roughness of a kind of ground that is <paramref name="dry"/> on a dry day.</summary>
        public static double Roughness(Atmosphere air, GroundKind kind, double dry) => dry + (WetRoughness - dry) * 0.8 * On(air, kind).Wet;

        /// <summary>How thick the snow lies at a place, 0-1. <paramref name="clear"/> are the working places.</summary>
        public static double SnowAt(double x, double z, double share, IReadOnlyList<Point2> clear, GroundRoof? roof)
        {
            if (share <= 0 || (roof?.Covers(x, 0, z) ?? false))
            {
                return 0;
            }
            var (large, small) = At(x, z);
            return Smooth(1 - share - 0.12, 1 - share + 0.16, 0.6 * large + 0.4 * small) * (1 - Cleared(x, z, small, clear)) * 0.96;
        }

        /// <summary>How much of a place the ash hides, 0-1: thick in the hollows, thin with the ground in it between them. Version 3's shader varies less, but its curve has
        /// more contrast; with <see cref="AshShade"/> both show the same range from dark to light. <paramref name="clear"/> are the working places.</summary>
        public static double AshAt(double x, double z, double film, IReadOnlyList<Point2> clear, GroundRoof? roof)
        {
            if (film <= 0 || (roof?.Covers(x, 0, z) ?? false))
            {
                return 0;
            }
            var (large, small) = At(x, z);
            return Math.Min(AshHides * film * (0.62 + 0.18 * large + 0.46 * small), 0.9) * (1 - Cleared(x, z, small, clear));
        }

        /// <summary>
        /// The film on the meadow outside, 0-1: version 3's even one (the formula of <c>LandCover.shader</c>). The patches repeat every few metres; seen flat over the wide
        /// meadow, the strong ones of <see cref="AshAt"/> made a pattern of tiles (T-457).
        /// </summary>
        public static double AshOutside(double x, double z, double film)
        {
            var (large, small) = At(x, z);
            return Math.Min(AshHides * film * (0.78 + 0.3 * large + 0.14 * (small - 0.5) + 0.2 * Wide(x, z)), 0.9);
        }

        /// <summary>How thick the snow lies on the meadow outside, 0-1 (the formula of <c>LandCover.shader</c>).</summary>
        public static double SnowOutside(double x, double z, double share)
        {
            var (large, small) = At(x, z);
            return Smooth(1 - share - 0.12, 1 - share + 0.16, 0.6 * large + 0.4 * small + 0.5 * Wide(x, z)) * 0.96;
        }

        // A larger, turned patch that breaks up the rows of the others outside the fence, -0.5 to 0.5.
        private static double Wide(double x, double z) => Smooth(11, 14, Math.Max(Math.Abs(x), Math.Abs(z)))
            * (Patch((0.8 * x - 0.6 * z) / WideM, (0.6 * x + 0.8 * z) / WideM) - 0.5);

        /// <summary>The lightest patch of ash over <see cref="AshColour"/>.</summary>
        public const double AshLightest = 1.22;

        /// <summary>The factor on <see cref="AshColour"/> at a place, up to <see cref="AshLightest"/>.</summary>
        public static double AshShade(double x, double z) => AshLightest - 0.26 * (1 - At(x, z).Small);

        /// <summary><see cref="AshShade"/> as a share of <see cref="AshLightest"/>, in the numbers of a picture (sRGB).</summary>
        public static double AshShadeSeen(double x, double z) => 1.055 * Math.Pow(AshShade(x, z) / AshLightest, 1 / 2.4) - 0.055;

        // 1 on the working places, which are cleared.
        private static double Cleared(double x, double z, double small, IReadOnlyList<Point2> clear)
        {
            var cleared = 0.0;
            foreach (var spot in clear)
            {
                var away = Math.Sqrt((x - spot.A) * (x - spot.A) + (z - spot.B) * (z - spot.B)) + 0.5 * (small - 0.5);
                cleared = Math.Max(cleared, 1 - Smooth(ClearM, ClearM + EdgeM, away));
            }
            return cleared;
        }

        /// <summary>How much of a place lies under a puddle, 0-1.</summary>
        public static double PuddleAt(double x, double z, double share, GroundRoof? roof)
        {
            if (share <= 0 || (roof?.Covers(x, 0, z) ?? false))
            {
                return 0;
            }
            var (large, small) = At(x, z);
            return Smooth(1 - share, 1 - share + 0.07, large + 0.06 * (small - 0.5));
        }

        /// <summary>
        /// The opacities 0-255 of one of the above over a square of <paramref name="sideM"/> metres. The first pixel is at (0, 0), and the picture repeats:
        /// a texture coordinate is the pool's x or z divided by the side. The site's picture has its own places on both sides of 0.
        /// </summary>
        public static byte[] Paint(int pixels, double sideM, Func<double, double, double> opacity)
        {
            var picture = new byte[pixels * pixels];
            double Metres(int i) => ((i + 0.5) / pixels - (2 * i >= pixels ? 1 : 0)) * sideM;
            Parallel.For(0, pixels, row =>
            {
                for (var column = 0; column < pixels; column++)
                {
                    picture[row * pixels + column] = (byte)Math.Round(255 * opacity(Metres(column), Metres(row)));
                }
            });
            return picture;
        }

        private static (double Large, double Small) At(double x, double z) =>
            (Patch(x / LargeM, z / LargeM), Patch(z / SmallM + 0.37, x / SmallM + 0.71));

        // The picture of the patches between its pixels, repeating at 1.
        private static double Patch(double u, double v)
        {
            var (x, y) = ((u - Math.Floor(u)) * PatchPixels, (v - Math.Floor(v)) * PatchPixels);
            var (ix, iy) = ((int)x, (int)y);
            double Of(int dx, int dy) => Patches.Value[(iy + dy) % PatchPixels * PatchPixels + (ix + dx) % PatchPixels];
            var (fx, fy) = (x - ix, y - iy);
            var top = Of(0, 0) + (Of(1, 0) - Of(0, 0)) * fx;
            var bottom = Of(0, 1) + (Of(1, 1) - Of(0, 1)) * fx;
            return top + (bottom - top) * fy;
        }

        // Every value is equally frequent, so that a threshold of 1 - share covers exactly that share of the ground.
        private static double[] PaintPatches()
        {
            var heights = new double[PatchPixels * PatchPixels];
            for (var i = 0; i < heights.Length; i++)
            {
                double sum = 0, weight = 0.5;
                for (var cells = 5; cells <= 40; cells *= 2)
                {
                    sum += weight * Noise((double)(i % PatchPixels) / PatchPixels * cells, (double)(i / PatchPixels) / PatchPixels * cells, cells);
                    weight *= 0.48;
                }
                heights[i] = sum;
            }
            var order = Enumerable.Range(0, heights.Length).OrderBy(i => heights[i]).ToArray();
            for (var rank = 0; rank < order.Length; rank++)
            {
                heights[order[rank]] = (double)rank / order.Length;
            }
            return heights;
        }

        private static double Noise(double x, double y, int period)
        {
            var (ix, iy) = ((int)x, (int)y);
            var (fx, fy) = (Smooth(0, 1, x - ix), Smooth(0, 1, y - iy));
            double Of(int dx, int dy) => Hash((ix + dx) % period, (iy + dy) % period, period);
            var top = Of(0, 0) + (Of(1, 0) - Of(0, 0)) * fx;
            var bottom = Of(0, 1) + (Of(1, 1) - Of(0, 1)) * fx;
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

        private static double Smooth(double from, double to, double x)
        {
            var t = Math.Max(0, Math.Min(1, (x - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }
    }
}
