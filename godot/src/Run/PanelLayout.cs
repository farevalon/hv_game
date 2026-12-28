#nullable enable

using System;

namespace HvGame.Run
{
    /// <summary>The size panels are laid out for in normal play (T-394). Pure.</summary>
    public static class PanelLayout
    {
        /// <summary>The layout of a window that is large enough; a larger one draws it larger.</summary>
        public const int Width = 1280, Height = 720;

        /// <summary>
        /// The content scale's base size for a window: never larger than the window, so that texts are never drawn smaller than
        /// their size; a small window gets less room instead.
        /// </summary>
        public static (int Width, int Height) Base(int width, int height) =>
            (Math.Clamp(width, 1, Width), Math.Clamp(height, 1, Height));
    }
}
