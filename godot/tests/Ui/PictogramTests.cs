#nullable enable

using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests.Ui
{
    /// <summary>T-396: the pictures of PPE and tools.</summary>
    public class PictogramTests
    {
        private static readonly string[] Elements = { "svg", "g", "path", "rect", "circle", "ellipse" }; // what Godot's renderer surely knows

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

        /// <summary>T-453: every shape has the dark outline, on the light tile, and the tile lies on the light cards.</summary>
        [Test]
        public void TheOutlineIsClearOnTheTileAndOnTheLightCards()
        {
            foreach (var ground in new[] { Palette.Icon["silver"], Palette.InPanel("field"), Palette.InPanel("tint"), Palette.InPanel("fill-info") })
            {
                Assert.That(Math.Max(Palette.Contrast(Palette.IconOutline, ground), Palette.Contrast(Palette.Icon["silver"], ground)),
                    Is.GreaterThanOrEqualTo(3), ground);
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
                    sheet.Append(Pictograms.Svg(items[n].Id, pixels, strike).Replace("<svg ", $"<svg x=\"{x + dx}\" y=\"{y + dy}\" "));
                }
                sheet.Append($"<text x=\"{x}\" y=\"{y + 160}\" font-family=\"sans-serif\" font-size=\"13\" fill=\"{Palette.InPanel("text")}\">{items[n].Label}</text>");
            }
            var (w, h) = (columns * wide + 10, (items.Count + columns - 1) / columns * high);
            File.WriteAllText(file, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{w}\" height=\"{h}\"><rect width=\"{w}\" height=\"{h}\" fill=\"{Palette.InPanel("field")}\"/>{sheet}</svg>");
        }
    }
}
