#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using HvGame.Stations;

namespace HvGame.World
{
    /// <summary>
    /// Where snow lies on the equipment (T-459, docs/weather.md): a thin cover on level tops of steel (housings, beams, rails, the canopy) and on the upper
    /// edges of signs, only where nothing stands above. Bare: live parts, insulators, plain small parts (handles, ladders, tools) and warm
    /// transformers, on which it melts. Cleaned stations are those of <see cref="AshPlan.Clean"/>. A look only: no rule, footprint or height changes.
    /// Pure (no Godot types).
    /// </summary>
    public static class SnowPlan
    {
        /// <summary>How much of a top the snow hides where it lies.</summary>
        public const double Hides = 0.97;

        /// <summary>Snow lies on what looks up at least this steeply (the vertical part of the normal), and fully from the second value on.</summary>
        public const double UpFrom = 0.6, UpFull = 0.88;

        /// <summary>The map of <see cref="Highest"/>: one cell, half of its side, metres; cells along a side.</summary>
        public const double CellM = 0.1, HalfM = 10.8;

        /// <inheritdoc cref="CellM"/>
        public const int Cells = 216;

        /// <summary>A top lies in the open if nothing is more than this higher above it, metres (rounded edges, lids).</summary>
        public const double TolerantM = 0.06;

        /// <summary>The map's height above warm equipment: no snow at any height.</summary>
        public const float Warm = 1000;

        /// <summary>A thin uneven rim of snow hangs over the edge of tops wider than 0.15 m: its least and greatest height, metres. Never on signs.</summary>
        public const double RimFromM = 0.012, RimToM = 0.05;

        /// <summary>Narrower parts than this keep no snow off, metres.</summary>
        private const double RoofFromM = 0.15;

        /// <summary>True if snow lies on a part of this look: painted, galvanised or bare steel. Everything plain, glowing or see-through stays bare.</summary>
        public static bool Holds(Surface surface) => surface is Surface.PaintedSteel or Surface.Weathered or Surface.Galvanised or Surface.Steel;

        /// <summary>True if snow lies on a part of an overhead line: only on steel. Wires and insulators stay bare (T-464).</summary>
        public static bool Holds(LineKind kind) => kind == LineKind.Steel;

        /// <summary>
        /// The height of the highest roof over each cell of the site, metres (rows along z, then x, from -<see cref="HalfM"/>), 0 in the open and
        /// <see cref="Warm"/> over warm equipment.
        /// </summary>
        public static float[] Highest(SitePlan site, IEnumerable<StationPlan?> stations)
        {
            var map = new float[Cells * Cells];
            void Roof(Box box, bool warm)
            {
                if (!warm && Math.Min(box.Max.X - box.Min.X, box.Max.Z - box.Min.Z) < RoofFromM)
                {
                    return;
                }
                var height = warm ? Warm : (float)box.Max.Y;
                for (var z = Cell(box.Min.Z); z <= Cell(box.Max.Z); z++)
                {
                    for (var x = Cell(box.Min.X); x <= Cell(box.Max.X); x++)
                    {
                        map[z * Cells + x] = Math.Max(map[z * Cells + x], height);
                    }
                }
            }
            foreach (var part in site.Parts)
            {
                if (part.Kind is SitePartKind.Structure or SitePartKind.Detail || IsWarm(HeatTable.Of(site, part)))
                {
                    Roof(part.Bounds, IsWarm(HeatTable.Of(site, part)));
                }
            }
            foreach (var plan in stations)
            {
                if (plan == null)
                {
                    continue;
                }
                foreach (var part in plan.Parts)
                {
                    var warm = IsWarm(HeatTable.Of(plan, part));
                    if (part.Visible && part.Rotation == (0, 0, 0) && (Holds(part.Look.Surface) || warm))
                    {
                        Roof(plan.WorldBox(part), warm);
                    }
                }
            }
            return map;
        }

        private static bool IsWarm(HeatMark mark) => mark.Kind is HeatKind.Tank or HeatKind.Radiator or HeatKind.Bushing or HeatKind.BushingTerminal;

        private static int Cell(double at) => Math.Clamp((int)Math.Floor((at + HalfM) / CellM), 0, Cells - 1);

        /// <summary>
        /// How far (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) on an upright face lies below the top over it, metres (the shader's formula); null if
        /// that top carries no snow or the face reaches above it.
        /// </summary>
        public static double? BelowTop(float[] highest, double x, double y, double z)
        {
            if (Math.Abs(x) >= HalfM || Math.Abs(z) >= HalfM)
            {
                return null;
            }
            var top = highest[Cell(z) * Cells + Cell(x)];
            return top <= 0 || top >= Warm || y > top + 0.01 ? null : top - y;
        }

        /// <summary>True if the sky is seen from (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) (the shader's formula).</summary>
        public static bool Open(float[] highest, double x, double y, double z) =>
            Math.Abs(x) >= HalfM || Math.Abs(z) >= HalfM || y > highest[Cell(z) * Cells + Cell(x)] - TolerantM;
    }
}
