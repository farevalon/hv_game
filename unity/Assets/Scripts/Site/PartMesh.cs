#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>How a builder draws a part: Unity's primitive mesh, or a <see cref="ShapeMeshes"/> mesh at real size.</summary>
    public enum PartMesh
    {
        /// <summary>The primitive's own mesh, scaled to the part (its UVs show the texture once per face).</summary>
        Primitive,

        /// <summary><see cref="ShapeMeshes.RoundedBox"/>: v1's rounded housing (cabinets, transformer tank; T-276).</summary>
        Rounded,

        /// <summary>
        /// <see cref="ShapeMeshes.Box"/>: a textured box with UVs in metres on every face (T-279), where the cube's
        /// own UVs would stretch one tile across each face.
        /// </summary>
        Box,

        /// <summary><see cref="ShapeMeshes.Cylinder"/>: a round bar inside the part's box (masts, conductors; T-277).</summary>
        Cylinder,

        /// <summary><see cref="ShapeMeshes.Insulator"/>: v1's post insulator with stacked sheds (T-277).</summary>
        Insulator,
    }

    // The part that needs no Unity types, so that the plans compile without them.
    public static partial class ShapeMeshes
    {
        /// <summary>Below this corner radius the housing is a plain box, metres (scene.js:52).</summary>
        public const double MinRadiusM = 0.01;

        /// <summary>
        /// The corner radius scene.js:51 uses for a w × h × d box asked to round by <paramref name="radius"/>: at most a
        /// quarter of each side.
        /// </summary>
        public static double EffectiveRadius(double w, double h, double d, double radius) =>
            Math.Min(Math.Min(radius, w / 4), Math.Min(d / 4, h / 4));

        /// <summary>True if <see cref="RoundedBox"/> rounds this box (else it is the plain <see cref="Box"/>).</summary>
        public static bool IsRounded(double w, double h, double d, double radius) =>
            EffectiveRadius(w, h, d, radius) >= MinRadiusM;
    }
}
