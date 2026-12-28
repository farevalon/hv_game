#nullable enable

using System;

namespace HvGame.Ui
{
    /// <summary>
    /// The electrocution flash schedule (T-91): the C# port of web/js/flash.js (T-230, WCAG 2.3.1 "Three Flashes or
    /// Below Threshold"), pure, so edit-mode tests compare it with tests/parity/flash.json (written from flash.js by
    /// scripts/flash_fixture.mjs) and count its flashes. The strobe pulses once per <see cref="PeriodSeconds"/> (2.5
    /// flashes a second at most); "Reduce flashing" replaces it with one steady fade. Also the death fade of main.js
    /// (fade to black over the last <see cref="DeathFadeSeconds"/>, back in after the respawn). Presentation only.
    /// </summary>
    public static class FlashSchedule
    {
        /// <summary>The user-settings key of "Reduce flashing" ("on"/"off"), flash.js's localStorage key.</summary>
        public const string ReduceFlashKey = "hv-reduce-flashing";

        /// <summary>Length of the electrocution flash, seconds (flash.js FLASH_SECONDS).</summary>
        public const double FlashSeconds = 0.8;

        /// <summary>One strobe pulse per period: 2.5 flashes a second, under the limit of 3 (FLASH_PERIOD_S).</summary>
        public const double PeriodSeconds = 0.4;

        /// <summary>Bright part of each pulse, seconds (FLASH_ON_S).</summary>
        public const double OnSeconds = 0.15;

        /// <summary>Opacity between pulses, relative to the envelope (FLASH_DIM).</summary>
        public const double Dim = 0.15;

        /// <summary>The envelope falls to 0 over the last this many seconds (FADE_OUT_S).</summary>
        public const double FadeOutSeconds = 0.3;

        /// <summary>Peak opacity of the steady fade (REDUCED_PEAK).</summary>
        public const double ReducedPeak = 0.55;

        /// <summary>The steady fade rises over this time, then falls once to 0 (REDUCED_RISE_S).</summary>
        public const double ReducedRiseSeconds = 0.12;

        /// <summary>Fade to black at the end of the death sequence, and back in after the respawn (main.js FADE_S).</summary>
        public const double DeathFadeSeconds = 0.7;

        /// <summary>
        /// "Reduce flashing" on or off (flash.js <c>chooseReduceFlash</c>): a stored "on"/"off" wins; with nothing
        /// stored, <paramref name="prefersReducedMotion"/> decides (default off: the capped strobe).
        /// </summary>
        public static bool ChooseReduceFlash(string? stored, bool prefersReducedMotion = false) =>
            stored == "on" || stored == "off" ? stored == "on" : prefersReducedMotion;

        /// <summary>
        /// Opacity in [0, 1] of the flash <paramref name="t"/> seconds after it started (0 before and after it), as
        /// flash.js <c>flashOpacity</c>. Strobe: pulses of <see cref="OnSeconds"/> every <see cref="PeriodSeconds"/>
        /// under an envelope that fades out over the last <see cref="FadeOutSeconds"/>. Reduced: one rise to
        /// <see cref="ReducedPeak"/> and one steady fall to 0. <paramref name="seconds"/> is the flash length.
        /// </summary>
        public static double Opacity(double t, bool reduced = false, double seconds = FlashSeconds)
        {
            if (!(t >= 0) || t >= seconds)
            {
                return 0;
            }
            if (reduced)
            {
                if (t < ReducedRiseSeconds)
                {
                    return ReducedPeak * t / ReducedRiseSeconds;
                }
                return ReducedPeak * (seconds - t) / (seconds - ReducedRiseSeconds);
            }
            var envelope = Math.Min(1, (seconds - t) / FadeOutSeconds);
            var phase = t % PeriodSeconds; // C#'s % on doubles is fmod, as JavaScript's
            return envelope * (phase < OnSeconds ? 1 : Dim);
        }

        /// <summary>
        /// The number of the lightning's jagged shape at <paramref name="t"/> (flash.js <c>boltShape</c>): a new one per
        /// pulse, or one for the whole strike with "Reduce flashing".
        /// </summary>
        public static int BoltShape(double t, bool reduced = false) => reduced ? 0 : (int)Math.Floor(Math.Max(t, 0) / PeriodSeconds);

        /// <summary>main.js <c>smooth</c>: 0 below 0, 1 above 1, smoothstep between.</summary>
        public static double Smooth(double f) => f <= 0 ? 0 : f >= 1 ? 1 : f * f * (3 - 2 * f);

        /// <summary>
        /// Black overlay opacity <paramref name="elapsed"/> seconds into a death sequence of
        /// <paramref name="deathSeconds"/> (main.js <c>animateDeath</c>: fade to black over the last
        /// <see cref="DeathFadeSeconds"/>).
        /// </summary>
        public static double DeathFade(double elapsed, double deathSeconds) =>
            Smooth((elapsed - (deathSeconds - DeathFadeSeconds)) / DeathFadeSeconds);

        /// <summary>Black overlay opacity with <paramref name="remaining"/> seconds of the fade-in left after a respawn.</summary>
        public static double FadeIn(double remaining) => Math.Min(1, Math.Max(0, remaining / DeathFadeSeconds));
    }
}
