using HvGame.SceneData;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-414: the places of the scene in Unity, against the file's worked example and its sample shapes.</summary>
    public class SceneAxesTests
    {
        private static Point3 Minus(Point3 a, Point3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        /// <summary>The same formula as in a right-handed system; in Unity it is the left-handed cross product.</summary>
        private static Point3 Cross(Point3 a, Point3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        private static double Dot(Point3 a, Point3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        [Test]
        public void TheWorkedExampleOfTheFile()
        {
            AxesFrame here = Scene.Axes.Example.Here, unity = Scene.Axes.Example.Unity;
            AssertSame(here.World, new ScenePose(here.At, here.Turn).Point(here.Local), "here");
            AssertSame(unity.At, SceneAxes.Point(here.At), "at");
            AssertSame(unity.Turn, SceneAxes.Turn(here.Turn), "turn");
            AssertSame(unity.Local, SceneAxes.Point(here.Local), "local");
            AssertSame(unity.World, SceneAxes.Point(here.World), "world");
            AssertSame(unity.World, new ScenePose(unity.At, unity.Turn).Point(unity.Local), "placed in Unity");
            AssertSame(unity.Turn, Turn.AboutUp(SceneAxes.YawDegrees(Scene.Layout.Slots[3].FacingDeg)), "the angle about up");
        }

        [Test]
        public void ParentsAndChildrenKeepTheirOrder()
        {
            var random = new Random(1);
            double Next() => random.NextDouble() * 2 - 1;
            ScenePose Any()
            {
                double x = Next(), y = Next(), z = Next(), w = Next(), n = Math.Sqrt(x * x + y * y + z * z + w * w);
                return new ScenePose(new Point3(Next(), Next(), Next()), new Turn(x / n, y / n, z / n, w / n));
            }
            for (var i = 0; i < 50; i++)
            {
                ScenePose parent = Any(), child = Any();
                var p = Any().At;
                AssertSame(parent.Point(child.Point(p)), parent.Of(child).Point(p), "composed", 1e-12);
                AssertSame(SceneAxes.Point(parent.Of(child).Point(p)), SceneAxes.Pose(parent).Of(SceneAxes.Pose(child)).Point(SceneAxes.Point(p)), "in Unity", 1e-12);
                AssertSame(p, SceneAxes.Point(SceneAxes.Point(p)), "and back", 0);
                AssertSame(parent.Turn, SceneAxes.Turn(SceneAxes.Turn(parent.Turn)), "and back", 1e-12);
            }
        }

        /// <summary>
        /// Unity draws the side from which a triangle is clockwise: there (b - a) x (c - a), in Unity's left-handed axes, points at
        /// the viewer. With the file's order it points out of every sample shape, along its normals.
        /// </summary>
        [Test]
        public void TheSamplesTrianglesFaceOutwardsInUnity()
        {
            Assert.That(Scene.Samples, Has.Count.EqualTo(6));
            foreach (var sample in Scene.Samples)
            {
                var points = sample.Points.Select(SceneAxes.Point).ToList();
                var normals = sample.Normals.Select(SceneAxes.Point).ToList();
                var drawn = 0;
                for (var i = 0; i < sample.Triangles.Count; i += 3)
                {
                    int a = sample.Triangles[i], b = sample.Triangles[i + 1], c = sample.Triangles[i + 2];
                    var face = Cross(Minus(points[b], points[a]), Minus(points[c], points[a]));
                    if (Math.Sqrt(Dot(face, face)) > 1e-7)
                    {
                        Assert.That(Dot(face, normals[a] + normals[b] + normals[c]), Is.GreaterThan(0), $"{sample.Shape.Type} triangle {i / 3}");
                        drawn++;
                    }
                }
                Assert.That(drawn, Is.GreaterThan(0));
            }
        }
    }
}
