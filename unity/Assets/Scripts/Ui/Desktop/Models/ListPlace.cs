#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>What an opened list is held by, across or down: its first edge at the field, its last edge at the field, or the window's last or first edge.</summary>
    public enum ListHold
    {
        /// <summary>Below the field, or from the field's left edge on.</summary>
        After,

        /// <summary>Above the field.</summary>
        Before,

        /// <summary>At the window's lower or right edge.</summary>
        WindowEnd,

        /// <summary>At the window's upper or left edge: it is larger than the window.</summary>
        WindowStart,
    }

    /// <summary>
    /// Where an opened list goes: below its field, above it when there is no room, and always inside the window. The edge that is held never depends on the size of the
    /// list: that size is rounded to whole pixels from where the list stands, so that the two could go to and fro for ever (T-560, as the task panel's steps in T-557).
    /// Pure.
    /// </summary>
    public readonly struct ListPlace
    {
        /// <summary>The room kept to the window's edge, and to the field.</summary>
        public const float Margin = 8, Gap = 2;

        /// <summary>A list changes what it is held by only for more than this, units; its rounded size changes by less.</summary>
        public const float Slack = (float)TaskScroll.Still / 2;

        private ListPlace(ListHold hold, float distance) => (Hold, Distance) = (hold, distance);

        /// <summary>What holds it.</summary>
        public ListHold Hold { get; }

        /// <summary>From the window's first edge, or with <see cref="AtEnd"/> from its last one.</summary>
        public float Distance { get; }

        /// <summary>The last edge is held: <c>bottom</c> or <c>right</c>.</summary>
        public bool AtEnd => Hold == ListHold.Before || Hold == ListHold.WindowEnd;

        /// <summary>Up and down: a list of <paramref name="height"/> for a field from <paramref name="top"/> to <paramref name="bottom"/>; <paramref name="now"/> is what holds it already.</summary>
        public static ListPlace Down(float top, float bottom, float height, float window, ListHold? now = null)
        {
            if (Fits(ListHold.After, bottom + Gap + height, window - Margin, now))
            {
                return new ListPlace(ListHold.After, bottom + Gap);
            }
            return Fits(ListHold.Before, height, top - Gap - Margin, now) ? new ListPlace(ListHold.Before, window - top + Gap) : AtWindow(height, window, now);
        }

        /// <summary>Across: a list of <paramref name="width"/> for a field that begins at <paramref name="left"/>.</summary>
        public static ListPlace Across(float left, float width, float window, ListHold? now = null) =>
            Fits(ListHold.After, left + width, window - Margin, now) ? new ListPlace(ListHold.After, Math.Max(Margin, left)) : AtWindow(width, window, now);

        private static ListPlace AtWindow(float size, float window, ListHold? now) =>
            new ListPlace(Fits(ListHold.WindowEnd, size, window - 2 * Margin, now) ? ListHold.WindowEnd : ListHold.WindowStart, Margin);

        private static bool Fits(ListHold hold, float needed, float room, ListHold? now) => needed <= room + (now == null ? 0 : now == hold ? Slack : -Slack);
    }
}
