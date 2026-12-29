#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

namespace HvGame.Game
{
    /// <summary>
    /// The one source of the UI colours of the desktop version (T-418), as in the Godot version: the Okabe-Ito tokens of web/js/palette.js
    /// (<c>PALETTE</c>, docs/unity-ui.md Palette), its panel and fill opacities, the flash colours of flash.js and the
    /// pictogram colours of icons.js. tests/test_unity_desktop_ui.py compares every value here with the Godot version, so the
    /// panels use only <see cref="Token"/> and <see cref="StyleOf"/>, never a colour literal. Pure:
    /// the panels take a token as a USS class (<c>Dt</c>) or as a colour from <c>PictogramView.InkOf</c>.
    /// </summary>
    public static class Palette
    {
        /// <summary>palette.js <c>PALETTE</c>: token name (the USS/CSS custom property without "--") → "#RRGGBB".</summary>
        public static readonly IReadOnlyDictionary<string, string> Tokens = new Dictionary<string, string>
        {
            ["panel"] = "#0C121C",
            ["zone-safe"] = "#009E73",
            ["zone-vicinity"] = "#E69F00",
            ["zone-live"] = "#D55E00",
            ["zone-none"] = "#9E9E9E",
            ["accent-current"] = "#F0E442",
            ["accent-held"] = "#56B4E9",
            ["fill-info"] = "#0072B2",
            ["fill-success"] = "#007A59",
            ["fill-danger"] = "#B34700",
            ["text"] = "#FFFFFF",
            ["text-muted"] = "#B0BEC5",
        };

        /// <summary>palette.js <c>PANEL_ALPHA</c>: opacity of the HUD, task panel and dialog backgrounds.</summary>
        public const double PanelAlpha = 0.97;

        /// <summary>Opacity of the panel colour behind an open dialog (style.css <c>--bg</c>).</summary>
        public const double BackdropAlpha = 0.72;

        /// <summary>Opacity of the text colour over the panel that sets a card (the current step, a section) apart.</summary>
        public const double CardAlpha = 0.03;

        /// <summary>palette.js <c>FILL_ALPHA</c>: opacity of the message line and prompt fills.</summary>
        public const double FillAlpha = 0.95;

        /// <summary>flash.js <c>flashColour(false)</c>: the strobe's white-blue, "rgba(225, 240, 255, 0.85)".</summary>
        public const string FlashStrobe = "#E1F0FF";

        /// <summary>Opacity of <see cref="FlashStrobe"/> (flash.js).</summary>
        public const double FlashStrobeAlpha = 0.85;

        /// <summary>flash.js <c>flashColour(true)</c>: the steady fade of "Reduce flashing" is the dark vermillion token.</summary>
        public const string FlashReducedToken = "fill-danger";

        /// <summary>The death fade's colour (main.js fades the view to black).</summary>
        public const string DeathFade = "#000000";

        /// <summary>icons.js <c>PALETTE</c>: the pictograms' own colours (high-vis PPE, steel tools), not UI tokens.</summary>
        public static readonly IReadOnlyDictionary<string, string> Icon = new Dictionary<string, string>
        {
            ["orange"] = "#FF8F00",
            ["yellow"] = "#FFD600",
            ["silver"] = "#E0E0E0",
            ["steel"] = "#90A4AE",
            ["steelDark"] = "#607D8B",
            ["blue"] = "#1E88E5",
            ["lightBlue"] = "#81D4FA",
            ["red"] = "#E53935",
            ["black"] = "#263238",
            ["white"] = "#FAFAFA",
            ["brown"] = "#8D6E63",
            ["brownDark"] = "#5D4037",
            ["purple"] = "#7E57C2",
            ["green"] = "#43A047",
            ["brass"] = "#D4A017",
            ["ui"] = "#42A5F5",
        };

        /// <summary>icons.js <c>OUTLINE</c>: the pictograms' outline.</summary>
        public const string IconOutline = "#1F2A33";

        /// <summary>icons.js <c>GREY_LINE</c>: outline of an inactive pictogram.</summary>
        public const string IconGrey = "#78909C";

        /// <summary>
        /// The colours of the SCADA diagram (scadadraw.js: a screen of its own, not UI panels): background, lines per
        /// voltage key when live, severities and texts.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> ScadaInk = new Dictionary<string, string>
        {
            ["background"] = "#0D1B24",
            ["panel"] = "#132733",
            ["grid"] = "#1D3A4A",
            ["text"] = "#D7E3EA",
            ["muted"] = "#7F98A6",
            ["dead"] = "#5F7682",
            ["alert"] = "#FF5252",
            ["amber"] = "#FFB300",
            ["hv24"] = "#FF6E6E",
            ["lv460"] = "#FFAB40",
            ["lv240"] = "#FFEE58",
            ["info"] = "#4FC3F7",
            ["ok"] = "#81C784",
            ["logged"] = "#A9BCC7",
        };

        /// <summary>The colour of token <paramref name="name"/>; throws for an unknown token.</summary>
        public static string Token(string name) =>
            Tokens.TryGetValue(name, out var hex) ? hex : throw new ArgumentException($"unknown colour token '{name}'", nameof(name));

