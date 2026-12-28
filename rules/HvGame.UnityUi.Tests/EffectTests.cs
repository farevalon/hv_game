#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>T-418: colours over the view, blinking, and the thermographic camera's picture.</summary>
    public class EffectTests
    {
        private const double Frame = 1 / 60.0;

        /// <summary>WCAG 2.3.1: at most three flashes a second; here at most one, or one in three seconds with Reduce flashing.</summary>
        [TestCase(false, 10)]
        [TestCase(true, 4)]
        public void ViolationsFlashAtMostOnceASecond(bool reduced, int most)
        {
            var flash = new ViolationFlash();
            var (flashes, before) = (0, 0.0);
            for (var i = 0; i < 600; i++) // ten seconds with a violation in every frame
            {
                flash.Trigger(reduced, false);
                var now = flash.Tick(Frame, reduced, false);
                Assert.That(now, Is.InRange(0, reduced ? ViolationFlash.ReducedPeak + 1e-9 : ViolationFlash.Peak));
                flashes += now > 0 && before == 0 ? 1 : 0;
                before = now;
            }
            Assert.That(flashes, Is.InRange(1, most));
        }

        [Test]
        public void AViolationDoesNotFlashOverAnElectrocution()
        {
            var flash = new ViolationFlash();
            flash.Trigger(false, true);
            Assert.That(flash.Tick(Frame, false, true), Is.Zero);
        }

        [Test]
        public void TheAlarmBlinksOnceASecondOrGlowsSteadily()
        {
            var seen = Enumerable.Range(0, 100).Select(i => AlarmBlink.On(i / 25.0, false, false)).ToList();
            Assert.That(seen.Zip(seen.Skip(1)).Count(p => p.First != p.Second), Is.EqualTo(7), "four seconds");
            Assert.That(Enumerable.Range(0, 100).All(i => AlarmBlink.On(i / 25.0, true, false)));
        }

        [Test]
        public void TheHeatGlowRisesAndGoesWithoutJumps()
        {
            var glow = new HeatGlow();
            var before = 0.0;
            for (var i = 0; i < 180; i++)
            {
                var now = glow.Tick(Frame, i < 90, -1, false);
                Assert.That(Math.Abs(now - before), Is.LessThan(0.05));
                before = now;
                if (i == 89)
                {
                    Assert.That(now, Is.EqualTo(HeatGlow.Heat).Within(1e-9));
                }
            }
            Assert.That(before, Is.Zero);
        }

        // A camera at (0.5, 1.65, 4), pitch 0.35 and yaw 0.1; the values are three.js' PerspectiveCamera(70, 16 / 9).
        private static readonly ViewfinderCamera Tilted = new ViewfinderCamera((0.5, 1.65, 4), (0.995004165, 0, -0.099833417),
            (0.03423266, 0.939372713, 0.341184747), (-0.093780787, 0.342897807, -0.934679762), 70, 16.0 / 9);

        [TestCase(-0.7, 0.3607480065, 0.4633591441, 4.1028770393)]
        [TestCase(0.7, 0.5963198622, 0.4528607651, 3.9285620779)]
        public void TheProjectionEqualsThreeJs(double x, double u, double v, double distance)
        {
            var at = ViewfinderModel.Project((x, 3.21, 0.4), Tilted)!.Value;
            Assert.That(at.U, Is.EqualTo(u).Within(1e-6));
            Assert.That(at.V, Is.EqualTo(v).Within(1e-6));
            Assert.That(at.Distance, Is.EqualTo(distance).Within(1e-6));
            Assert.That(ViewfinderModel.Project((0.5, 1.65, 8), Tilted), Is.Null, "behind");
        }

        // C12's joints as the scene has them, in Unity's axes: a left-handed camera looking along +z, right is +x.
        private static ThermalSource[] Joints(bool saved = false) => new[]
        {
            new ThermalSource(20, new[]
            {
                new ThermalJoint("L1", 28, (-0.7, 1.65, 3)), new ThermalJoint("L2", 95, (0, 1.65, 3)), new ThermalJoint("L3", 29, (0.7, 1.65, 3)),
            }, saved),
        };

        private static readonly ViewfinderCamera Straight = new ViewfinderCamera((0, 1.65, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1), 70, 16.0 / 9);

        [Test]
        public void TheViewfinderNeedsTheCameraInHandAndShowsTheHotJointInTheMiddle()
        {
            var game = TestRuns.Plain();
            Assert.That(ViewfinderModel.Of(game, Joints(), Straight), Is.Null, "no camera in hand");
            game.Held = ViewfinderModel.Tool;
            var view = ViewfinderModel.Of(game, Joints(), Straight)!;
            Assert.That(view.Spots.Select(s => (s.Label, s.C)), Is.EqualTo(new[] { ("L1", 28.0), ("L2", 95.0), ("L3", 29.0) }));
            Assert.That(view.Spots[1].U, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(view.Spots[0].U, Is.LessThan(0.5), "L1 is on the left");
            var (w, h) = ViewfinderModel.Cells;
            var map = ViewfinderModel.HeatMap(view);
            Assert.That(map, Has.Length.EqualTo(w * h * 3));
            var middle = (h / 2 * w + w / 2) * 3;
            Assert.That(map[middle] + map[middle + 1] + map[middle + 2], Is.GreaterThan(map[0] + map[1] + map[2] + 200));
            Assert.That(ViewfinderModel.Lines(view).Select(l => l.Text), Is.EqualTo(
                Thermal.ViewfinderTexts(view, ViewfinderModel.Width, ViewfinderModel.Height).Select(t => t.Text)));
            Assert.That(ViewfinderModel.Lines(ViewfinderModel.Of(game, Joints(true), Straight)!).Any(l => l.Text.Contains("Reading saved")));
        }

        [Test]
        public void AwayFromTheEquipmentItShowsTheBackground()
        {
            var game = TestRuns.Plain();
            game.Held = ViewfinderModel.Tool;
            var lines = ViewfinderModel.Lines(ViewfinderModel.Of(game, Array.Empty<ThermalSource>(), Straight)!);
            Assert.That(lines[0].Text, Is.EqualTo("Background 20 °C"));
        }
    }
}
