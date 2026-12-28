#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Xr
{
    /// <summary>What lies over the whole view in a drawn frame.</summary>
    /// <param name="Dark">Darkness, 0 to 1.</param>
    /// <param name="ClearDeg">Half angle of the clear middle, degrees.</param>
    /// <param name="Flash">The red or white flash may show now.</param>
    /// <param name="Glow">The glow at the edge may show now.</param>
    public readonly record struct XrCover(double Dark, double ClearDeg, bool Flash, bool Glow);

    /// <summary>
    /// The darkness around the eyes (T-305): a short fade from black after every jump of the view (teleport, ladder,
    /// respawn, tracking), narrow edges while a snap turn settles, and darkness when the head is well away from the body. The game
    /// itself never moves the view; these only cover the jumps. All that covers the view shares one count: together with the
    /// flash, the glow and the death fade at most <see cref="MostPulses"/> pulses in any second (WCAG 2.3.1). When jumps come faster,
    /// the view stays dark, or the edges narrow, until the count allows it to open again. Pure.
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

        /// <summary>Pulses in any second. The last one is kept for black: a jump must always be covered.</summary>
        public const int MostPulses = 3;

        /// <summary>A change of the cover below this is none (WCAG counts from a tenth on), and what black hides.</summary>
        public const double Change = 0.1, Hidden = 0.95;

        private readonly List<double> _pulses = new(); // when each began, oldest first
        private double _now, _dark, _black, _lowest, _highest, _edges, _began, _stamped;
        private double _middle = 1, _edge = 1; // the least light since the view last became brighter
        private bool _jumped, _turned, _rising;
        private Light _flash, _glow;

        private struct Light
        {
            public bool Shown, Faded;
            public double Lowest, Highest, Began, Stamped;
        }

        /// <summary>The view jumped: black now.</summary>
        public void Blink() => _jumped = true;

        /// <summary>The view turned by a step.</summary>
        public void Turned() => _turned = true;

        /// <summary>
        /// The cover <paramref name="dt"/> seconds on. <paramref name="awayM"/>: distance of the head from the body;
        /// <paramref name="black"/>, <paramref name="flash"/> and <paramref name="glow"/>: what the electrocution's and the fire's
        /// overlay ask for (<c>FlashOverlay</c>).
        /// </summary>
        public XrCover Tick(double dt, double awayM, bool vignette, double black = 0, double flash = 0, double glow = 0)
        {
            dt = Math.Max(0, dt);
            _now += dt;
            _pulses.RemoveAll(began => _now - began > 1);

            // Black may always come; it goes only while one more pulse is left for the next jump. The darkness away from the body
            // may wait a moment.
            var away = AwayDark * Smooth((awayM - AwayFromM) / (AwayFullM - AwayFromM));
            if (!_rising && _pulses.Count >= MostPulses - 1)
            {
                away = Math.Min(away, _dark);
            }
            var asked = _jumped ? 1 : Math.Max(black, away);
            _jumped = false;
            if (black > _black)
            {
                asked = Math.Max(asked, _dark); // the view is going black: it does not open once more on the way
            }
            _black = black;
            Darken(asked >= _dark ? asked : _pulses.Count < MostPulses ? Math.Max(asked, _dark - dt / BlinkSeconds) : _dark);

            // All else leaves the last pulse to black. Under black nothing of it is seen, so it costs nothing there.
            var hidden = _dark >= Hidden;
            var room = _pulses.Count < MostPulses - 1;
            if (_turned && vignette && (hidden || room || 1 - _edges < Change))
            {
                Count(!hidden && 1 - _edges >= Change);
                _edges = 1;
            }
            else
            {
                _edges = !vignette ? 0 : room ? Math.Max(0, _edges - dt / TurnSeconds) : _edges;
            }
            _turned = false;
            Gate(ref _flash, flash, hidden || black > 0);
            Gate(ref _glow, glow, hidden || black > 0);
            var (middle, narrow) = ((1 - _dark) * (_flash.Shown ? 1 - flash : 1), Smooth(_edges));
            Look(ref _middle, middle);
            Look(ref _edge, middle * (1 - narrow) * (_glow.Shown ? 1 - glow : 1));
            return new XrCover(_dark, _edges > 0 ? OpenDeg + (NarrowDeg - OpenDeg) * narrow : OpenDeg, _flash.Shown, _glow.Shown);
        }

        /// <summary>Sets the darkness and counts a pulse where it begins to rise after it had fallen.</summary>
        private void Darken(double dark)
        {
            _dark = dark;
            if (_rising)
            {
                _highest = Math.Max(_highest, dark);
                if (dark >= _stamped + Change) // the same pulse, but it goes on: it counts from here
                {
                    _pulses.Remove(_began);
                    Began();
                }
                (_rising, _lowest) = (dark > _highest - Change, dark);
                return;
            }
            _lowest = Math.Min(_lowest, dark);
            if (dark - _lowest >= Change)
            {
                Began();
                (_rising, _highest) = (true, dark);
            }
        }

        private void Began()
        {
            Count(true);
            (_began, _stamped) = (_now, _dark);
        }

        /// <summary>A light over the view begins, or flares up again, only if a pulse is left for it; else it stays off until one is.</summary>
        private void Gate(ref Light shown, double light, bool hidden)
        {
            if (light <= 0 || hidden)
            {
                shown.Shown = false;
                return;
            }
            if (shown.Shown)
            {
                shown.Highest = Math.Max(shown.Highest, light);
                shown.Lowest = Math.Min(shown.Lowest, light);
                if (light <= shown.Highest - Change)
                {
                    shown.Highest = shown.Lowest = light; // it fades: from here on a rise is a new pulse
                    shown.Faded = true;
                }
                if (!shown.Faded && light >= shown.Stamped + Change)
                {
                    _pulses.Remove(shown.Began); // as in Darken
                    (shown.Began, shown.Stamped) = (_now, light);
                    Count(true);
                }
                if (!shown.Faded || light < shown.Lowest + Change)
                {
                    return;
                }
            }
            shown = new Light { Shown = _pulses.Count < MostPulses - 1, Lowest = light, Highest = light, Began = _now, Stamped = light };
            Count(shown.Shown);
        }

        /// <summary>
        /// Where the view, in its middle or at its edge, has become brighter for whatever reason, a darkness that grows on is a
        /// pulse of its own.
        /// </summary>
        private void Look(ref double least, double light)
        {
            least = Math.Min(least, light);
            if (light >= least + Change)
            {
                least = light;
                (_rising, _lowest) = (false, _dark);
            }
        }

        private void Count(bool pulse)
        {
            if (pulse)
            {
                _pulses.Add(_now);
            }
        }

        private static double Smooth(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
