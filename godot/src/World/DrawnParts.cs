#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.World
{
    /// <summary>
    /// Sizes that the node builders give to what they draw around a part of a plan (T-409): an insulator's fittings, a sign's
    /// board, a ladder, the sides of round bars. Here and not in the builders, so that the scene for the other engines
    /// (<c>godot/scene_export</c>) has the same ones. Pure (no Godot types).
    /// </summary>
    public static class DrawnParts
    {
        /// <summary>Sides of upright cylinders, of bars lying on a side, of rods, of the rods in connections, of an insulator's fittings and of discs.</summary>
        public const int CylinderSides = 12, BarSides = 10, RodSides = 6, LinkSides = 8, FittingSides = 14, DiscSides = 24;

        /// <summary>The steel foot and the aluminium cap of an insulator: their diameters as multiples of the core's radius, and heights in metres.</summary>
        public const double FootWide = 2.5, FootM = 0.035, CapWide = 2.4, CapM = 0.03;

        /// <summary>Thickness of a sign's board, how far in front of its middle the first flat layer and the text are, and from layer to layer, metres.</summary>
        public const float BoardM = 0.01f, SignFrontM = 0.006f, SignLayerM = 0.001f;

        /// <summary>A puff of smoke: its card in widths of v1's ball, because the outer third is nearly clear, and its opacity.</summary>
        public const double PuffWide = 1.5, PuffAlpha = 0.6;

        /// <summary>The least thickness of a disc, metres.</summary>
        public const double DiscLeastM = 0.002;

        /// <summary>The least side of a target's aim area, and the depth of the one of the SCADA screen, metres.</summary>
        public const double AimLeastM = 0.06, ScreenAimM = 0.05;

        /// <summary>The bare metal back of a sign on the gate leaf: its thickness and its place behind the board, metres.</summary>
        public const float SignBackM = 0.004f, SignBackZ = -0.007f;

        /// <summary>Half the distance of a ladder's rails, and from rung to rung, metres.</summary>
        private const double RailX = 0.22, RungM = 0.28;

        /// <summary>The dark joints across a walkway slab of this size, on its top and in its own frame.</summary>
        public static IEnumerable<EquipmentDetails.Box> Joints(double w, double h, double length)
        {
            foreach (var along in EquipmentDetails.Joints(length))
            {
                yield return new EquipmentDetails.Box(JointLook, 0, h, along, w, 0.0004, 0.012);
            }
        }

        private static readonly Look JointLook = new(Surface.Plain, 0x55524b);

        /// <summary>The glow of the overheated transformer tank (main.js:204) and the lit alarm lamp of the kiosk (main.js <c>lampOn</c>), sRGB.</summary>
        public const uint OverheatGlow = 0x661100, LampRed = 0xff1744;

        /// <summary>A ladder lies this high above the ground until it is raised, metres.</summary>
        public const float LadderStoredY = 0.04f;

        /// <summary>The length of a ladder that reaches <paramref name="height"/> with its feet <paramref name="run"/> in front.</summary>
        public static double LadderLength(double height, double run) => Math.Sqrt(height * height + run * run);

        /// <summary>The rails and rungs of a ladder standing on the origin: name, look, bottom centre and size, metres.</summary>
        public static IEnumerable<(string Name, Look Look, double X, double Y, double W, double H, double D)> Ladder(double length)
        {
            foreach (var x in new[] { -RailX, RailX })
            {
                yield return ("Rail", Look.LadderRail, x, 0, 0.05, length, 0.07);
            }
            for (var y = RungM; y < length - 0.1; y += RungM)
            {
                yield return ("Rung", Look.LadderRung, 0, y, 0.44, 0.035, 0.035);
            }
        }
    }
}
