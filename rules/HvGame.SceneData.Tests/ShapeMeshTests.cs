using HvGame.SceneData;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-416: the shape generator against the samples of the file, and what every shape of the table must keep.</summary>
    public class ShapeMeshTests
    {
        private static double Dot(Point3 a, Point3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        private static Point3 Minus(Point3 a, Point3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        private static Point3 Cross(Point3 a, Point3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        private static IEnumerable<string> Shapes() => Scene.Shapes.Keys;

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void TheSamplesOfTheFile(int index)
        {
            Assert.That(Scene.Samples, Has.Count.EqualTo(6));
            var sample = Scene.Samples[index];
            var mesh = ShapeMesh.Of(sample.Shape);
            Assert.That(mesh.Corners, Has.Count.EqualTo(sample.Points.Count));
            for (var i = 0; i < sample.Points.Count; i++)
            {
                AssertSame(sample.Points[i], mesh.Corners[i].At, $"corner {i}", 1.1e-5);
                AssertSame(sample.Normals[i], mesh.Corners[i].Normal, $"normal {i}", 1.1e-5);
            }
            Assert.That(mesh.Triangles, Is.EqualTo(sample.Triangles), "the same corners in the same order");
        }

        /// <summary>Unit normals, and each triangle clockwise seen from where its normals point.</summary>
        [TestCaseSource(nameof(Shapes))]
        public void EveryShapeShowsItsOutside(string name)
        {
            foreach (var (mesh, clockwise) in new[] { (ShapeMesh.Of(Scene.Shapes[name]), -1), (ShapeMesh.Of(Scene.Shapes[name]).InUnity(), 1) })
            {
                Assert.That(mesh.Triangles.Count, Is.GreaterThan(0).And.EqualTo(mesh.Triangles.Count / 3 * 3));
                Assert.That(mesh.Corners.All(c => Math.Abs(Dot(c.Normal, c.Normal) - 1) < 1e-9), "unit normals");
                var flat = 0;
                for (var i = 0; i < mesh.Triangles.Count; i += 3)
                {
                    var (a, b, c) = (mesh.Corners[mesh.Triangles[i]], mesh.Corners[mesh.Triangles[i + 1]], mesh.Corners[mesh.Triangles[i + 2]]);
                    var area = Cross(Minus(b.At, a.At), Minus(c.At, a.At));
                    if (Dot(area, area) < 1e-24)
                    {
                        flat++; // a box as thin as its two round edges has no face between them
                        continue;
                    }
                    // In Unity's left-handed axes the cross product of a clockwise triangle points to the viewer, here away.
                    var outside = Dot(area, a.Normal + b.Normal + c.Normal) * clockwise;
                    Assert.That(outside, Is.GreaterThan(0), $"triangle {i / 3}");
                }
                Assert.That(flat, Is.LessThan(mesh.Triangles.Count / 3), "not every triangle is without an area");
            }
        }

        /// <summary>One metre on a flat face is one metre on the texture, upright and not mirrored, seen from outside.</summary>
        [TestCase("box")]
        [TestCase("rounded_box")]
        [TestCase("panel")]
        [TestCase("plane")]
        public void TexturesAreLaidInMetres(string type)
        {
            var mesh = ShapeMesh.Of(Scene.Shapes.Values.First(s => s.Type == type));
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
            {
                var (a, b, c) = (mesh.Corners[mesh.Triangles[i]], mesh.Corners[mesh.Triangles[i + 1]], mesh.Corners[mesh.Triangles[i + 2]]);
                if (Dot(a.Normal, b.Normal) < 0.999 || Dot(a.Normal, c.Normal) < 0.999)
                {
                    continue; // the round edge is a little longer than its texture
                }
                double Metres(ShapeMesh.Corner p, ShapeMesh.Corner q) => Math.Sqrt(Math.Pow(p.U - q.U, 2) + Math.Pow(p.V - q.V, 2));
                var ab = Minus(b.At, a.At);
                var ac = Minus(c.At, a.At);
                Assert.That(Metres(a, b), Is.EqualTo(Math.Sqrt(Dot(ab, ab))).Within(0.01 * Metres(a, b)));
                Assert.That(Metres(a, c), Is.EqualTo(Math.Sqrt(Dot(ac, ac))).Within(0.01 * Metres(a, c)));
                var turning = (b.U - a.U) * (c.V - a.V) - (b.V - a.V) * (c.U - a.U);
                Assert.That(turning, Is.LessThan(0), "clockwise on the texture too: not mirrored");
                if (Math.Abs(a.Normal.Y) < 0.1 && Math.Abs(a.At.Y - b.At.Y) > 1e-3)
                {
                    Assert.That(Math.Sign(b.V - a.V), Is.EqualTo(Math.Sign(b.At.Y - a.At.Y)), "upright");
                }
            }
        }

        [Test]
        public void TheTextureRunsOnFromPieceToPiece()
        {
            var tile = ShapeMesh.OfBox(new Point3(1, 1, 1));
            var wall = new ShapeMesh();
            wall.Add(tile, new ScenePose(new Point3(-0.5, 0, 0)));
            wall.Add(tile, new ScenePose(new Point3(0.5, 0, 0)));
            var seam = wall.Corners.Where(c => Math.Abs(c.At.X) < 1e-9 && c.Normal.Z > 0.9).ToList();
            Assert.That(seam, Has.Count.EqualTo(4));
            foreach (var c in seam)
            {
                Assert.That((c.U, c.V), Is.EqualTo((c.At.X, c.At.Y)));
            }
        }

        /// <summary>A letter stands upright and reads from left to right, seen from the front of its sign, in both systems of axes.</summary>
        [Test]
        public void ALetterReadsFromTheFront()
        {
            var sign = new ShapeMesh();
            var uv = new[] { new Point2(0, 0), new Point2(1, 0), new Point2(1, 1), new Point2(0, 1) };
            sign.Letter(0, 0, 0.1, 0.2, 0.006, uv);
            foreach (var mesh in new[] { sign, sign.InUnity() })
            {
                Assert.That(mesh.Corners.Select(c => (c.At.X > 0.05, c.At.Y > 0.05)), Is.EqualTo(uv.Select(p => (p.A > 0.5, p.B > 0.5))));
            }
            Assert.That(sign.Corners[0].Normal.Z, Is.EqualTo(1));
            Assert.That(sign.InUnity().Corners[0].Normal.Z, Is.EqualTo(-1), "the front looks along -z in Unity");
        }

        /// <summary>
        /// The first line of a sign is above the second, "D" is left of "R" for a reader in front of it, and nothing leaves the board: also in
        /// the scene, where version 2 was a mirror image.
        /// </summary>
        [Test]
        public void ASignReadsFromLeftToRight()
        {
            var site = Scene.Site.Signs.First(s => s.Sign.Text == "DANGER\n24 kV");
            var uv = Enumerable.Repeat(new Point2(0, 0), 4).ToArray();
            Glyph Font(char c) => new(1, c == ' ' ? 1 : 39, 0, 46, 40, uv);
            var letters = SignText.Letters(site.Sign, 64, Font);
            Assert.That(letters.Corners, Has.Count.EqualTo(4 * "DANGER24kV".Length));
            Assert.That(letters.Corners[0].At.Y, Is.GreaterThan(letters.Corners[4 * 6].At.Y), "first line on top");
            Assert.That(letters.Corners.All(c => Math.Abs(c.At.X) < site.Sign.Size.A / 2 && Math.Abs(c.At.Y) < site.Sign.Size.B / 2));
            var world = new ShapeMesh();
            world.Add(letters, site.Pose);
            var unity = world.InUnity().Corners;
            var front = unity[0].Normal;
            // In front of the sign, facing it: the reader's right is up x view direction in left-handed axes.
            var view = new Point3(-front.X, 0, -front.Z);
            var right = new Point3(view.Z, 0, -view.X);
            Assert.That(Dot(Minus(unity[4 * 5].At, unity[0].At), right), Is.GreaterThan(0.01), "R is to the right of D");
            Assert.That(SignText.Letters(site.Sign, 64, c => c == 'D' ? null : Font(c)).Corners, Has.Count.EqualTo(4 * 9), "a letter the font lacks");
        }

        [Test]
        public void EveryTextFitsOnItsBoardWithAWideFont()
        {
            var signs = Scene.Site.Signs.Select(s => s.Sign).Concat(Scene.Stations.Values.SelectMany(s => s.Parts).Select(p => p.Sign).OfType<SceneSign>()).ToList();
            Assert.That(signs, Is.Not.Empty);
            foreach (var sign in signs)
            {
                var letters = SignText.Letters(sign, 64, _ => new Glyph(0, 60, 0, 46, 60, new Point2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) }));
                Assert.That(letters.Corners.Max(c => Math.Abs(c.At.X - sign.TextAt.X)), Is.LessThan(sign.Size.A / 2), sign.Text);
            }
        }

        /// <summary>Everything in the file is drawn: each piece once, in the site, a station or the props; and one mesh per look and mover.</summary>
        [Test]
        public void EveryPieceIsDrawnAndMeshesAreJoined()
        {
            var shapes = new ShapeBook(Scene);
            foreach (var kase in GamePool.Cases.Concat<HvGame.Rules.Case>(GamePool.Emergencies))
            {
                var station = StationScene.For(Scene, kase, Scene.Layout.Slots[0]);
                var drawings = SceneDrawing.Of(station);
                var source = station.Station;
                var pictures = source.Effects.SelectMany(e => e.Changes).Where(c => c.Special == SceneSpecial.Thermogram).Select(c => c.Part).ToHashSet();
                var pieces = source.Parts.Where(p => !pictures.Contains(p.Id)).Sum(p => p.Draw?.Count ?? 0) + source.Details.Count
                    + source.Cables.Pieces.Sum(c => c.Draw.Count) + source.Connections.Sum(c => c.Draw.Count) + source.Ladders.Sum(l => l.Draw.Count);
                Assert.That(drawings.Sum(d => d.Pieces), Is.EqualTo(pieces), kase.Id);
                Assert.That(drawings.Sum(d => d.Meshes(shapes).Count), Is.LessThan(110), $"{kase.Id}: meshes");
            }
            Assert.That(SceneDrawing.Of(Scene, new SiteScene(Scene)).Meshes(shapes).Count, Is.LessThan(25));
        }

        /// <summary>
        /// A drawn part is where its box is: what an effect moves, hides or colours follows. C02's blade turns, its padlock appears.
        /// </summary>
        [Test]
        public void EffectsMoveAndShowWhatTheyChange()
        {
            foreach (var kase in GamePool.Cases.Concat<HvGame.Rules.Case>(GamePool.Emergencies))
            {
                var station = StationScene.For(Scene, kase, Scene.Layout.Slots[1]);
                station.ShowEmergencySmoke(true);
                var drawings = SceneDrawing.Of(station);
                foreach (var effect in station.Station.Effects)
                {
                    var before = drawings.Select(d => (d.Shown, d.Look, d.Pose.ToString() + d.Pose.At + d.Pose.Turn.X + d.Pose.Turn.Y + d.Pose.Turn.Z)).ToList();
                    station.ApplyEffect(effect.Target);
                    var drawn = effect.Changes.Where(c => c.Special == null && c.Pose == null && c.Aim == null
                        && (c.Group != null || station.Part(c.Part!).Source.Draw != null)).ToList();
                    if (drawn.Count > 0)
                    {
                        Assert.That(drawings.Select(d => (d.Shown, d.Look, d.Pose.ToString() + d.Pose.At + d.Pose.Turn.X + d.Pose.Turn.Y + d.Pose.Turn.Z)),
                            Is.Not.EqualTo(before), $"{kase.Id} {effect.Target}");
                    }
                }
            }
        }

        [Test]
        public void TheTrenchOfTheExample()
        {
            var example = Scene.Cables.Example;
            var covers = TrenchCovers.For(Scene, example.Cases, example.Emergency);
            Assert.That(covers, Has.Count.EqualTo(example.Covers.Count));
            for (var i = 0; i < covers.Count; i++)
            {
                AssertStrip(example.Covers[i], covers[i].X0, covers[i].X1, covers[i].Z0, covers[i].Z1);
            }
            var joints = TrenchCovers.Joints(covers);
            Assert.That(joints, Has.Count.EqualTo(example.Joints.Count));
            for (var i = 0; i < joints.Count; i++)
            {
                AssertStrip(example.Joints[i], joints[i].X, joints[i].Z, joints[i].W, joints[i].D);
            }
        }

        private static void AssertStrip(GroundStrip want, double a, double b, double c, double d) => Assert.That(
            Same(new[] { want.X0, want.X1, want.Z0, want.Z1 }, new[] { a, b, c, d }, 1e-4), Is.True, $"({a}, {b}, {c}, {d})");
    }
}
