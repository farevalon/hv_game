#nullable enable

using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-396: the pictures of PPE and tools.</summary>
    public class PictogramTests
    {
        private static readonly string[] Elements = { "svg", "g", "path", "rect", "circle", "ellipse" }; // what Unity's renderer surely knows

        private static string[] PoolIds => TestRuns.Plain().Pool.Items.Select(i => i.Id).ToArray();

        [Test]
        public void EveryPoolItemHasItsOwnPictureAndNoOtherIs() => Assert.That(Pictograms.Ids, Is.EquivalentTo(PoolIds));

        [Test]
        public void ThePicturesDifferInShapeNotOnlyInColour()
        {
            var shapes = PoolIds.Append(null).Select(id => Regex.Replace(Pictograms.Svg(id, 56), "#[0-9A-Fa-f]{6}", "")).ToList();
            Assert.That(shapes, Is.Unique);
        }

        [Test]
        public void ThePicturesAreValidDrawingsInPaletteColours()
        {
            var colours = Palette.Icon.Values.Append(Palette.IconOutline).ToHashSet();
            foreach (var id in PoolIds.Append(null))
            {
                var svg = Pictograms.Svg(id, 84);
                Assert.That(svg, Does.Not.Contain("{").And.Contain("width=\"84\" height=\"84\""), id);
                foreach (var element in XDocument.Parse(svg).Descendants())
                {
                    Assert.That(Elements, Does.Contain(element.Name.LocalName), id);
                    foreach (var a in element.Attributes().Where(a => a.Name.LocalName is "fill" or "stroke" && a.Value != "none"))
                    {
                        Assert.That(colours, Does.Contain(a.Value), id);
                    }
                    if (element.Attribute("d") is { } d)
                    {
                        Assert.That(d.Value, Does.Match(@"^M([MLHVQTZ]|-?\d+(\.\d+)?| )+$"), id);
                    }
                }
            }
        }

        [Test]
        public void AnUnsuitableItemHasTheStrikeAndAnUnknownOneTheFallback()
        {
            Assert.That(Palette.Token(Pictograms.StrikeToken), Is.EqualTo("#D55E00"));
            Assert.That(Pictograms.Svg("voltage_pen", 56, true), Does.Contain("#D55E00"));
            Assert.That(Pictograms.Svg("voltage_pen", 56), Does.Not.Contain("#D55E00"));
            Assert.That(Pictograms.Svg("no_such_item", 56), Is.EqualTo(Pictograms.Svg(null, 56)));
        }

        /// <summary>
        /// Curves with one control point reach Unity's painter as the same curve with two (T-463): with the painter's own quadratic curve, closed
        /// outlines had a spike to the corner of the picture.
        /// </summary>
        [Test]
        public void AQuadraticCurveIsDrawnAsTheSameCubicOne()
        {
            var steps = PictureShapes.Parse("<svg viewBox=\"0 0 64 64\"><path d=\"M10 40Q10 4 34 10T60 40Z\" fill=\"#FF0000\"/></svg>").Single().Steps;
            Assert.That(steps.Select(s => s.Kind), Is.EqualTo(new[] { PictureStepKind.Move, PictureStepKind.Cubic, PictureStepKind.Cubic, PictureStepKind.Close }));
            var from = (X: 10.0, Y: 40.0);
            foreach (var (step, control) in new[] { (steps[1], (X: 10.0, Y: 4.0)), (steps[2], (X: 58.0, Y: 16.0)) }) // T mirrors the control point
            {
                for (var t = 0.0; t <= 1; t += 0.125)
                {
                    var u = 1 - t;
                    double Cubic(double a, double b, double c, double d) => u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
                    double Quadratic(double a, double b, double c) => u * u * a + 2 * u * t * b + t * t * c;
                    Assert.That(Cubic(from.X, step.First.X, step.Second.X, step.End.X), Is.EqualTo(Quadratic(from.X, control.X, step.End.X)).Within(1e-9));
                    Assert.That(Cubic(from.Y, step.First.Y, step.Second.Y, step.End.Y), Is.EqualTo(Quadratic(from.Y, control.Y, step.End.Y)).Within(1e-9));
                }
                from = step.End;
            }
        }

        /// <summary>
        /// All pictures at the sizes of the cards and the status panel on a 1280 and a 1920 pixel wide screen, to look at:
        /// HVGAME_ICON_SHEET=/tmp/icons.svg dotnet test tests --filter ContactSheet
        /// </summary>
        [Test]
        public void ContactSheet()
        {
            if (Environment.GetEnvironmentVariable("HVGAME_ICON_SHEET") is not { Length: > 0 } file)
            {
                Assert.Ignore("HVGAME_ICON_SHEET names no file");
                return;
            }
            const int columns = 6, wide = 240, high = 190;
            var items = TestRuns.Plain().Pool.Items.Select(i => (Id: (string?)i.Id, i.Label)).Append((null, "unknown item")).ToList();
            var sheet = new StringBuilder();
            for (var n = 0; n < items.Count; n++)
            {
                var (x, y) = (n % columns * wide + 10, n / columns * high + 10);
                foreach (var (pixels, dx, dy, strike) in new[] { (128, 0, 0, false), (84, 134, 0, false), (56, 134, 90, false), (40, 194, 90, false), (28, 194, 134, true) })
                {
                    var svg = pixels == 84 ? FromShapes(items[n].Id, pixels) : Pictograms.Svg(items[n].Id, pixels, strike); // the second one as Unity draws it
                    sheet.Append(svg.Replace("<svg ", $"<svg x=\"{x + dx}\" y=\"{y + dy}\" "));
                }
                sheet.Append($"<text x=\"{x}\" y=\"{y + 160}\" font-family=\"sans-serif\" font-size=\"13\" fill=\"{Palette.Token("text")}\">{items[n].Label}</text>");
            }
            var (w, h) = (columns * wide + 10, (items.Count + columns - 1) / columns * high);
            File.WriteAllText(file, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w}\" height=\"{h}\"><rect width=\"{w}\" height=\"{h}\" fill=\"{Palette.Token("panel")}\"/>{sheet}</svg>");
        }

        /// <summary>The outlines that Unity's painter gets, written back as an SVG.</summary>
        private static string FromShapes(string? id, int pixels)
        {
            static string P((double X, double Y) p) => FormattableString.Invariant($"{p.X} {p.Y}");
            var svg = new StringBuilder($"<svg width=\"{pixels}\" height=\"{pixels}\" viewBox=\"0 0 {Pictograms.Grid} {Pictograms.Grid}\">");
            foreach (var shape in PictureShapes.Of(id))
            {
                var d = string.Concat(shape.Steps.Select(s => s.Kind switch
                {
                    PictureStepKind.Move => "M" + P(s.End),
                    PictureStepKind.Line => "L" + P(s.End),
                    PictureStepKind.Cubic => $"C{P(s.First)} {P(s.Second)} {P(s.End)}",
                    _ => "Z",
                }));
                svg.Append(FormattableString.Invariant($"<path d=\"{d}\" fill=\"{shape.Fill ?? "none"}\" fill-opacity=\"{shape.FillOpacity}\" stroke=\"{shape.Stroke ?? "none"}\" "))
                    .Append(FormattableString.Invariant($"stroke-opacity=\"{shape.StrokeOpacity}\" stroke-width=\"{shape.StrokeWidth}\" stroke-linejoin=\"round\" "))
                    .Append(shape.Dash == null ? "" : $"stroke-dasharray=\"{string.Join(" ", shape.Dash.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture)))}\" ")
                    .Append($"stroke-linecap=\"{(shape.RoundCaps ? "round" : "butt")}\"/>");
            }
            return svg.Append("</svg>").ToString();
        }
    }
}
