#nullable enable

using System;

namespace HvGame.Ui
{
    /// <summary>
    /// How far the task panel scrolls (T-371): it ignores the mouse, so it follows the current step by itself, as
    /// ui.js <c>taskPanel</c> scrolls the current task into view. Pure; <c>TaskSidebar</c> gives it the laid-out sizes.
    /// </summary>
    public static class TaskScroll
    {
        /// <summary>ui.js: pixels kept free above and below what is scrolled into view.</summary>
        public const double Margin = 8;

        /// <summary>
        /// The scroll offset for a visible height <paramref name="view"/> over <paramref name="content"/> pixels: the
        /// task (<paramref name="taskTop"/> to <paramref name="taskBottom"/>) at the top, or its end if it is taller
        /// than the view (ui.js), but never past the top of the current step (<paramref name="stepTop"/>), nor short of
        /// its bottom (<paramref name="stepBottom"/>).
        /// </summary>
        public static double Offset(double view, double content, double taskTop, double taskBottom, double stepTop, double stepBottom)
        {
            var offset = Math.Max(taskTop - Margin, taskBottom - view + Margin);
            offset = Math.Max(offset, stepBottom - view + Margin);
            offset = Math.Min(offset, stepTop - Margin); // a step taller than the view shows its beginning
            return Math.Max(0, Math.Min(offset, content - view));
        }
    }
}
