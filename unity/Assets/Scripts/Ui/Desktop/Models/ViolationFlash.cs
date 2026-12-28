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
        private bool _shown;

        /// <summary>The rules reported a violation (<c>alarm</c>).</summary>
        public void Trigger(bool reduced, bool dying)
        {
            if (!dying && _since >= (reduced ? ReducedIntervalSeconds : MinIntervalSeconds))
            {
                _since = 0;
                _shown = true;
            }
        }

        /// <summary>The opacity after <paramref name="dt"/> seconds; an electrocution ends the flash.</summary>
        public double Tick(double dt, bool reduced, bool dying)
        {
            _shown &= !dying;
            var t = _since;
            _since += Math.Max(0, dt);
            if (!_shown || t >= Seconds)
            {
                return 0;
            }
            return reduced
                ? ReducedPeak * FlashSchedule.Opacity(t, true, Seconds) / FlashSchedule.ReducedPeak
                : Peak * Math.Min(1, (Seconds - t) / FlashSchedule.FadeOutSeconds);
        }
    }

    /// <summary>
    /// The one blink clock of the scene and the panels: the kiosk's alarm lamp and the active alarms of the SCADA screen
    /// change together, once a second (v1: lamp 1.5, screen 1 a second, each on its own clock), and hold still during an
    /// electrocution and with "Reduce flashing". So all that blinks together stays at 3 flashes a second or less.
    /// </summary>
    public static class AlarmBlink
    {
        /// <summary>One blink per second.</summary>
        public const double PeriodSeconds = 1;

        /// <summary>True in the bright half of the blink, and always when it holds still.</summary>
        public static bool On(double time, bool reduced, bool dying) =>
            reduced || dying || time % PeriodSeconds < PeriodSeconds / 2;
    }
}
