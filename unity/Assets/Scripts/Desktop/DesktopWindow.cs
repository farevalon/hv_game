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

        /// <summary>What the system draws around the picture of a window at 96 dots per inch, rounded up: the title bar, and a border at each side and below.</summary>
        public const int TitleBar = 40, Border = 10;

        /// <summary>
        /// A window of two thirds of the screen, at least <see cref="MinWidth"/> x <see cref="MinHeight"/>. On a small screen it is as much smaller, in
        /// the same shape, as it takes to fit with its frame into <paramref name="room"/>, the screen without the task bar (T-512); the panels follow.
        /// </summary>
        public static DesktopWindow Windowed(int screenWidth, int screenHeight, RectInt room, float dpi = 96)
        {
            var width = Math.Max(MinWidth, screenWidth * 2 / 3);
            var height = Math.Max(MinHeight, screenHeight * 2 / 3);
            var (title, border) = Frame(dpi);
            var fits = Math.Min(1.0, Math.Min((double)(room.width - 2 * border) / width, (double)(room.height - title - border) / height));
            return new DesktopWindow((int)(width * fits), (int)(height * fits), FullScreenMode.Windowed);
        }

        /// <summary>The state F11 switches to; <paramref name="room"/> is the screen without the task bar.</summary>
        public static DesktopWindow Toggled(bool fullScreen, int screenWidth, int screenHeight, RectInt room, float dpi = 96) =>
            fullScreen ? Windowed(screenWidth, screenHeight, room, dpi) : Full(screenWidth, screenHeight);

        /// <summary>
        /// Where the frame of this window belongs, from the top left corner of the screen, if a part of it would lie outside <paramref name="room"/> at
        /// <paramref name="at"/>; else null. It takes the middle of the room.
        /// </summary>
        public Vector2Int? Moved(Vector2Int at, RectInt room, float dpi = 96)
        {
            var (title, border) = Frame(dpi);
            int width = Width + 2 * border, height = Height + title + border;
            if (at.x >= room.xMin - border && at.y >= room.yMin && at.x + width <= room.xMax + border && at.y + height <= room.yMax)
            {
                return null;
            }
            return new Vector2Int(room.xMin + Math.Max(0, (room.width - width) / 2), room.yMin + Math.Max(0, (room.height - height) / 2));
        }

        private static (int Title, int Border) Frame(float dpi)
        {
            var scale = float.IsNaN(dpi) ? 1f : Mathf.Clamp(dpi / 96, 1, 3);
            return (Mathf.CeilToInt(TitleBar * scale), Mathf.CeilToInt(Border * scale));
        }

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
