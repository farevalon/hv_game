#nullable enable

using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The panels' letters (T-477) for texts without the classes of UI/Desktop/Desktop.uss: the kiosk's screen, which is a panel
    /// of its own, and the banners. The files are made by scripts/unity_font.py.
    /// </summary>
    internal static class PanelFonts
    {
        private static bool _missed;

        /// <summary>Gives <paramref name="label"/> white or light letters for a dark ground, regular or bold.</summary>
        public static void OnDark(VisualElement label, bool bold)
        {
            var file = bold ? "Fonts/HvTrainerSans-OnDarkBold" : "Fonts/HvTrainerSans-OnDark";
            var font = Resources.Load<Font>(file);
            if (font == null)
            {
                if (!_missed) // once: the kiosk's screen asks for every text
                {
                    _missed = true;
                    Debug.LogError($"[Ui] the font {file} is missing: letters of the computer, without the symbols");
                }
                label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal; // the player's own letters
                return;
            }
            label.style.unityFontDefinition = new StyleFontDefinition(font);
            label.style.unityFontStyleAndWeight = FontStyle.Normal; // bold is a file, not Unity's thickening
        }
    }
}
