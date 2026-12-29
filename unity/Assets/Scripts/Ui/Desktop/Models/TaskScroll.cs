#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// How far the middle of the task panel (station, briefing, steps) scrolls (T-371, T-398): it ignores the mouse, so it follows
    /// the steps by itself. The current step itself stands in the card above, always visible, so the briefing stays in view as long
    /// as possible. Pure; <c>TaskSidebar</c> gives it the laid-out sizes.
    /// </summary>
    public static class TaskScroll
    {
        /// <summary>Pixels kept free below what is scrolled into view.</summary>
        public const double Margin = 6;

        /// <summary>
        /// The scroll offset for a visible height <paramref name="view"/> over <paramref name="content"/> pixels: the least that shows
        /// the list down to <paramref name="showBottom"/> (the end of the step after the current one), but never past the top
        /// of the current step (<paramref name="stepTop"/>).
        /// </summary>
        public static double Offset(double view, double content, double stepTop, double showBottom)
        {
            var offset = Math.Min(showBottom + Margin - view, stepTop);
            return Math.Max(0, Math.Min(offset, content - view));
        }
    }
}
