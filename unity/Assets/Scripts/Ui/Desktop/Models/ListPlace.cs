#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>Where an opened list goes: below its field, above it when there is no room, and always inside the window. Pure.</summary>
    public static class ListPlace
    {
        /// <summary>The room kept to the window's edge, and to the field.</summary>
        public const float Margin = 8, Gap = 2;

        /// <summary>The top of a list of <paramref name="height"/> for a field from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
        public static float Top(float top, float bottom, float height, float window)
        {
            var (below, above) = (bottom + Gap, top - Gap - height);
            return below + height <= window - Margin ? below : above >= Margin ? above : Math.Max(Margin, window - Margin - height);
        }

        /// <summary>The left edge of a list of <paramref name="width"/> for a field that begins at <paramref name="left"/>.</summary>
        public static float Left(float left, float width, float window) => Math.Max(Margin, Math.Min(left, window - Margin - width));
    }
}
