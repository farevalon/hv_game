#nullable enable

using System;

namespace HvGame.Player
{
    /// <summary>
    /// Smooth looking and walking (T-399). The rules and the feet run in fixed physics frames; the picture is drawn at another
    /// rate, and remote desktop delivers the pointer in bursts. Looks only: the rules always get the exact position. Pure.
    /// </summary>
    public static class Smooth
    {
        /// <summary>From standing to full walking speed, seconds.</summary>
        public const double StartSeconds = 0.12;

        /// <summary>From full speed to standing, seconds: short, so that nobody slides into a zone (about 5 cm).</summary>
        public const double StopSeconds = 0.05;

        /// <summary>A direction input (−1..1) on its way from <paramref name="now"/> to <paramref name="wanted"/>.</summary>
        public static double Ramp(double now, double wanted, double dt)
        {
            var slower = Math.Abs(wanted) < Math.Abs(now) || wanted * now < 0;
            var step = dt / (slower ? StopSeconds : StartSeconds);
            return now + Math.Clamp(wanted - now, -step, step);
        }
    }

    /// <summary>
    /// Spreads pointer movements over the next drawn frames. Nothing is lost or added: the view ends where the raw movement
    /// would have put it.
    /// </summary>
    public sealed class SmoothPointer
    {
        /// <summary>Share of 63 % is delivered after this long, seconds; remote desktop sends 20 to 30 positions a second.</summary>
        public const double RemoteSeconds = 0.04;

        private const double DoneBelowPixels = 0.05;
        private double _x, _y;

        /// <summary>
        /// The movement for this drawn frame after another (<paramref name="x"/>, <paramref name="y"/>) pixels came in;
        /// <paramref name="seconds"/> 0 hands everything on at once (a captured mouse needs no smoothing).
        /// </summary>
        public (double X, double Y) Take(double x, double y, double dt, double seconds)
        {
            (_x, _y) = (_x + x, _y + y);
            var share = seconds <= 0 || Math.Abs(_x) + Math.Abs(_y) < DoneBelowPixels ? 1 : 1 - Math.Exp(-Math.Max(0, dt) / seconds);
            var (outX, outY) = (_x * share, _y * share);
            (_x, _y) = share >= 1 ? (0, 0) : (_x - outX, _y - outY);
            return (outX, outY);
        }

        /// <summary>Drops what is left (a dialog opened, the worker was put somewhere else).</summary>
        public void Clear() => (_x, _y) = (0, 0);
    }

    /// <summary>
    /// The body between two physics frames: drawn where it was on the way from the last place to the new one, at most one
    /// physics frame (17 ms) behind the rules.
    /// </summary>
    public sealed class SmoothPlace
    {
        /// <summary>A longer way in one physics frame is a jump (respawn, new station), shown at once, metres.</summary>
        public const double JumpM = 0.5;

        private (double X, double Y, double Z) _from, _to;
        private bool _known;

        /// <summary>The place after a physics frame.</summary>
        public void Step(double x, double y, double z)
        {
            var to = (x, y, z);
            var (dx, dy, dz) = (x - _to.X, y - _to.Y, z - _to.Z);
            _from = !_known || dx * dx + dy * dy + dz * dz > JumpM * JumpM ? to : _to;
            (_to, _known) = (to, true);
        }

        /// <summary>The place to draw at <paramref name="share"/> (0..1) of the way through the current physics frame.</summary>
        public (double X, double Y, double Z) At(double share)
        {
            var s = Math.Clamp(share, 0, 1);
            return (_from.X + (_to.X - _from.X) * s, _from.Y + (_to.Y - _from.Y) * s, _from.Z + (_to.Z - _from.Z) * s);
        }
    }
}
