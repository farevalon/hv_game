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
        /// <summary>Gives <paramref name="label"/> white or light letters for a dark ground, regular or bold.</summary>
        public static void OnDark(VisualElement label, bool bold)
        {
            var font = Resources.Load<Font>(bold ? "Fonts/HvTrainerSans-OnDarkBold" : "Fonts/HvTrainerSans-OnDark");
            if (font == null)
            {
                label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal; // the player's own letters
                return;
            }
            label.style.unityFontDefinition = new StyleFontDefinition(font);
            label.style.unityFontStyleAndWeight = FontStyle.Normal; // bold is a file, not Unity's thickening
        }
    }
}