        /// <summary>A style: background token (null = the panel) and text token, as the USS rules of version 2.</summary>
        public readonly struct Style
        {
            /// <summary>Create a style.</summary>
            public Style(string? fill, string text)
            {
                Fill = fill;
                Text = text;
            }

            /// <summary>The background token, or null for none.</summary>
            public string? Fill { get; }

            /// <summary>The text token.</summary>
            public string Text { get; }
        }

        /// <summary>
        /// The style classes the view models name (<c>message--info</c>, <c>zone-live</c>, <c>clock-low</c>,
        /// <c>question-feedback--ok</c>, <c>scada-alarm--trip</c>, <c>scada-swatch--hv24</c>, ...) → fill and text
        /// tokens, as unity/Assets/UI/*.uss (white on the dark fills, the panel colour on orange and yellow).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, Style> Styles = new Dictionary<string, Style>
        {
            ["message--info"] = new Style("fill-info", "text"),
            ["message--success"] = new Style("fill-success", "text"),
            ["message--warning"] = new Style("zone-vicinity", "panel"),
            ["message--danger"] = new Style("fill-danger", "text"),
            ["aim-prompt"] = new Style("panel", "text"),
            ["aim-prompt--action"] = new Style("fill-info", "text"),
            ["zone-safe"] = new Style(null, "zone-safe"),
            ["zone-vicinity"] = new Style(null, "zone-vicinity"),
            ["zone-live"] = new Style(null, "zone-live"),
            ["zone-none"] = new Style(null, "text-muted"),
            ["clock-normal"] = new Style(null, "text"),
            ["clock-low"] = new Style(null, "zone-vicinity"),
            ["clock-emergency"] = new Style(null, "zone-live"),
            ["question-feedback--ok"] = new Style("fill-success", "text"),
            ["question-feedback--bad"] = new Style("fill-danger", "text"),
            ["question-option--right"] = new Style("fill-success", "text"),
            ["question-option--wrong"] = new Style("fill-danger", "text"),
            ["question-option--other"] = new Style(null, "text-muted"),
            // Scada.uss: the alarm row's left bar (the fill here) by severity, white text on the panel beside it.
            ["scada-alarm--trip"] = new Style("zone-live", "text"),
            ["scada-alarm--alarm"] = new Style("zone-live", "text"),
            ["scada-alarm--warning"] = new Style("zone-vicinity", "text"),
            ["scada-alarm--info"] = new Style("fill-info", "text"),
            ["scada-swatch--hv24"] = new Style("zone-live", "panel"), // white on vermillion is 3.9:1
            ["scada-swatch--lv460"] = new Style("zone-vicinity", "panel"),
            ["scada-swatch--lv240"] = new Style("accent-current", "panel"),
            ["scada-swatch--dead"] = new Style("zone-none", "panel"),
            ["scada-swatch--unproven"] = new Style("panel", "text"),
            ["report-verdict--passed"] = new Style("fill-success", "text"),
            ["report-verdict--failed"] = new Style("fill-danger", "text"),
            ["task--done"] = new Style(null, "zone-safe"),
            ["task--current"] = new Style(null, "accent-current"),
            ["task--next"] = new Style(null, "accent-current"), // free choice with Guide me: the suggested station
            ["task--outage"] = new Style(null, "zone-live"),
            ["task--missed"] = new Style(null, "zone-live"),
            ["task--todo"] = new Style(null, "text-muted"),
            ["inventory--on"] = new Style(null, "zone-safe"),
            ["inventory--unsuitable"] = new Style(null, "zone-live"),
            ["inventory--off"] = new Style(null, "text"),
        };

        /// <summary>
        /// The style of a class list ("scada-swatch--hv24 scada-swatch--unproven"): the last known class wins, as in
        /// CSS where the later rule overrides; an empty or unknown list is plain text on the panel.
        /// </summary>
        public static Style StyleOf(string? classes)
        {
            var style = new Style(null, "text");
            foreach (var name in (classes ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (Styles.TryGetValue(name, out var known))
                {
                    style = known;
                }
            }
            return style;
        }

        /// <summary>The red, green and blue of "#RRGGBB" in 0..1 (for contrast checks; Unity uses Color.FromHtml).</summary>
        public static (double R, double G, double B) Rgb(string hex)
        {
            if (hex == null || hex.Length != 7 || hex[0] != '#')
            {
                throw new ArgumentException($"not a #RRGGBB colour: '{hex}'", nameof(hex));
            }
            double Channel(int i) => int.Parse(hex.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return (Channel(1), Channel(3), Channel(5));
        }

        /// <summary>palette.js <c>contrastRatio</c>: WCAG 2.x contrast of two "#RRGGBB" colours (1 to 21).</summary>
        public static double Contrast(string a, string b)
        {
            static double Luminance(string hex)
            {
                var (r, g, bl) = Rgb(hex);
                static double Lin(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
                return 0.2126 * Lin(r) + 0.7152 * Lin(g) + 0.0722 * Lin(bl);
            }
            var la = Luminance(a);
            var lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }
    }
}
