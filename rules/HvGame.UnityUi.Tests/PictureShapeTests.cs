#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>T-418: the item pictures as outlines for Unity's vector painter.</summary>
    public class PictureShapeTests
    {
        [Test]
        public void EveryPictureCanBeDrawnAndStaysOnItsGrid()
        {
            foreach (var id in TestRuns.Pool.Items.Select(i => i.Id))
            {
                var shapes = PictureShapes.Of(id);
                Assert.That(shapes, Is.Not.Empty, id);
                Assert.That(shapes.All(s => s.Fill != null || s.Stroke != null), id);
                Assert.That(shapes.SelectMany(s => s.Steps).All(s => On(s.End)), id);
                Assert.That(PictureShapes.Of(id, true).Count, Is.GreaterThan(shapes.Count), $"{id}: the strike of an unsuitable item");
            }
            static bool On((double X, double Y) p) =>
                p.X >= -1 && p.Y >= -1 && p.X <= Pictograms.Grid + 1 && p.Y <= Pictograms.Grid + 1;
        }

        [Test]
        public void ColoursLinesAndPlacesAreInherited()
        {
            var shapes = PictureShapes.Parse("<svg><g transform=\"translate(10 0) scale(2)\" stroke=\"#112233\" stroke-width=\"3\" fill=\"none\">" +
                "<path d=\"M1 2 3 4H5V6Q7 8 9 10T11 12Z\"/><circle cx=\"1\" cy=\"1\" r=\"1\" fill=\"#445566\" fill-opacity=\"0.5\"/></g>" +
                "<rect x=\"1\" y=\"2\" width=\"3\" height=\"4\" fill=\"#778899\"/></svg>");
            Assert.That(shapes, Has.Count.EqualTo(3));
            Assert.That(shapes[0].Fill, Is.Null);
            Assert.That(shapes[0].Stroke, Is.EqualTo("#112233"));
            Assert.That(shapes[0].StrokeWidth, Is.EqualTo(6));
            Assert.That(shapes[0].Steps.Select(s => s.End), Is.EqualTo(new[]
                { (12.0, 4.0), (16.0, 8.0), (20.0, 8.0), (20.0, 12.0), (28.0, 20.0), (32.0, 24.0), (12.0, 4.0) }));
            var (from, first) = (shapes[0].Steps[4].End, shapes[0].Steps[5].First); // two thirds of the way to the control point of the curve
            Assert.That(from.X + (first.X - from.X) * 1.5, Is.EqualTo(32).Within(1e-9), "T mirrors the control point (7, 8) at (9, 10)");
            Assert.That(from.Y + (first.Y - from.Y) * 1.5, Is.EqualTo(24).Within(1e-9));
            Assert.That(shapes[1].Fill, Is.EqualTo("#445566"));
            Assert.That(shapes[1].FillOpacity, Is.EqualTo(0.5));
            Assert.That(shapes[2].Stroke, Is.Null, "the group has ended");
            Assert.That(shapes[2].Steps[2].End, Is.EqualTo((4.0, 6.0)));
        }

        [Test]
        public void AQuarterTurnTurnsAroundItsPoint()
        {
            var shape = PictureShapes.Parse("<svg><g transform=\"rotate(90 10 10)\"><path d=\"M10 0L20 10\"/></g></svg>")[0];
            Assert.That(shape.Steps[0].End.X, Is.EqualTo(20).Within(1e-9));
            Assert.That(shape.Steps[0].End.Y, Is.EqualTo(10).Within(1e-9));
        }

        [Test]
        public void WhatItDoesNotReadIsAnError() =>
            Assert.Throws<FormatException>(() => PictureShapes.Parse("<svg><path d=\"M0 0A1 1 0 0 0 2 2\"/></svg>"));

        [Test]
        public void AnUnknownAttributeIsAnErrorToo() =>
            Assert.Throws<FormatException>(() => PictureShapes.Parse("<svg><path d=\"M0 0\" stroke-miterlimit=\"2\"/></svg>"));
    }
}
