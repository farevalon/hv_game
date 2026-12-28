#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The red flash over the view on a zone violation (hud.js <c>alarm</c>: the zone-live colour, one fade of 0.6 s),
    /// pure. One flash at a time and at most one a second, whatever the rules report, and none while an electrocution
    /// flashes, so the view never flashes more than 3 times in a second (WCAG 2.3.1). "Reduce flashing" makes it fainter,
    /// lets it rise slowly and shows it at most every 3 s.
    /// </summary>
    public sealed class ViolationFlash
    {
        /// <summary>Length of the flash, seconds (hud.js).</summary>
        public const double Seconds = 0.6;

        /// <summary>Highest opacity (hud.js: 0.45).</summary>
        public const double Peak = 0.45;

        /// <summary>Highest opacity with "Reduce flashing".</summary>
        public const double ReducedPeak = 0.25;

        /// <summary>Shortest time from one flash to the next, seconds.</summary>
        public const double MinIntervalSeconds = 1;

        /// <summary>The same with "Reduce flashing".</summary>
        public const double ReducedIntervalSeconds = 3;

        /// <summary>The colour's palette token.</summary>
        public const string Token = "zone-live";

        private double _since = double.PositiveInfinity;
        private bool _shown, _waiting;

        /// <summary>The opacity now.</summary>
        public double Level { get; private set; }

        /// <summary>The rules reported a violation (<c>alarm</c>).</summary>
        public void Trigger(bool reduced, bool dying)
        {
            if (!dying && _since >= (reduced ? ReducedIntervalSeconds : MinIntervalSeconds))
            {
                _waiting = true;
            }
        }

        /// <summary>
        /// The opacity after <paramref name="dt"/> seconds; an electrocution ends the flash. A new one starts only when
        /// <paramref name="settled"/>: the alarm lamp has not just changed (<see cref="AlarmBlink.Settled"/>).
        /// </summary>
        public double Tick(double dt, bool reduced, bool dying, bool settled = true)
        {
            _shown &= !dying;
            _waiting &= !dying;
            if (_waiting && settled)
            {
                (_waiting, _shown, _since) = (false, true, 0);
            }
            var t = _since;
            _since += Math.Max(0, dt);
            return Level = !_shown || t >= Seconds ? 0
                : reduced
                ? ReducedPeak * FlashSchedule.Opacity(t, true, Seconds) / FlashSchedule.ReducedPeak
                : Peak * Math.Min(1, (Seconds - t) / FlashSchedule.FadeOutSeconds);
        }
    }

    /// <summary>
    /// The one blink clock of the scene and the panels: the kiosk's alarm lamp and the active alarms of the SCADA screen
    /// change together, once a second (v1: lamp 1.5, screen 1 a second, each on its own clock), and stand bright during an
    /// electrocution and with "Reduce flashing". The strokes of an electrocution (2 flashes) and a violation flash just before
    /// them are 3 flashes in a second already, so the lamp must not change next to a violation flash: it holds still while one
    /// shows, and one that would start right after a change waits until the lamp is <see cref="Settled"/>.
    /// </summary>
    public sealed class AlarmBlink
    {
        /// <summary>One blink per second.</summary>
        public const double PeriodSeconds = 1;

        /// <summary>
        /// A violation flash starts no sooner than this after a change of the lamp. With the 0.37 s until the flash has visibly
        /// faded, a change and the second stroke's end (0.46 s after the first) are then more than a second apart.
        /// </summary>
        public const double SettleSeconds = 0.2;

        private double _changed = double.NegativeInfinity;
        private bool _on = true;

        /// <summary>The last change is long enough ago for a violation flash.</summary>
        public bool Settled { get; private set; } = true;

        /// <summary>True while bright, at <paramref name="time"/> seconds; <paramref name="hold"/>: a violation flash shows.</summary>
        public bool Tick(double time, bool hold, bool reduced, bool dying)
        {
            var still = reduced || dying;
            if (still ? !_on : !hold && time - _changed >= PeriodSeconds / 2)
            {
                (_on, _changed) = (!_on, time);
            }
            Settled = still || time - _changed >= SettleSeconds;
            return _on;
        }
    }
}
