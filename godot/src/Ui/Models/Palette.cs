#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;

namespace HvGame.Ui
{
    /// <summary>
    /// The one source of the UI colours of version 3 (T-299): the Okabe-Ito tokens of web/js/palette.js
    /// (<c>PALETTE</c>, docs/unity-ui.md Palette), its panel and fill opacities, the flash colours of flash.js and the
    /// pictogram colours of icons.js. tests/test_godot_ui.py compares these values with the JavaScript. The panels themselves
    /// are light gray (T-453): <see cref="Light"/> has the same names with values for dark text, and <see cref="Styles"/> are the
    /// light panels'. godot/src/Ui uses only names of tokens, never a colour literal. Pure: no
    /// Godot; the panels turn "#RRGGBB" into a <c>Color</c> with <c>Color.FromHtml</c>.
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

        /// <summary>
        /// The tokens inside the light gray panels (T-453), equal to the Unity desktop game's (<c>Palette.Light</c> there): every name of
        /// <see cref="Tokens"/>, darker in the same family of colours, so that it can be read on gray, and the names that only a light
        /// panel needs. field: cards, answers, inputs, keys. raised: buttons. tint: under the pointer, and the prompt of an action.
        /// edge: frames. on-fill: text on the dark fills. mark-warning and mark-current: orange and yellow, only as a fill below
        /// dark text. <see cref="Tokens"/> stay for what lies on the scene: signs, crosshair, flashes, the camera's picture.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>
        {
            ["panel"] = "#D8DADC",
            ["zone-safe"] = "#005A40",
            ["zone-vicinity"] = "#7A4300",
            ["zone-live"] = "#9E2A00",
            ["zone-none"] = "#4A545E",
            ["accent-current"] = "#5C4A00",
            ["accent-held"] = "#004B78",
            ["fill-info"] = "#006BA8",
            ["fill-success"] = "#006B4E",
            ["fill-danger"] = "#A83A00",
            ["text"] = "#14191F",
            ["text-muted"] = "#424C56",
            ["field"] = "#EFF1F2",
            ["raised"] = "#C4C8CC",
            ["tint"] = "#D2E4F0",
            ["edge"] = "#616C76",
            ["on-fill"] = "#FFFFFF",
            ["mark-warning"] = "#F0A31A",
            ["mark-current"] = "#F0E442",
        };

        // The opacities of version 1's panels. The light panels are opaque; the values stay equal in all games.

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

        /// <summary>The colour of token <paramref name="name"/> in a light panel; throws for an unknown token.</summary>
        public static string InPanel(string name) =>
            Light.TryGetValue(name, out var hex) ? hex : throw new ArgumentException($"unknown colour token '{name}'", nameof(name));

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
        /// tokens of <see cref="Light"/>: white on the dark fills, dark text on orange and yellow, which are never a text colour.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, Style> Styles = new Dictionary<string, Style>
        {
            ["message--info"] = new Style("fill-info", "on-fill"),
            ["message--success"] = new Style("fill-success", "on-fill"),
            ["message--warning"] = new Style("mark-warning", "text"),
            ["message--danger"] = new Style("fill-danger", "on-fill"),
            ["aim-prompt"] = new Style("panel", "text"),
            ["aim-prompt--action"] = new Style("tint", "text"),
            ["zone-safe"] = new Style(null, "zone-safe"),
            ["zone-vicinity"] = new Style("mark-warning", "text"),
            ["zone-live"] = new Style("fill-danger", "on-fill"),
            ["zone-none"] = new Style(null, "text-muted"),
            ["clock-normal"] = new Style(null, "text"),
            ["clock-low"] = new Style("mark-warning", "text"),
            ["clock-emergency"] = new Style("fill-danger", "on-fill"),
            ["question-feedback--ok"] = new Style("fill-success", "on-fill"),
            ["question-feedback--bad"] = new Style("fill-danger", "on-fill"),
            ["question-option--right"] = new Style("fill-success", "on-fill"),
            ["question-option--wrong"] = new Style("fill-danger", "on-fill"),
            ["question-option--other"] = new Style(null, "text-muted"),
            // Scada.uss: the alarm row's left bar (the fill here) by severity, the text on the panel beside it.
            ["scada-alarm--trip"] = new Style("zone-live", "text"),
            ["scada-alarm--alarm"] = new Style("zone-live", "text"),
            ["scada-alarm--warning"] = new Style("zone-vicinity", "text"),
            ["scada-alarm--info"] = new Style("fill-info", "text"),
            ["scada-swatch--hv24"] = new Style("zone-live", "panel"),
            ["scada-swatch--lv460"] = new Style("zone-vicinity", "panel"),
            ["scada-swatch--lv240"] = new Style("accent-current", "panel"),
            ["scada-swatch--dead"] = new Style("zone-none", "panel"),
            ["scada-swatch--unproven"] = new Style("panel", "text"),
            ["report-verdict--passed"] = new Style("fill-success", "on-fill"),
            ["report-verdict--failed"] = new Style("fill-danger", "on-fill"),
            ["task--done"] = new Style(null, "zone-safe"),
            ["task--current"] = new Style("mark-current", "text"),
            ["task--next"] = new Style("mark-current", "text"), // free choice with Guide me: the suggested station
            ["task--outage"] = new Style(null, "zone-live"),
            ["task--missed"] = new Style(null, "zone-live"),
            ["task--todo"] = new Style(null, "text-muted"),
            ["inventory--on"] = new Style("fill-success", "on-fill"),
            ["inventory--unsuitable"] = new Style("fill-danger", "on-fill"),
            // The head of the current step's card, and of the status panel in an emergency.
            ["now--task"] = new Style("mark-current", "text"),
            ["now--emergency"] = new Style("fill-danger", "on-fill"),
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

        /// <summary>The frame or bar beside a style: its fill, or for a pale fill the dark token that belongs to it.</summary>
        public static string EdgeOf(Style style) => style.Fill switch
        {
            null => style.Text,
            "mark-warning" => "zone-vicinity",
            "mark-current" => "accent-current",
            "tint" => "fill-info",
            "panel" => "edge",
            _ => style.Fill,
        };

        /// <summary>The red, green and blue of "#RRGGBB" in 0..1 (for contrast checks; Godot uses Color.FromHtml).</summary>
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
