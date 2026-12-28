#nullable enable

using System;

namespace HvGame.Xr
{
    /// <summary>
    /// The darkness around the eyes (T-305): a short fade from black after every jump of the view (teleport, ladder,
    /// respawn), narrow edges while a snap turn settles, and darkness when the head is inside something the body cannot
    /// enter. The game itself never moves the view; these only cover the jumps. Pure.
    /// </summary>
    public sealed class XrComfort
    {
        /// <summary>Seconds from black to clear after a jump, and until the edges are open again after a turn.</summary>
        public const double BlinkSeconds = 0.3, TurnSeconds = 0.35;

        /// <summary>Half angle of the clear middle right after a turn, degrees, and without edges.</summary>
        public const double NarrowDeg = 35, OpenDeg = 180;

        /// <summary>The view darkens while the head is this far from the body, metres: from, and fully.</summary>
        public const double AwayFromM = 0.3, AwayFullM = 0.6;

        /// <summary>Darkness with the head in an obstacle: a little is left to find the way back.</summary>
        public const double AwayDark = 0.92;

        private double _blink, _turn;

        /// <summary>The view jumped: black now.</summary>
        public void Blink() => _blink = 1;

        /// <summary>The view turned by a step.</summary>
        public void Turned() => _turn = 1;

        /// <summary>
        /// Darkness over the whole view (0..1) and the half angle of the clear middle, <paramref name="dt"/> seconds on;
        /// <paramref name="awayM"/>: distance of the head from the body.
        /// </summary>
        public (double Dark, double ClearDeg) Tick(double dt, double awayM, bool vignette)
        {
            var frame = (Math.Max(_blink, AwayDark * Smooth((awayM - AwayFromM) / (AwayFullM - AwayFromM))),
                vignette && _turn > 0 ? OpenDeg + (NarrowDeg - OpenDeg) * Smooth(_turn) : OpenDeg);
            _blink = Math.Max(0, _blink - dt / BlinkSeconds);
            _turn = Math.Max(0, _turn - dt / TurnSeconds);
            return frame;
        }

        private static double Smooth(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
