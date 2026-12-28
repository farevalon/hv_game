#nullable enable

using System;

namespace HvGame.Player
{
    /// <summary>
    /// Mouse look over remote desktop (T-377). VNC and similar tools send where the pointer is, not how far it moved, so
    /// a captured pointer jumps or does not react. In this mode the pointer stays free: dragging with the left button
    /// turns the view (T-392), and near an edge of the window the view keeps turning while the button is held. Pure.
    /// </summary>
    public static class RemoteMouse
    {
        /// <summary>Part of the window's width or height, at each side, where the view keeps turning.</summary>
        public const double EdgeShare = 0.15;

        /// <summary>
        /// The turning rate for a pointer at <paramref name="at"/> of <paramref name="size"/> pixels, as a stick's
        /// deflection: 0 in the middle, growing to -1 or 1 at the edge.
        /// </summary>
        public static double Edge(double at, double size)
        {
            var margin = size * EdgeShare;
            if (!(margin > 0))
            {
                return 0;
            }
            return at < margin ? -Math.Min(1, (margin - at) / margin)
                : at > size - margin ? Math.Min(1, (at - (size - margin)) / margin) : 0;
        }

        /// <summary>
        /// True if this computer seems to be used over remote desktop: Linux lists no mouse or touchpad
        /// (<paramref name="linuxDevices"/>, the text of /proc/bus/input/devices, null elsewhere), or the Windows
        /// session is a Remote Desktop one (<paramref name="windowsSession"/>, the variable SESSIONNAME).
        /// </summary>
        public static bool Likely(string? linuxDevices, string? windowsSession)
        {
            if (windowsSession?.StartsWith("RDP-", StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }
            if (string.IsNullOrWhiteSpace(linuxDevices))
            {
                return false; // unknown: the normal mouse
            }
            foreach (var line in linuxDevices.Split('\n'))
            {
                if (line.StartsWith("H:", StringComparison.Ordinal) && line.Contains("mouse", StringComparison.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// The free pointer of <see cref="RemoteMouse"/>: turns the view only while the left button is held (T-392), so nothing
    /// turns by itself (T-377). Each press starts from its own position: a pointer that came back elsewhere is no movement.
    /// Pure; times in seconds.
    /// </summary>
    public sealed class FreePointer
    {
        /// <summary>
        /// A held pointer resting at an edge turns the view for this long. A remote viewer may not tell that the button was
        /// let go outside it, and the view would turn for ever.
        /// </summary>
        public const double EdgeSeconds = 4;

        private double _x, _y, _moved;

        /// <summary>True while the left button holds the view.</summary>
        public bool Held { get; private set; }

        /// <summary>The left button went down on the picture at (x, y); a press in a dialog does not hold the view.</summary>
        public void Press(double x, double y, double now, bool paused) => (_x, _y, _moved, Held) = (x, y, now, !paused);

        /// <summary>The button was let go, a dialog opened or the window lost the keyboard: the view stays.</summary>
        public void Release() => Held = false;

        /// <summary>
        /// The pointer is at (x, y); returns how far it moved for the view. <paramref name="button"/>: the event says that the
        /// left button is down; without it a release was missed.
        /// </summary>
        public (double X, double Y) Move(double x, double y, double now, bool paused, bool button)
        {
            if (paused || !button)
            {
                Release();
            }
            if (!Held)
            {
                return (0, 0);
            }
            var moved = (x - _x, y - _y);
            (_x, _y, _moved) = (x, y, now);
            return moved;
        }

        /// <summary>The turning near an edge of a window of this size, as a stick; the pitch at half the rate.</summary>
        public (double X, double Y) Edge(double width, double height, double now) => Held && now - _moved <= EdgeSeconds
            ? (RemoteMouse.Edge(_x, width), 0.5 * RemoteMouse.Edge(_y, height))
            : (0, 0);
    }
}
