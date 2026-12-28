using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-348: the signs' shapes (scene.js <c>sign</c>) on every warning sign size v1 uses.</summary>
public class SignArtTests
{
    [TestCase(0.32, 0.42)]
    [TestCase(0.3, 0.4)]
    [TestCase(0.45, 0.6)]
    [TestCase(0.45, 0.5)]
    public void TheTriangleSitsOnTheBoardAboveTheText(double w, double h)
    {
        var layers = SignArt.Symbol(w, h);
        Assert.That(layers.Select(l => l.Name), Is.EqualTo(new[] { "Border", "Triangle", "Flash" }));
        var (border, yellow, flash) = (layers[0].Points, layers[1].Points, layers[2].Points);
        Assert.That(border.All(p => Math.Abs(p.X) < w / 2 && Math.Abs(p.Y) < h / 2), "inside the board");
        Assert.That(yellow.All(p => Inside(border, p)), "the yellow inside its border");
        Assert.That(flash.All(p => Inside(border, p)), "the flash inside the triangle (its tip touches the border, as in v1)");
        // The border is v1's 12 pixel stroke (canvas 256 pixels wide), measured at the bottom edge.
        Assert.That(yellow.Min(p => p.Y) - border.Min(p => p.Y), Is.EqualTo(12 * w / 256).Within(1e-9));

        var top = SignArt.TextCentreY(w, h, 2, true) + 0.5 * (32 + 26) * w / 256;
        Assert.That(top, Is.LessThan(border.Min(p => p.Y)), "two lines of text below the triangle");
        Assert.That(SignArt.TextCentreY(w, h, 2, true) - 0.5 * (32 + 26) * w / 256, Is.GreaterThan(-h / 2));
        Assert.That(SignArt.TextCentreY(w, h, 3, false), Is.EqualTo(0).Within(1e-9), "information boards: centred");
    }

    [Test]
    public void EverySignTextFitsItsBoardWithoutBreakingAWord()
    {
        var pool = PoolLoader.LoadFile(RepoData.CasesJson);
        var signs = pool.Cases.Cast<Case>().Concat(pool.Emergencies).Where(c => StationPlan.Templates.Contains(c.Station))
            .SelectMany(c => StationPlan.For(c, c is Emergency ? pool.Layout.EmergencySlot : pool.Layout.Slots[0]).Parts)
            .Where(p => p.Shape == StationShape.Sign).ToList();
        Assert.That(signs, Is.Not.Empty);
        foreach (var sign in signs)
        {
            var text = sign.Text!;
            var size = SignArt.TextHeight(text, sign.W, sign.H, sign.Warning);
            var lines = text.Split('\n');
            Assert.That(lines.Max(SignArt.LineWidthEm) * size, Is.LessThanOrEqualTo(SignArt.MaxLineShare * sign.W + 1e-9), text);
            Assert.That(Math.Abs(SignArt.TextCentreY(sign.W, sign.H, lines.Length, sign.Warning)) + lines.Length * 1.25 * size / 2,
                Is.LessThan(sign.H / 2), $"{text}: height");
            // v1's size (26 of 256 canvas pixels), at most a tenth smaller on the longest lines.
            Assert.That(size, Is.GreaterThan(0.9 * 26 / 256 * sign.W), $"{text}: readable");
        }
    }

    [Test]
    public void TextHasVersion1sSize()
    {
        Assert.That(SignArt.TextHeight("DANGER\n24 kV", 0.32, 0.42, true), Is.EqualTo(0.0325).Within(1e-9));
        Assert.That(SignArt.TextHeight("PPE", 0.6, 0.4, false), Is.EqualTo(0.0609375).Within(1e-9));
        // The entrance's board is wider than high like v1's own, so its height does not count (T-374).
        Assert.That(SignArt.TextHeight("Authorised\n(skilled)\npersons only", 0.6, 0.45, false), Is.EqualTo(0.0609375).Within(1e-9));
        // C12's phase labels: v1's infoBoard scaled by 0.35 × 0.5 (stations.js:1065), so half its text height.
        Assert.That(SignArt.TextHeight("L1", 0.21, 0.2, false), Is.EqualTo(0.0609375 / 2).Within(1e-9));
        // A word too long for its board gets a smaller font.
        Assert.That(SignArt.TextHeight("SWITCHBOARD ROOM\nA", 0.2, 0.4, true), Is.LessThan(26 * 0.2 / 256));
    }

    private static bool Inside((double X, double Y)[] triangle, (double X, double Y) p)
    {
        var sides = Enumerable.Range(0, 3).Select(i =>
        {
            var (a, b) = (triangle[i], triangle[(i + 1) % 3]);
            return (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
        }).ToList();
        return sides.All(s => s > 0) || sides.All(s => s < 0);
    }
}
