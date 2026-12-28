#nullable enable

using System;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The size and mode of the desktop game's window (T-411): full screen at the screen's own resolution, or a window
    /// (F11). Pure, so edit-mode tests cover it; <see cref="DesktopApp"/> applies it.
    /// </summary>
    public readonly struct DesktopWindow : IEquatable<DesktopWindow>
    {
        /// <summary>The smallest window the panels are laid out for (docs/desktop-target.md).</summary>
        public const int MinWidth = 1280;

        /// <summary>The smallest window the panels are laid out for (docs/desktop-target.md).</summary>
        public const int MinHeight = 720;

        /// <summary>Create a window state.</summary>
        public DesktopWindow(int width, int height, FullScreenMode mode)
        {
            Width = width;
            Height = height;
            Mode = mode;
        }

        /// <summary>Width, pixels.</summary>
        public int Width { get; }

        /// <summary>Height, pixels.</summary>
        public int Height { get; }

        /// <summary>Full screen (a borderless window over the whole screen) or a window.</summary>
        public FullScreenMode Mode { get; }

        /// <summary>Full screen at the resolution of a screen of this size.</summary>
        public static DesktopWindow Full(int screenWidth, int screenHeight) =>
            new DesktopWindow(screenWidth, screenHeight, FullScreenMode.FullScreenWindow);

        /// <summary>
        /// A window of two thirds of the screen, at least <see cref="MinWidth"/> x <see cref="MinHeight"/>, never
        /// larger than the screen.
        /// </summary>
        public static DesktopWindow Windowed(int screenWidth, int screenHeight) =>
            new DesktopWindow(
                Math.Min(screenWidth, Math.Max(MinWidth, screenWidth * 2 / 3)),
                Math.Min(screenHeight, Math.Max(MinHeight, screenHeight * 2 / 3)),
                FullScreenMode.Windowed);

        /// <summary>The state F11 switches to.</summary>
        public static DesktopWindow Toggled(bool fullScreen, int screenWidth, int screenHeight) =>
            fullScreen ? Windowed(screenWidth, screenHeight) : Full(screenWidth, screenHeight);

        /// <inheritdoc />
        public bool Equals(DesktopWindow other) => Width == other.Width && Height == other.Height && Mode == other.Mode;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is DesktopWindow other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (Width * 397 ^ Height) * 397 ^ (int)Mode;

        /// <summary>"full screen 1920 x 1080" or "window 1280 x 720" (the log).</summary>
        public override string ToString() =>
            FormattableString.Invariant($"{(Mode == FullScreenMode.Windowed ? "window" : "full screen")} {Width} x {Height}");
    }
}
