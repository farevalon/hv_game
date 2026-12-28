#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace HvGame.Ui
{
    /// <summary>
    /// The pictures of the PPE and tools (T-396), our own vector drawings: one SVG per item of the pool, with the shapes and colours of what
    /// the worker wears and holds (<c>HandTools</c>, <c>WorkerLook</c>). Each differs from the others in its shape, not only in colour. A picture
    /// shows the item, never whether it is the right one. Colours are names in braces, keys of <see cref="Palette.Icon"/>. An unknown id gets
    /// the fallback, so a new pool item never breaks a panel. Pure; <c>PictogramView</c> renders them.
    /// </summary>
    public static class Pictograms
    {
        /// <summary>The drawings' grid.</summary>
        public const int Grid = 64;

        /// <summary>The strike over an unsuitable item: the live zone's vermillion (icons.js <c>STRIKE</c>).</summary>
        public const string StrikeToken = "zone-live";

        private static readonly Regex Colour = new(@"\{(\w+)\}");

        // Lines are drawn in the outline colour, 2 wide, unless they say otherwise; shapes name their fill.
        private static string Path(string d, string fill = "none", string more = "") => $"<path d=\"{d}\" fill=\"{(fill == "none" ? fill : "{" + fill + "}")}\"{more}/>";

        private static string Line(string d, string colour, double width) =>
            Path(d, "none", string.Create(CultureInfo.InvariantCulture, $" stroke=\"{{{colour}}}\" stroke-width=\"{width}\""));

        /// <summary>A bar, hose or pole along a path, with its outline.</summary>
        private static string Bar(string d, string colour, double width, string cap = "round") =>
            $"<g stroke-linecap=\"{cap}\">" + Line(d, "line", width + 4) + Line(d, colour, width) + "</g>";

        private static string Rect(double x, double y, double w, double h, double r, string fill, string more = "") =>
            string.Create(CultureInfo.InvariantCulture, $"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" rx=\"{r}\" fill=\"{{{fill}}}\"{more}/>");

        private static string Disc(double x, double y, double r, string fill, string more = "") =>
            string.Create(CultureInfo.InvariantCulture, $"<circle cx=\"{x}\" cy=\"{y}\" r=\"{r}\" fill=\"{{{fill}}}\"{more}/>");

        private static string Turned(double degrees, double x, double y, string body) =>
            string.Create(CultureInfo.InvariantCulture, $"<g transform=\"rotate({degrees} {x} {y})\">{body}</g>");

        private const string Plain = " stroke=\"none\"", Thin = " stroke-width=\"1.4\"";

        /// <summary>Light from the left on a coloured part.</summary>
        private static string Shine(string d, double width = 2.5) =>
            Path(d, "none", string.Create(CultureInfo.InvariantCulture, $" stroke=\"{{white}}\" stroke-width=\"{width}\" stroke-opacity=\"0.6\""));

        // The mark of tools and helmets for live working (IEC 60417-5216).
        private static string DoubleTriangle(double x, double y, double s) => string.Create(CultureInfo.InvariantCulture,
            $"<path d=\"M{x - s} {y - s}H{x + s}L{x} {y + 0.7 * s}ZM{x} {y - 0.7 * s}L{x + s} {y + s}H{x - s}Z\" fill=\"{{yellow}}\" stroke-width=\"1.6\"/>");

        private static string Hand(string colour) =>
            Bar("M23 34V15M31 34V10M39 34V13M47 34V19M24 41L12 30", colour, 6.5)
            + Rect(18.5, 28, 33, 20, 6, colour) + Line("M23 31V15M31 31V10M39 31V13M47 31V19M24 40L12 30", colour, 6.5);

        private static string Extinguisher(string band, string inside) =>
            Rect(26, 11, 10, 8, 2, "brass") + Bar("M24 7L45 4", "black", 3) + Bar("M36 13L46 12", "steel", 2)
            + Path("M22 26Q22 18 31 18H33Q42 18 42 26V56Q42 60 38 60H26Q22 60 22 56Z", "red")
            + Rect(22, 30, 20, 15, 0, band) + inside + Rect(23, 55, 18, 5, 2, "black");

        private static string Pole(string colour) =>
            Bar("M32 62V22", colour, 4.5, "butt") + Bar("M32 60V49", "black", 6) + Path("M23 45H41L38 41H26Z", "red");

        private static readonly IReadOnlyDictionary<string, string> Drawings = new Dictionary<string, string>
        {
            ["arc_suit"] =
                Path("M18 35H46L49 60H35L32 45L29 60H15Z", "black")
                + Path("M24 5L13 9L4 30L12 34L18 23V38H46V23L52 34L60 30L51 9L40 5Q32 12 24 5Z", "black")
                + Line("M32 12V37M19 38H45M32 45V41", "steel", 1.6)
                + Rect(18, 29, 28, 4, 0, "yellow", Thin) + Path("M17 49L30 49L29.4 53H16.6ZM34 49H47.4L47.9 53H34.8Z", "yellow", Thin)
                + Path("M7.5 23L15 26.5L13.6 30L5.8 26.5ZM56.5 23L49 26.5L50.4 30L58.2 26.5Z", "yellow", Thin)
                + Path("M42 12L36 20H40L38 27L45 18H41Z", "orange", Thin),
            ["fleece_jacket"] =
                Path("M22 9L12 13L3 42Q3 46 8 47L13 46L17 32V52Q17 58 22 57Q27 60 32 57Q37 60 42 57Q47 58 47 52V32L51 46L56 47Q61 46 61 42L52 13L42 9Z", "purple")
                + Path("M22 10Q22 4 27 4H37Q42 4 42 10L38 17H26Z", "white")
                + Line("M32 17V56", "white", 2.4) + Line("M32 17V56", "line", 0.8)
                + Line("M21 24Q23 21 25 24T29 24M36 24Q38 21 40 24T44 24M21 33Q23 30 25 33T29 33M36 33Q38 30 40 33T44 33M21 42Q23 39 25 42T29 42M36 42Q38 39 40 42T44 42M10 35Q12 32 14 35M50 35Q52 32 54 35", "white", 1.8)
                + Path("M20 48H28M36 48H44"),
            ["face_shield"] =
                Path("M12 25Q12 5 32 5Q52 5 52 25Z", "white") + Path("M26 6V20M38 6V20", "none", Thin)
                + Path("M11 24H53L51 49Q42 60 32 60Q22 60 13 49Z", "lightBlue") + Shine("M19 31L20 46Q23 51 27 53", 4) + Shine("M27 31V39", 3)
                + Rect(7, 20, 50, 7, 3, "black") + Disc(11, 24, 4.5, "steel"),
            ["helmet"] =
                Path("M12 36Q14 52 28 58M46 36Q44 50 28 58", "none", " stroke-width=\"3\"") + Rect(23, 54, 10, 6, 3, "black")
                + Path("M7 36Q7 9 30 9Q50 9 51 33L61 37Q62 41 57 41H9Q5 41 7 36Z", "white")
                + Path("M22 11Q17 20 17 32M36 10Q41 19 41 31", "none", Thin) + Line("M8 36H52", "line", 1.6) + DoubleTriangle(29, 23, 6),
            ["gloves_class0"] =
                Hand("red") + Path("M19 43H51L55 60H15Z", "red") + Bar("M15 60H55", "yellow", 2.5)
                + "<ellipse cx=\"35\" cy=\"48.5\" rx=\"6.5\" ry=\"7\" fill=\"{white}\"/><ellipse cx=\"35\" cy=\"48.5\" rx=\"2.4\" ry=\"3.6\" stroke-width=\"2.2\" fill=\"none\"/>"
                + Shine("M21.5 24V15M29.5 23V10"),
            ["leather_gloves"] =
                Hand("brown") + Rect(20, 46, 30, 12, 2, "yellow") + Line("M26 47V57M32 47V57M38 47V57M44 47V57", "brownDark", 2)
                + Rect(24, 31, 23, 11, 4, "brownDark", " stroke=\"{yellow}\" stroke-width=\"1.4\" stroke-dasharray=\"2.5 2.5\"")
                + Line("M23 21H23.1M31 17H31.1M39 20H39.1M47 24H47.1", "brownDark", 4),
            ["boots"] =
                Path("M15 5H34V28Q36 34 46 36Q58 38 58 48V52H11V43Q15 35 15 28Z", "black")
                + Path("M45 52V41Q45 37 49 37Q58 40 58 48V52Z", "steel") + Path("M9 51H59V56Q59 59 56 59H34V56H27V59H12Q9 59 9 56Z", "brown")
                + Rect(13, 4, 23, 6, 3, "steelDark") + Line("M26 16H35M26 22H35M27 28H36M30 34L38 31", "yellow", 2.6) + Path("M15 5Q10 6 13 12", "none", " stroke-width=\"2.6\"")
                + Shine("M18 14V27", 2),
            ["insulated_tools"] =
                // A spanner and a screwdriver, insulated up to their tips.
                Turned(45, 32, 32, Path("M26 1L24 9Q24 15 32 15Q40 15 40 9L38 1L35 3V8H29V3Z", "steel") + Bar("M32 18V58", "red", 6) + Bar("M32 50V58", "yellow", 6))
                + Turned(-45, 32, 32, Path("M30 -2H34V10H30Z", "steel") + Bar("M32 8V34", "red", 3) + Path("M26 36Q26 32 32 32Q38 32 38 36V60Q38 65 32 65Q26 65 26 60Z", "red")
                    + Rect(26, 37, 12, 4, 0, "yellow", Thin) + Line("M32 45V59", "yellow", 2.4))
                + DoubleTriangle(32, 55, 7),
            ["lv_tester"] =
                Line("M20 50Q20 62 34 62Q51 62 51 50", "line", 3.4)
                + Bar("M20 11V4M51 17V6", "steel", 1.6) + Path("M15 16L18 9H22L25 16ZM47 22L49 15H53L55 22Z", "black")
                + Rect(9, 14, 22, 38, 4, "yellow") + Rect(13, 18, 14, 11, 1.5, "black") + Line("M16 25L18 21M20 25L22 21M23 25L25 21", "lightBlue", 1.8)
                + Disc(14.5, 35, 2.3, "red", Thin) + Disc(20, 35, 2.3, "orange", Thin) + Disc(25.5, 35, 2.3, "green", Thin) + Disc(20, 43, 3.4, "black")
                + Rect(45, 21, 12, 31, 4, "yellow") + Rect(45, 40, 12, 6, 0, "black"),
            ["hv_detector"] = Turned(40, 32, 32,
                Bar("M32 68V24", "orange", 5, "butt") + Bar("M32 68V56", "black", 7) + Path("M22 51H42L38 46H26Z", "red")
                + Bar("M32 0V-8", "steel", 2) + Path("M27 2L29 -3H35L37 2Z", "black") + Rect(21, 1, 22, 25, 4, "yellow") + Disc(27, 7.5, 3.2, "red", Thin) + Disc(37, 7.5, 3.2, "green", Thin)
                + Path("M34 11L27 18H31L29 25L37 16.5H33Z", "black", Plain)),
            ["earthing_set"] =
                // The clamp on its stick, the lead to the earth clamp, and the earth symbol.
                Bar("M22 16Q40 8 47 22Q52 36 44 42Q32 50 28 38Q28 26 42 28Q58 32 56 50", "brass", 3)
                + Bar("M15 62V24", "yellow", 4.5, "butt") + Bar("M15 60V50", "black", 6) + Path("M6 46H24L21 42H9Z", "red")
                + Path("M6 5Q15 0 24 5V11H19V9Q15 7 12 9V15H21V22H6Z", "steel") + Path("M24 15H29M29 11V19", "none", " stroke-width=\"3\"")
                + Disc(51, 53, 9, "green") + Line("M51 47V52M45.5 52H56.5M47.5 55.5H54.5M49.7 59H52.3", "white", 2),
            ["fuse_tongs"] =
                Pole("orange") + Path("M14 32V25H50V32Z", "black") + Bar("M32 28V25", "steel", 2)
                + Rect(3, 9, 58, 11, 3, "white") + Rect(1, 7, 12, 15, 2.5, "steel") + Rect(51, 7, 12, 15, 2.5, "steel") + Line("M25 14.5H39", "red", 3)
                + Path("M16 30V6Q16 3 19 3H22V30ZM48 30V6Q48 3 45 3H42V30Z", "black") + Line("M19 7V12M45 7V12", "red", 2.6),
            ["thermal_camera"] =
                Path("M21 40H41L45 57Q45 61 41 61H29Q26 61 25 57Z", "black") + Path("M22 5H42V12H22Z", "steelDark") + Rect(6, 9, 52, 35, 6, "yellow") + Rect(10, 13, 36, 27, 3, "black")
                + Rect(12.5, 15.5, 31, 22, 1, "purple", Plain) + Path("M12.5 37.5V31Q18 19 28 18T43.5 28V37.5Z", "red", Plain) + Path("M19 37.5Q19 24 28 23T38 37.5Z", "orange", Plain)
                + Path("M24 37.5Q24 28 28.5 28T33 37.5Z", "yellow", Plain) + Line("M28 21V25M28 31V35M21 28H25M31 28H35", "white", 1.6)
                + Disc(52, 18, 2.6, "red", Thin) + Disc(52, 26.5, 2.6, "white", Thin) + Disc(52, 35, 2.6, "green", Thin) + Path("M26 48H34", "none", " stroke=\"{red}\" stroke-width=\"4\""),
            ["padlock_tag"] =
                Bar("M12 32V19Q12 8 22 8T32 19V32", "steel", 4, "butt") + Path("M32 16Q44 12 48 26", "none", " stroke-width=\"1.8\"")
                + Rect(5, 29, 34, 29, 4, "red") + Disc(22, 41, 4, "black", Plain) + Path("M20 42H24L25 51H19Z", "black", Plain) + Shine("M9.5 34V52")
                + Turned(-8, 49, 40, Path("M41 28L45 22H53L57 28V60H41Z", "white") + Rect(41, 29, 16, 9, 0, "red") + Disc(49, 26, 1.6, "line", Plain) + Line("M49 31V34M49 36V36.1", "white", 1.8)
                    + Path("M44 43H54M44 48H54M44 53H51", "none", " stroke-width=\"1.8\"")),
            ["ct_shorting_link"] =
                // Test terminals with their wires; brass links join them in pairs.
                Bar("M11 26V5M25 26V5M39 26V5M53 26V5", "blue", 2.4) + Rect(3, 22, 58, 36, 3, "steel") + Path("M18 22V58M32 22V58M46 22V58", "none", Thin)
                + Rect(5, 33, 26, 13, 5, "brass") + Rect(33, 33, 26, 13, 5, "brass")
                + Disc(11, 39.5, 4.6, "white") + Disc(25, 39.5, 4.6, "white") + Disc(39, 39.5, 4.6, "white") + Disc(53, 39.5, 4.6, "white")
                + Path("M9 41.5L13 37.5M23 41.5L27 37.5M37 41.5L41 37.5M51 41.5L55 37.5") + Line("M8 52H14M22 52H28M36 52H42M50 52H56", "white", 3),
            ["insulating_cover"] =
                // A rigid shroud, open below, over a bar.
                Path("M17 41L23 38V58L17 61Z", "steel") + Path("M20 41L58 26V36L23 50Z", "steel")
                + Path("M20 19L42 5Q57 5 58 21V42L34 56V35Q34 20 20 19Z", "orange") + Path("M20 19L42 5Q50 5 54 10L32 25Q28 19 20 19Z", "white", " fill-opacity=\"0.4\"")
                + Path("M4 58V35Q5 19 20 19Q34 20 34 35V56L38 58L34 61H27V36Q27 27 19.5 27T12 36V61H1L4 58Z", "orange")
                + Path("M40 32L52 25V35L40 42Z", "white", Thin) + Path("M43 34.5L49 31", "none", " stroke-width=\"1.8\""),
            ["voltage_pen"] =
                Turned(45, 32, 32, Path("M30 -2H34L36 7V14H28V7Z", "white") + Rect(27, 13, 10, 6, 1, "orange") + Rect(26.5, 19, 11, 44, 3.5, "red") + Rect(26.5, 57, 11, 10, 3.5, "black")
                    + Bar("M41 58V36M38 58H41", "steel", 1.4) + Rect(29.5, 27, 5, 5, 1, "black", Plain) + Shine("M29.6 37V53", 2))
                + Line("M44 4Q37 11 38 20M60 20Q53 27 44 26", "red", 2.8) + Line("M35 1Q28 10 29 20M63 29Q54 36 44 35", "red", 2.8),
            ["co2_extinguisher"] =
                Bar("M28 15Q12 14 12 30", "black", 2) + Path("M9 29H15L21 53Q12 57 3 53Z", "black") + Line("M10 34L7 50", "steel", 2)
                + "<g transform=\"translate(8 0)\">" + Extinguisher("black", Line("M29 34.5Q25 33.5 25 37.5T29 40.5M37.3 39.5Q37.5 38 39 38T40.4 39.8Q40 41.5 37.3 43.3H40.6", "white", 1.6)
                    + "<ellipse cx=\"33.3\" cy=\"37.5\" rx=\"2.3\" ry=\"3.2\" fill=\"none\" stroke=\"{white}\" stroke-width=\"1.6\"/>") + "</g>",
            ["water_extinguisher"] =
                Bar("M27 15Q9 14 10 36V44", "black", 2) + Path("M7.5 43H12.5L11.5 54H8.5Z", "steel") + Disc(43, 21, 5.5, "white") + Line("M43 21L45.5 18.5", "red", 1.8)
                + Extinguisher("white", Path("M32 31.5Q37 37.5 36.5 40T32 43.6T27.5 40T32 31.5Z", "blue", Thin)) + Shine("M26 48V53"),
            ["grp_ladder"] =
                // Leaning against a post, seen a little from the side; rails and rungs of glass fibre, nothing conductive.
                Bar("M57 2V62", "steelDark", 3, "butt") + Bar("M13 50L34 53M17 39L38 42M21 28L42 31M25 17L46 20", "yellow", 2.6)
                + Bar("M10 59L30 3M31 61L51 6", "yellow", 5, "butt") + Path("M5 55L14 58L12 63H3ZM26 57L35 60L33 64H24Z", "black")
                + Turned(20, 21, 30, Rect(18.8, 24, 4.4, 12, 0.5, "white", Thin)),
            ["aluminium_ladder"] =
                Bar("M22 11H42M22 21H42M22 31H42M22 41H42M22 51H42", "silver", 3.4)
                + Bar("M20 3V58M44 3V58", "steel", 5, "butt") + Shine("M19 5V54M43 5V54", 2) + Bar("M8 58H56", "steelDark", 3.5) + Rect(5, 56, 7, 6, 1.5, "black") + Rect(52, 56, 7, 6, 1.5, "black"),
            ["metal_tape"] =
                Path("M36 47H60V55H36Z", "yellow") + Path("M41 47V51M45.5 47V50M50 47V51M54.5 47V50", "none", Thin) + Path("M59 44H62V60H59Z", "steel")
                + Path("M7 17Q7 11 13 11H28Q42 11 42 26V55H11Q7 55 7 51Z", "steel") + Disc(24, 32, 12, "yellow") + Disc(24, 32, 4.5, "black")
                + Path("M24 22.5V25M33.5 32H31M14.5 32H17M24 41.5V39") + Rect(16, 7, 12, 6, 2, "black") + Shine("M11 21V48"),
            ["wooden_broom"] =
                "<g transform=\"translate(5 -3)\">" + Bar("M56 6L28 34", "brown", 4) + Turned(45, 20, 42, Path("M5 45H35L38 58Q33 55 30 59Q26 55 22 59Q18 55 14 59Q10 55 7 59L2 58Z", "brass")
                    + Path("M11 48V54M17 48V54M23 48V54M29 48V54", "none", Thin) + Rect(4, 36, 32, 10, 3, "brown") + Rect(15, 29, 10, 8, 2, "red")) + "</g>",
        };

        private static readonly string Unknown =
            Rect(9, 9, 46, 46, 6, "steel", " stroke-dasharray=\"5 4\"") + Path("M24 26Q24 17 32 17T40 25Q40 30 34 32T32 38M32 46V46.1", "none", " stroke=\"{white}\" stroke-width=\"5\"");

        /// <summary>The ids with a drawing of their own.</summary>
        public static IEnumerable<string> Ids => Drawings.Keys;

        /// <summary>True if item <paramref name="id"/> has its own drawing.</summary>
        public static bool Has(string? id) => id != null && Drawings.ContainsKey(id);

        /// <summary>
        /// The picture of item <paramref name="id"/> as an SVG of <paramref name="pixels"/> on a light tile, or the fallback; with the strike if
        /// <paramref name="unsuitable"/>.
        /// </summary>
        public static string Svg(string? id, int pixels, bool unsuitable = false)
        {
            var body = Has(id) ? Drawings[id!] : Unknown;
            var strike = unsuitable
                ? $"<path d=\"M9 9L55 55\" stroke=\"{Palette.Token("text")}\" stroke-width=\"11\"/><path d=\"M9 9L55 55\" stroke=\"{Palette.Token(StrikeToken)}\" stroke-width=\"6.5\"/>"
                : "";
            return Colour.Replace(
                $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{pixels}\" height=\"{pixels}\" viewBox=\"0 0 {Grid} {Grid}\">"
                + Rect(0, 0, Grid, Grid, 6, "silver")
                + "<g transform=\"translate(3.2 3.2) scale(0.9)\" fill=\"none\" stroke=\"{line}\" stroke-width=\"2\" stroke-linejoin=\"round\" stroke-linecap=\"round\">"
                + $"{body}{strike}</g></svg>",
                m => m.Groups[1].Value == "line" ? Palette.IconOutline : Palette.Icon[m.Groups[1].Value]);
        }
    }
}
