#nullable enable

using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Whether this is the app for the headset (version 4.1, docs/unity-v4-vr.md). It plays the whole game of the desktop version, with
    /// <see cref="XrRig"/> as the player and the panels on boards in the room. Nothing here needs a package of the headset, so the desktop game and
    /// the tests have the same code.
    /// </summary>
    public static class Headset
    {
        private static bool? _override;

        /// <summary>Tests: true or false instead of the platform; null (default) asks the platform. The texts then name the controllers' buttons (<see cref="Wording"/>).</summary>
        public static bool? Override
        {
            get => _override;
            set
            {
                _override = value;
                Wording.InHeadset = Is;
            }
        }

        /// <summary>
        /// The one switch for the tone curve (<see cref="SceneCurve"/>): it costs a drawing over the whole picture for each eye, and only a headset shows how
        /// much time that takes. Off, the colours are paler and the texts as before. Always on at a screen.
        /// </summary>
        public static bool ColourCurve { get; set; } = true;

        /// <summary>True in the headset's app, the only one for Android.</summary>
        public static bool Is => Override ?? Application.platform == RuntimePlatform.Android;

        /// <summary>The whole game, on the scene data and with the desktop version's panels: the desktop player's and the headset's, not the browser's.</summary>
        public static bool WholeGame => DesktopApp.IsDesktop || Is;

        // Domain reload is off: forget a test's override.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => (Override, ColourCurve) = (null, true);
    }
}
