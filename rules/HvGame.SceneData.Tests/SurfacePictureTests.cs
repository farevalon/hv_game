#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.SceneData.Tests
{
    /// <summary>The pictures the desktop paints for its surfaces (T-421), against version 3's.</summary>
    public class SurfacePictureTests
    {
        // Unity's row 0 is the bottom of a picture, Godot's the top.
        private static byte[] Flipped(byte[] rows, int width) =>
            Enumerable.Range(0, rows.Length / width).Reverse().SelectMany(y => rows.Skip(y * width).Take(width)).ToArray();

        [Test]
        public void TheFenceHasGodotsWires()
        {
            var wires = SurfacePictures.Wires();
            Assert.That(wires, Is.EqualTo(Flipped(WireMesh.Paint(), WireMesh.Size)));
            var small = wires;
            for (var size = SurfacePictures.WireSize; size > 8; size /= 2)
            {
                small = SurfacePictures.Half(small, size);
            }
            // Far away an even veil, denser than the wires' true share of the picture.
            Assert.That(small.Average(b => b / 255.0), Is.EqualTo(SurfacePictures.WireCover).Within(0.02));
            Assert.That(small.Average(b => SurfacePictures.Boosted(b, 6) / 255.0), Is.InRange(0.3, 0.5));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ConductorsHaveGodotsRelief(bool stranded)
        {
            Assert.That(SurfacePictures.Relief(stranded), Is.EqualTo(Flipped(MetalRelief.Paint(stranded), 3 * MetalRelief.Size)));
            Assert.That((SurfacePictures.StrandsAroundM, SurfacePictures.StrandsAlongM, SurfacePictures.BrushedM),
                Is.EqualTo((MetalRelief.StrandsAroundM, MetalRelief.StrandsAlongM, MetalRelief.BrushedM)));
        }

        [Test]
        public void ASurfaceChangesFromPlaceToPlaceAsInGodotAndGetsAsDark([Values] SceneSurface surface)
        {
            var godot = Enum.Parse<Surface>(surface.ToString());
            Assert.That(SurfacePictures.Range(surface) > 0, Is.EqualTo(Weathering.Has(godot)));
            if (!Weathering.Has(godot))
            {
                return;
            }
            var ours = SurfacePictures.Patches(surface).Select(b => 2 * b / 255.0).ToArray();
            // High above the ground there is no dirt. The renderer of version 3 takes the colours of the corners for sRGB (T-475).
            var theirs = (from x in Enumerable.Range(0, 120) from z in Enumerable.Range(0, 120)
                select PictureModel.Linear(Weathering.Shade(godot, new System.Numerics.Vector3(x * 0.71f, 40, z * 0.71f)).X) / Weathering.Mean(godot)).ToArray();
            Assert.That(SurfacePictures.Mean(surface), Is.EqualTo(Weathering.Mean(godot)));
            Assert.That(ours.Average(), Is.EqualTo(theirs.Average()).Within(0.02));
            Assert.That(ours.Average(), Is.EqualTo(SurfacePictures.Worn(surface)).Within(0.01));
            Assert.That(Spread(ours), Is.EqualTo(Spread(theirs)).Within(0.05).And.GreaterThan(0));
            var side = SurfacePictures.PatchSize;
            var seam = Enumerable.Range(0, side).Max(y => Math.Abs(ours[y * side] - ours[y * side + side - 1]));
            Assert.That(seam, Is.LessThan(0.04), "no seam");
        }

        private static double Spread(double[] values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted[(int)(0.95 * sorted.Length)] - sorted[(int)(0.05 * sorted.Length)];
        }

        [Test]
        public void DirtIsDarkestOnTheGroundAndClearAtTheTop([Values(SceneSurface.PaintedSteel, SceneSurface.Weathered, SceneSurface.Steel)] SceneSurface surface)
        {
            var strength = SurfacePictures.DirtOn(surface);
            var dirt = SurfacePictures.Dirt(strength);
            double Row(int y) => dirt.Skip(y * SurfacePictures.DirtWidth).Take(SurfacePictures.DirtWidth).Average(b => b / 255.0);
            Assert.That(Row(0), Is.EqualTo(ToneMap.Shadow(1.13 * strength)).Within(0.3 * strength));
            Assert.That(Row(0), Is.GreaterThan(Row(20)));
            Assert.That(Row(SurfacePictures.DirtHeight - 1), Is.Zero);
        }

        [Test]
        public void TheFootOfAnUprightBoxIsCoveredAndItsTopIsNot()
        {
            var mesh = new ShapeMesh();
            mesh.Add(ShapeMesh.OfBox(new Point3(1, 2, 0.5)), new ScenePose(new Point3(3, 1, 4)));
            mesh.Add(ShapeMesh.OfBox(new Point3(1, 0.1, 1)), new ScenePose(new Point3(0, 1.5, 0))); // hangs above the dirt
            var skin = mesh.Foot(0.8, 0.002);
            Assert.That(skin.Corners.Select(c => (c.At.Y, c.V)).Distinct(), Is.EquivalentTo(new[] { (0.0, 0.0), (0.8, 1.0) }).Using<(double, double)>(
                (a, b) => Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) < 1e-9));
            var area = 0.0;
            for (var t = 0; t < skin.Triangles.Count; t += 3)
            {
                var (a, b, c) = (skin.Corners[skin.Triangles[t]], skin.Corners[skin.Triangles[t + 1]], skin.Corners[skin.Triangles[t + 2]]);
                System.Numerics.Vector3 V(Point3 p) => new((float)p.X, (float)p.Y, (float)p.Z);
                var cross = System.Numerics.Vector3.Cross(V(b.At) - V(a.At), V(c.At) - V(a.At));
                Assert.That(System.Numerics.Vector3.Dot(cross, V(a.Normal)), Is.LessThan(0), "clockwise from outside");
                area += cross.Length() / 2;
            }
            Assert.That(area, Is.EqualTo(3 * 0.8).Within(1e-4), "four sides, 0.8 m high");
            Assert.That(skin.Corners.Max(c => c.At.X), Is.EqualTo(3.502).Within(1e-9));
        }
    }
}
