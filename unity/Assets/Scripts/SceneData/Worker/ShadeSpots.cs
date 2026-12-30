#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.SceneData
{
    /// <summary>A soft spot on the ground below a bone: its size, how far it lies ahead along the bone, and the height at which the bone rests, metres.</summary>
    public sealed record ShadeSpot(string Bone, float Width, float Length, float Ahead, float RestM)
    {
        /// <summary>The spot is gone when the bone is this much above its rest, metres.</summary>
        public const float FadeM = 0.3f;

        /// <summary>The darkness below a bone at rest.</summary>
        public const float Darkest = 0.55f;

        /// <summary>Darkness 0..1 with the bone at <paramref name="height"/> above the ground, as version 3 counts it.</summary>
        public float Darkness(float height)
        {
            var lifted = Math.Max(0, Math.Min(1, (height - RestM) / FadeM));
            return Darkest * (1 - lifted) * (1 - lifted);
        }
    }

    /// <summary>
    /// The contact shade of a person (T-483, version 3's <c>ShadeSpots</c>, change both): without it the shoes seem to float. <c>PersonShade</c> draws it. Pure.
    /// </summary>
    public static class ShadeSpots
    {
        /// <summary>Above the route line, metres.</summary>
        public const float LiftM = 0.016f;

        /// <summary>The spots: two feet, and the body parts that lie on the ground after a fall.</summary>
        public static readonly IReadOnlyList<ShadeSpot> All = new[]
        {
            new ShadeSpot("Foot.L", 0.2f, 0.42f, 0.06f, 0.03f), new ShadeSpot("Foot.R", 0.2f, 0.42f, 0.06f, 0.03f),
            new ShadeSpot("Hips", 0.5f, 0.55f, 0, 0.14f), new ShadeSpot("Chest", 0.6f, 0.6f, 0, 0.16f), new ShadeSpot("Head", 0.34f, 0.4f, 0.08f, 0.14f),
        };

        /// <summary>How dark a spot is at <paramref name="distance"/> from its middle (0) to its edge (1), as a share of its middle: version 3's gradient.</summary>
        public static double Fade(double distance) =>
            distance >= 1 ? 0 : distance < 0.45 ? 1 - 0.45 * distance / 0.45 : 0.55 * (1 - distance) / 0.55;

        /// <summary>The picture of a spot: its opacity as a share of the middle's, for a renderer that mixes light (<see cref="ToneMap.Shadow"/>).</summary>
        public static double Pixel(double distance) => ToneMap.Shadow(ShadeSpot.Darkest * Fade(distance)) / ToneMap.Shadow(ShadeSpot.Darkest);
    }
}
