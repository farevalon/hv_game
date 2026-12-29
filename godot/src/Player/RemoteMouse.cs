#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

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

        /// <summary>VNC servers that show a desktop which is there already (<c>-display</c> names another one than their own).</summary>
        private static readonly string[] Sharing = { "x11vnc", "x0vncserver", "x0tigervncserver", "vino-server", "krfb", "wayvnc" };

        /// <summary>VNC servers that are a desktop of their own; the first word with a colon is its number.</summary>
        private static readonly string[] OwnDesktop = { "Xvnc", "Xtigervnc", "Xtightvnc", "Xvnc4" };

        /// <summary>
        /// True if this computer seems to be used over remote desktop. Windows: the session is a Remote Desktop one
        /// (<paramref name="windowsSession"/>, the variable SESSIONNAME). Linux: a VNC server shows the game's desktop
        /// (<see cref="Serves"/>, T-431: also with a mouse plugged in), the session is one of xrdp (<paramref name="xrdpSession"/>, the variable
        /// XRDP_SESSION), or no mouse or touchpad is listed (<paramref name="linuxDevices"/>, the text of
        /// /proc/bus/input/devices, null elsewhere). A guess only: the player's stored choice comes first (<c>UserSettings.RemoteMouse</c>).
        /// </summary>
        /// <param name="processes">The command lines of the running programs, words separated by NUL.</param>
        /// <param name="display">The game's X display (DISPLAY), such as ":0" or ":1.0".</param>
        public static bool Likely(string? linuxDevices, string? windowsSession, IEnumerable<string>? processes = null,
            string? display = null, string? xrdpSession = null)
        {
            if (windowsSession?.StartsWith("RDP-", StringComparison.OrdinalIgnoreCase) == true || !string.IsNullOrEmpty(xrdpSession))
            {
                return true;
            }
            foreach (var process in processes ?? Array.Empty<string>())
            {
                if (Serves(process, display))
                {
                    return true;
                }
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

        /// <summary>
        /// True if the program <paramref name="commandLine"/> shows the desktop <paramref name="display"/> to others. A VNC server of another
        /// desktop does not count, nor does xrdp's own service, which also runs while nobody is connected.
        /// </summary>
        public static bool Serves(string commandLine, string? display)
        {
            var words = commandLine.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return false;
            }
            var name = words[0][(words[0].LastIndexOf('/') + 1)..];
            if (Array.IndexOf(Sharing, name) >= 0)
            {
                const string option = "display"; // -display :1, or TigerVNC's -display=:1
                var at = Array.FindIndex(words, w => w.StartsWith('-') && w.TrimStart('-').Split('=')[0] == option);
                var shown = at < 0 ? null
                    : words[at].IndexOf('=') is var equals and >= 0 ? Number(words[at][(equals + 1)..])
                    : at + 1 < words.Length ? Number(words[at + 1]) : null;
                return shown == null || Number(display) is not { } own || shown == own;
            }
            // xrdp starts Xorg with a configuration of its own.
            return (Array.IndexOf(OwnDesktop, name) >= 0 || name == "Xorg" && Array.Exists(words, w => w.EndsWith("xrdp/xorg.conf", StringComparison.Ordinal)))
                && Array.Find(words, w => w.StartsWith(':')) is { } desktop && Number(desktop) is { } number && number == Number(display);
        }

        /// <summary>The number of a display on this computer: 1 for ":1" or ":1.0"; null for another computer's or none.</summary>
        private static int? Number(string? display)
        {
            if (display == null || !display.StartsWith(':'))
            {
                return null;
            }
            var dot = display.IndexOf('.');
            return int.TryParse(dot < 0 ? display[1..] : display[1..dot], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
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
