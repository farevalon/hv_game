#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests.Ui
{
    /// <summary>
    /// T-297: C12's live viewfinder. The projection equals three.js' camera (values recorded from main.js's formula with
    /// a PerspectiveCamera), the view comes from the rules' twins, and the scan stores the reading.
    /// </summary>
    public class ViewfinderModelTests
    {
        /// <summary>A PerspectiveCamera(70, 16 / 9) at (0.5, 1.65, 4), Euler YXZ pitch 0.35 and yaw 0.1.</summary>
        private static readonly ViewfinderCamera Camera = new((0.5, 1.65, 4), (0.995004165, 0, -0.099833417),
            (0.03423266, 0.939372713, 0.341184747), (-0.093780787, 0.342897807, -0.934679762), 70, 16.0 / 9);

        private static RunPlan RunOfC12()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            return RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C12") }, null, 1);
        }

        [TestCase(-0.7, 0.3607480065, 0.4633591441, 4.1028770393)]
        [TestCase(0, 0.4765747477, 0.4581972667, 3.9551991100)]
        [TestCase(0.7, 0.5963198622, 0.4528607651, 3.9285620779)]
        public void TheProjectionEqualsThreeJs(double x, double u, double v, double distance)
        {
            var at = ViewfinderModel.Project((x, 3.21, 0.4), Camera)!.Value;
            Assert.That(at.U, Is.EqualTo(u).Within(1e-6));
            Assert.That(at.V, Is.EqualTo(v).Within(1e-6));
            Assert.That(at.Distance, Is.EqualTo(distance).Within(1e-6));
        }

        [Test]
        public void PointsBehindTheCameraOrOffTheImageAreNotSeen()
        {
            Assert.That(ViewfinderModel.Project((0.5, 1.65, 8), Camera), Is.Null, "behind");
            Assert.That(ViewfinderModel.Project((9, 3.21, 0.4), Camera), Is.Null, "far to the side");
        }

        [Test]
        public void TheViewfinderShowsTheThreePhasesOnlyWithTheCameraInHandAndThenTheSavedReading()
        {
            var run = RunOfC12();
            var station = run.RouteStations[0]!;
            Assert.That(ViewfinderModel.Of(run.Game, run.RouteStations, Camera), Is.Null, "no camera in hand");
            run.Game.Held = ViewfinderModel.Tool;

            var l2 = station.Thermal!.Spots.Single(s => s.Label == "L2").At;
            var (ax, az) = station.Approach;
            var d = (X: l2.X - ax, Y: l2.Y - 1.65, Z: l2.Z - az);
            var length = Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z);
            var flat = Math.Sqrt(d.X * d.X + d.Z * d.Z);
            (double X, double Y, double Z) f = (d.X / length, d.Y / length, d.Z / length);
            (double X, double Y, double Z) r = (-d.Z / flat, 0, d.X / flat);
            var up = (-r.Z * f.Y, r.Z * f.X - r.X * f.Z, r.X * f.Y); // right x forward
            var camera = new ViewfinderCamera((ax, 1.65, az), r, up, f, 70, 16.0 / 9);
            var view = ViewfinderModel.Of(run.Game, run.RouteStations, camera)!;
            Assert.That(view.Spots.Select(s => (s.Label, s.C)), Is.EqualTo(new[] { ("L1", 28.0), ("L2", 95.0), ("L3", 29.0) }));
            Assert.That(view.Spots[1].U, Is.EqualTo(0.5).Within(1e-9), "the crosshair is the spot meter");
            Assert.That(view.Spots[1].V, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(view.AmbientC, Is.EqualTo(20));
            Assert.That(view.Saved, Is.False);

            // The heat map is hottest in the middle.
            var (w, h) = ViewfinderModel.Cells;
            var map = ViewfinderModel.HeatMap(view);
            Assert.That(map, Has.Length.EqualTo(w * h * 3));
            var middle = (h / 2 * w + w / 2) * 3;
            Assert.That(map[middle] + map[middle + 1] + map[middle + 2], Is.GreaterThan(map[0] + map[1] + map[2] + 200));

            var lines = ViewfinderModel.Lines(view);
            Assert.That(lines.Select(l => l.Text), Is.EqualTo(
                Thermal.ViewfinderTexts(view, ViewfinderModel.Width, ViewfinderModel.Height).Select(t => t.Text)));
            Assert.That(lines.Single(l => l.Text.StartsWith("Max 95.0")).Px, Is.EqualTo(20));
            Assert.That(lines.Single(l => l.Text.StartsWith("ΔT 66.0")).Px, Is.EqualTo(17));

            // Extreme heat and snow (T-434): the same picture without a temperature.
            var differences = ViewfinderModel.Differences(view).Select(l => l.Text).ToList();
            Assert.That(differences, Does.Contain("Hottest: L2").And.Contain("L2: at least 66 K hotter than L1 and L3"));
            Assert.That(differences, Has.None.Contain("°C").And.None.Contain("Background"));
            Assert.That(differences.Where(t => t.Any(char.IsDigit) && t.Length > 2), Has.Exactly(2).Items, "no other number");
            Assert.That(lines.Count(l => l.Centred), Is.EqualTo(6), "three tags and three readouts");
            Assert.That(lines[^1], Is.EqualTo(new ViewfinderLine("°C", lines[^1].X, lines[^1].Y, 14, false, "text")));

            station.ApplyEffect("hot_joint");
            view = ViewfinderModel.Of(run.Game, run.RouteStations, camera)!;
            Assert.That(view.Saved, Is.True);
            lines = ViewfinderModel.Lines(view);
            Assert.That(lines.Single(l => l.Text.Contains("Reading saved")).Token, Is.EqualTo("accent-current"));
            Assert.That(lines.Single(l => l.Text == view.Hint).Px, Is.EqualTo(15));
        }

        [Test]
        public void AwayFromTheEquipmentTheViewfinderShowsTheBackground()
        {
            var run = RunOfC12();
            run.Game.Held = ViewfinderModel.Tool;
            var up = new ViewfinderCamera((50, 1.65, 50), (1, 0, 0), (0, 1, 0), (0, 0, 1), 70, 16.0 / 9);
            var view = ViewfinderModel.Of(run.Game, run.RouteStations, up)!;
            Assert.That(view.Spots, Is.Empty);
            var lines = ViewfinderModel.Lines(view);
            Assert.That(lines[0].Text, Is.EqualTo("Background 20 °C"));
            Assert.That(lines[0].Px, Is.EqualTo(20));
            Assert.That(lines[1].Text, Is.EqualTo("Point the camera at the equipment."));
        }
    }
}
