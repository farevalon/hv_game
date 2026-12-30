#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// Where snow lies on the equipment (T-471, docs/weather.md), as version 3's class of the same name, whose map <c>dotnet test rules</c> compares with this one: a
    /// thin cover on level tops of steel (housings, beams, rails, the canopy) and on the upper edges of signs, only where nothing stands above. Bare: live parts,
    /// insulators with their caps, plain small parts and warm transformers, on which it melts. Cleaned stations are those of <see cref="AshPlan.Clean"/>. A look only: no
    /// rule, footprint or height changes. Pure, in the pool's axes.
    /// </summary>
    public static class SnowPlan
    {
        /// <summary>How much of a top the snow hides where it lies.</summary>
        public const double Hides = 0.97;

        /// <summary>Snow lies on what looks up at least this steeply (the vertical part of the normal), and fully from the second value on.</summary>
        public const double UpFrom = 0.6, UpFull = 0.88;

        /// <summary>The map of <see cref="Highest"/>: one cell, half of its side, metres.</summary>
        public const double CellM = 0.1, HalfM = 10.8;

        /// <summary>Cells along a side of the map.</summary>
        public const int Cells = 216;

        /// <summary>A top lies in the open if nothing is more than this higher above it, metres (rounded edges, lids).</summary>
        public const double TolerantM = 0.06;

        /// <summary>The map's height above warm equipment: no snow at any height.</summary>
        public const float Warm = 1000;

        /// <summary>A thin uneven rim of snow hangs over the edge of wide tops: its least and greatest height, metres. Never on signs.</summary>
        public const double RimFromM = 0.012, RimToM = 0.05;

        // Narrower parts than this keep no snow off, metres.
        private const double RoofFromM = 0.15;

        /// <summary>True if snow lies on this surface: painted, galvanised or bare steel. Everything plain, glowing or see-through stays bare.</summary>
        public static bool Holds(SceneSurface surface) =>
            surface is SceneSurface.PaintedSteel or SceneSurface.Weathered or SceneSurface.Galvanised or SceneSurface.Steel;

        /// <summary>True if snow lies on a part of an overhead line: only on steel. Wires and insulators stay bare, wherever they hang (T-472).</summary>
        public static bool Holds(LineKind kind) => kind == LineKind.Steel;

        /// <summary>How a drawn piece carries snow: not at all, only on top (the plate of a sign, so that nothing hangs over its face), or with a rim over the edge.</summary>
        public static SnowKind On(SceneFile scene, Drawn piece)
        {
            var look = scene.Looks[piece.Look];
            if (look.Unlit)
            {
                return scene.Shapes[piece.Shape] is BoxShape && SignBoards.Contains(look.Colour) ? SnowKind.Top : SnowKind.None;
            }
            var bare = piece.Heat != null && scene.Heat[piece.Heat].Kind is HeatKind.Conductor or HeatKind.Joint or HeatKind.Blade or HeatKind.BushingTerminal
                or HeatKind.Insulator or HeatKind.Bushing or HeatKind.CurrentTransformer or HeatKind.VoltageTransformer or HeatKind.Screen;
            return look.Alpha == null && !bare && Holds(look.Surface) ? SnowKind.Rim : SnowKind.None;
        }

        // The colours of a warning sign's and an information sign's plate, drawn without light.
        private static readonly string[] SignBoards = { "#ffffff", "#1d3557" };

        /// <summary>
        /// The height of the highest roof over each cell of the site, metres (rows along z, then x, from -<see cref="HalfM"/>), 0 in the open and
        /// <see cref="Warm"/> over warm equipment.
        /// </summary>
        public static float[] Highest(SceneFile scene, SiteScene site, IEnumerable<StationScene> stations)
        {
            var map = new float[Cells * Cells];
            void Roof(Extent box, bool warm)
            {
                if (!warm && Math.Min(box.High.X - box.Low.X, box.High.Z - box.Low.Z) < RoofFromM)
                {
                    return;
                }
                var height = warm ? Warm : (float)box.High.Y;
                for (var z = Cell(box.Low.Z); z <= Cell(box.High.Z); z++)
                {
                    for (var x = Cell(box.Low.X); x <= Cell(box.High.X); x++)
                    {
                        map[z * Cells + x] = Math.Max(map[z * Cells + x], height);
                    }
                }
            }
            bool IsWarm(PlacedPart part) => part.Source.Draw?.Any(d => d.Heat != null
                && scene.Heat[d.Heat].Kind is HeatKind.Tank or HeatKind.Radiator or HeatKind.Bushing or HeatKind.BushingTerminal) ?? false;
            foreach (var part in site.Parts)
            {
                var warm = IsWarm(part);
                if ((warm || part.Source is SceneSitePart { Kind: SceneSitePartKind.Structure or SceneSitePartKind.Detail }) && part.Body() is { } body)
                {
                    Roof(body.Bounds(), warm);
                }
            }
            foreach (var part in stations.SelectMany(s => s.Parts).Where(p => p.Shown && Level(p.Source.Pose.Turn)))
            {
                var warm = IsWarm(part);
                if ((warm || (part.Source.Draw?.Any(d => On(scene, d) == SnowKind.Rim) ?? false)) && part.Body() is { } body)
                {
                    Roof(body.Bounds(), warm);
                }
            }
            return map;
        }

        private static bool Level(Turn turn) => Math.Abs(turn.X) + Math.Abs(turn.Y) + Math.Abs(turn.Z) < 1e-9;

        private static int Cell(double at) => Math.Max(0, Math.Min(Cells - 1, (int)Math.Floor((at + HalfM) / CellM)));

        /// <summary>
        /// How far (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) on an upright face lies below the top over it, metres (the formula of
        /// <c>SnowFilm.shader</c>); null if that top carries no snow or the face reaches above it.
        /// </summary>
        public static double? BelowTop(float[] highest, double x, double y, double z)
        {
            if (Math.Abs(x) >= HalfM || Math.Abs(z) >= HalfM)
            {
                return null;
            }
            var top = highest[Cell(z) * Cells + Cell(x)];
            return top <= 0 || top >= Warm || y > top + 0.01 ? (double?)null : top - y;
        }

        /// <summary>True if the sky is seen from (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) (the shader's formula).</summary>
        public static bool Open(float[] highest, double x, double y, double z) =>
            Math.Abs(x) >= HalfM || Math.Abs(z) >= HalfM || y > highest[Cell(z) * Cells + Cell(x)] - TolerantM;
    }

    /// <summary>How something carries snow (<see cref="SnowPlan.On"/>).</summary>
    public enum SnowKind
    {
        /// <summary>It stays bare.</summary>
        None,

        /// <summary>Only on top.</summary>
        Top,

        /// <summary>On top, with a rim over the edge.</summary>
        Rim,
    }
}
