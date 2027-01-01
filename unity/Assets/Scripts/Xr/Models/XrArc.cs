#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The arc of an electrocution in the headset (T-486). Its light and its bolts brighten the scene together with the flash over the view, which
    /// <see cref="XrComfort"/> holds back while the view has pulsed enough. The scene must not pulse then either, so both follow the flash that
    /// is really shown. Between two flashes, and while the flash is held back, the bolts stay visible but so faint that they are no
    /// flash. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class XrArc
    {
        /// <summary>Strength of the bolts without a flash: below the tenth of brightness from which on WCAG counts one.</summary>
        public const double FaintBolts = 0.4;

        /// <summary>
        /// The arc <paramref name="elapsed"/> seconds after its start (below 0 = none). <paramref name="flash"/>: the strength of the flash
        /// that is shown now, as a share of the full one (<see cref="FlashSchedule.Opacity"/>).
        /// </summary>
        public static (double Light, double Bolts) At(double elapsed, bool reduced, double flash)
        {
            var asked = elapsed < 0 ? 0 : ElectrocutionLook.ArcLevel(elapsed, reduced);
            if (asked <= 0)
            {
                return (0, 0);
            }
            var light = Math.Min(asked, Math.Max(0, flash));
            // "Reduce flashing" is one slow rise and fall: there the bolts have the desktop's strength if nothing is held back.
            return (light, ElectrocutionLook.BoltLevel(elapsed, reduced) * Math.Max(FaintBolts, reduced ? light / asked : light));
        }
    }
}
