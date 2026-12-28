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
}
