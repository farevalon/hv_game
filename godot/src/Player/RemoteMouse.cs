#nullable enable

using System;

namespace HvGame.Player
{
    /// <summary>
    /// Mouse look over remote desktop (T-377). VNC and similar tools send where the pointer is, not how far it moved, so
    /// a captured pointer jumps or does not react. In this mode the pointer stays free: its movement turns the view, and
    /// near an edge of the window the view keeps turning. Pure.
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
    /// The free pointer of <see cref="RemoteMouse"/> (T-377): turns its positions into movements. It is forgotten while a
    /// dialog is open, because the panels keep the mouse events over them: the last known position would be an old one,
    /// from which the view turned by itself or jumped once the dialog closed. Pure; times in seconds.
    /// </summary>
    public sealed class FreePointer
    {
        /// <summary>
        /// A pointer resting at an edge turns the view for this long. A remote viewer does not tell when the pointer
        /// leaves it, and the view would turn for ever.
        /// </summary>
        public const double EdgeSeconds = 2;

        /// <summary>After a rest of this long, a first step of <see cref="WarpPixels"/> is a pointer that came back elsewhere.</summary>
        public const double RestSeconds = 0.25;

        /// <summary>See <see cref="RestSeconds"/>.</summary>
        public const double WarpPixels = 200;

        private double _x, _y, _moved;
        private bool _known;

        /// <summary>The pointer is at (x, y) at <paramref name="now"/>; returns how far it moved for the view.</summary>
        public (double X, double Y) Move(double x, double y, double now, bool paused)
        {
            if (paused)
            {
                Forget();
                return (0, 0);
            }
            var (dx, dy) = (x - _x, y - _y);
            var counts = _known && !(now - _moved > RestSeconds && Math.Sqrt(dx * dx + dy * dy) > WarpPixels);
            (_x, _y, _moved, _known) = (x, y, now, true);
            return counts ? (dx, dy) : (0, 0);
        }

        /// <summary>The position is no longer known (left the window, a dialog is open): the next one is no movement.</summary>
        public void Forget() => _known = false;

        /// <summary>The turning near an edge of a window of this size, as a stick; the pitch at half the rate.</summary>
        public (double X, double Y) Edge(double width, double height, double now) => _known && now - _moved <= EdgeSeconds
            ? (RemoteMouse.Edge(_x, width), 0.5 * RemoteMouse.Edge(_y, height))
            : (0, 0);
    }
}
