#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Player
{
    /// <summary>A soft spot on the ground below a bone: its size, how far it lies ahead along the bone, and the height at which the bone rests, metres.</summary>
    public sealed record ShadeSpot(string Bone, float Width, float Length, float Ahead, float RestM)
    {
        /// <summary>The spot is gone when the bone is this much above its rest, metres.</summary>
        public const float FadeM = 0.3f;

        /// <summary>Darkness 0..1 with the bone at <paramref name="height"/> above the ground.</summary>
        public float Darkness(float height)
        {
            var lifted = Math.Clamp((height - RestM) / FadeM, 0, 1);
            return 0.55f * (1 - lifted) * (1 - lifted);
        }
    }

    /// <summary>The contact shade of a person (T-384), pure; <c>PeopleShade</c> draws it.</summary>
    public static class ShadeSpots
    {
        /// <summary>Above the route line and the ground shadow's sheet, metres.</summary>
        public const float LiftM = 0.016f;

        /// <summary>The spots: two feet, and the body parts that lie on the ground after a fall.</summary>
        public static readonly IReadOnlyList<ShadeSpot> All = new ShadeSpot[]
        {
            new("Foot.L", 0.2f, 0.42f, 0.06f, 0.03f), new("Foot.R", 0.2f, 0.42f, 0.06f, 0.03f),
            new("Hips", 0.5f, 0.55f, 0, 0.14f), new("Chest", 0.6f, 0.6f, 0, 0.16f), new("Head", 0.34f, 0.4f, 0.08f, 0.14f),
        };
    }
}
