#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// The <see cref="EquipmentDetails"/> of a station's closed cabinets and tanks, in its own frame. An open cabinet (cover
    /// or door off) gets only its roof, and hinges and handle are left to the station where it has its own. Pure.
    /// </summary>
    public static class StationDetails
    {
        /// <summary>The display-only parts of <paramref name="plan"/>.</summary>
        public static List<EquipmentDetails.Box> For(StationPlan plan)
        {
            var boxes = new List<EquipmentDetails.Box>();
            var own = plan.Parts.Any(p => p.Name is "Hinge" or "Handle" or "Door gap");
            foreach (var p in plan.Parts)
            {
                if (p.Kind != StationPartKind.Solid || p.Shape != StationShape.Box || !p.Visible || p.Group != null || p.Rotation != (0, 0, 0))
                {
                    continue;
                }
                var taken = plan.Parts.Where(o => o != p).Select(Extent).Concat(plan.Targets.Select(Around)).ToList();
                if (p.Look.Surface == Surface.Weathered)
                {
                    boxes.AddRange(EquipmentDetails.Tank(p.Look, p.X, p.Y, p.Z, p.W, p.H, p.D, taken));
                }
                else if (p.Look == Look.Galvanised && p.Y == 0 && p.H >= 2)
                {
                    boxes.AddRange(EquipmentDetails.PostFoot(p.X, 0, p.Z, p.W, p.D));
                }
                else if (p.Look.Surface == Surface.PaintedSteel && p.H >= 0.8)
                {
                    var door = p.W <= 1.5;
                    if (door)
                    {
                        boxes.AddRange(EquipmentDetails.Roof(p.Look, p.X, p.Y, p.Z, p.W, p.H, p.D, taken));
                    }
                    if (p.Name.Contains("cover removed", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    var parts = EquipmentDetails.Cabinet(p.Look, p.X, p.Y, p.Z, p.W, p.H, p.D, door, taken);
                    boxes.AddRange(parts.Where(b => !own || b.Look == EquipmentDetails.Gap || b.Look == p.Look || b.Y < p.Y));
                }
            }
            return boxes;
        }

        private static EquipmentDetails.Extent Extent(StationPart p)
        {
            var centred = p.Shape is StationShape.Disc or StationShape.Plane or StationShape.Sign;
            var (c, s) = (Math.Abs(Math.Cos(p.Rotation.Y)), Math.Abs(Math.Sin(p.Rotation.Y)));
            var (w, d) = ((c * p.W + s * p.D) / 2, (s * p.W + c * p.D) / 2);
            var y = centred ? p.Y - p.H / 2 : p.Y;
            return new EquipmentDetails.Extent(p.X - w, p.X + w, y, y + p.H, p.Z - d, p.Z + d);
        }

        private static EquipmentDetails.Extent Around(StationTarget t)
        {
            const double r = 0.1;
            return new EquipmentDetails.Extent(t.Point.X - r, t.Point.X + r, t.Point.Y - r, t.Point.Y + r, t.Point.Z - r, t.Point.Z + r);
        }
    }
}
