#nullable enable

using HvGame.Rules;
using HvGame.GodotTests;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>T-418: colours over the view, blinking, and the thermographic camera's picture.</summary>
    public class EffectTests
    {
        private const double Frame = 1 / 60.0;

        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        /// <summary>
        /// The brightness of the whole view as DesktopUi drives it, sampled at <paramref name="fps"/> and held between the frames:
        /// violations reported in every frame from <paramref name="first"/> on, the alarm lamp (0.15 of the view), heat and C11's
        /// fire, and an electrocution or burn at <paramref name="end"/>. The lamp's clock starts at 0.
        /// </summary>
        private static List<double> View(double first, double end, bool burn, bool reduced, int fps, bool fire, double storm = double.NaN, double volcano = double.NaN)
        {
            StormShow? show = null;
            if (!double.IsNaN(storm))
            {
                var times = TestRuns.Pool.Weather.Single(w => w.Storm != null).Storm!.Light;
                show = new StormShow(times, "distant");
                for (var left = StormLight.Stroke(times, "near", 0)!.Value.Flash - storm; left > 0; left -= 0.01)
                {
                    show.Tick(0.01, "near", reduced, false); // until its first lightning is that far away
                }
            }
            var (violation, blink, glow) = (new ViolationFlash(), new AlarmBlink(), new HeatGlow());
            var values = new List<double>();
            for (var i = 0; i / (double)fps < end + Death; i++)
            {
                var (t, dt) = (i / (double)fps, 1.0 / fps);
                var elapsed = t - end;
                var dying = elapsed >= 0;
                if (t >= first)
                {
                    violation.Trigger(reduced, dying);
                }
                var v = violation.Tick(dt, reduced, dying, blink.Settled);
                v += blink.Tick(t, violation.Level > 0, reduced, dying) ? 0.15 : 0;
                var heat = 0.0;
                if (fire)
                {
                    heat = glow.Tick(dt, !dying && i % 3 != 0, dying && burn ? elapsed : -1, reduced);
                    v += heat + 0.5 * FlameLook.Light(t, reduced) / 2.2;
                }
                if (dying && burn)
                {
                    v += 0.5 * HeatGlow.BurnLevel(elapsed) * Enumerable.Range(0, 8).Average(k => FlameLook.Sway(elapsed, k, reduced));
                }
                else if (dying)
                {
                    v += FlashSchedule.Opacity(elapsed, reduced) + 0.5 * ElectrocutionLook.ArcLevel(elapsed, reduced)
                        + 0.2 * ElectrocutionLook.BoltLevel(elapsed, reduced);
                }
                if (show != null)
                {
                    // As DesktopUi. The alarm lamp counts although the lightning also waits for it: the storm never comes with the emergency.
                    show.Tick(dt, "near", reduced, StormShow.Waits(violation.Level, heat, dying, false));
                    v += CloudShare * show.Light;
                }
                if (!double.IsNaN(volcano))
                {
                    v += VolcanoShare * (Volcano.Glow(volcano + t, reduced) + Volcano.Fountain(volcano + t, reduced));
                }
                while (values.Count <= (i + 1) / (FlashCount.Step * fps))
                {
                    values.Add(v);
                }
            }
            return values;
        }

        /// <summary>WCAG 2.3.1: at most three flashes in any second, all lights together, whenever each of them starts.</summary>
        [Test]
        public void AllLightsTogetherStayAtThreeFlashesASecond([Values(24, 30, 60, 144)] int fps, [Values] bool reduced,
            [Values] bool burn, [Values] bool fire)
        {
            for (var first = 0.5; first < 1.5; first += 0.04) // the lamp goes bright, then dark
            {
                for (var end = first + 0.2; end < first + 1.3; end += 0.04)
                {
                    var times = FlashCount.Transitions(View(first, end, burn, reduced, fps, fire));
                    Assert.That(FlashCount.MaxFlashesPerSecond(times), Is.InRange(1, 3), $"violations from {first:0.00} s, the end at {end:0.00} s");
                }
            }
        }

        /// <summary>The most a cloud brightens in a lightning, of the screen's full brightness (<c>StormTests</c> of the scene data measures it): below a flash.</summary>
        private const double CloudShare = 0.095;

        /// <summary>T-450: the same with the lightning in the clouds, which would begin <paramref name="lightning"/> seconds into the clip.</summary>
        [Test]
        public void TheStormAddsNoFourthFlash([Values(24, 60, 144)] int fps, [Values] bool reduced, [Values] bool burn,
            [Values(0.2, 0.45, 0.7, 1, 1.5)] double lightning)
        {
            for (var first = 0.5; first < 1.5; first += 0.1)
            {
                for (var end = first + 0.2; end < first + 1.3; end += 0.1)
                {
                    var times = FlashCount.Transitions(View(first, end, burn, reduced, fps, false, lightning));
                    Assert.That(FlashCount.MaxFlashesPerSecond(times), Is.InRange(1, 3), $"violations from {first:0.00} s, the end at {end:0.00} s");
                }
            }
        }

        /// <summary>The volcano's glow and fountain as a part of the view: far more than the distant mountain ever covers.</summary>
        private const double VolcanoShare = 0.25;

        /// <summary>T-457: the same while the volcano erupts, <paramref name="at"/> seconds after the start: its glow swells too slowly to count.</summary>
        [Test]
        public void TheEruptionAddsNoFourthFlash([Values(24, 60, 144)] int fps, [Values] bool reduced, [Values] bool burn, [Values(0, 3.5, 7, 9, 12)] double at)
        {
            for (var first = 0.5; first < 1.5; first += 0.1)
            {
                for (var end = first + 0.2; end < first + 1.3; end += 0.1)
                {
                    var times = FlashCount.Transitions(View(first, end, burn, reduced, fps, true, double.NaN, at));
                    Assert.That(FlashCount.MaxFlashesPerSecond(times), Is.InRange(1, 3), $"violations from {first:0.00} s, the end at {end:0.00} s");
                }
            }
        }

        /// <summary>The violation flash alone, reported in every frame: once a second, or once in three with Reduce flashing.</summary>
        [TestCase(false, 1)]
        [TestCase(true, 3)]
        public void ViolationsFlashAtMostOnceASecond(bool reduced, double interval)
        {
            var flash = new ViolationFlash();
            var values = new List<double> { 0 };
            for (var i = 0; i < 10 / FlashCount.Step; i++) // ten seconds
            {
                flash.Trigger(reduced, false);
                values.Add(flash.Tick(FlashCount.Step, reduced, false));
            }
            Assert.That(values, Is.All.InRange(0, (reduced ? ViolationFlash.ReducedPeak : ViolationFlash.Peak) + 1e-9));
            var times = FlashCount.Transitions(values);
            var rises = times.Where((_, i) => i % 2 == 0).ToList();
            Assert.That(rises, Has.Count.GreaterThan(2));
            Assert.That(rises.Zip(rises.Skip(1), (a, b) => b - a), Is.All.GreaterThan(interval - 0.01));
        }

        /// <summary>A violation reported once, at any moment of the lamp's blinking, shows its flash within a quarter of a second and a frame.</summary>
        [Test]
        public void NoViolationFlashIsLostOrLate([Values(24, 30, 60, 144)] int fps, [Values] bool reduced)
        {
            for (var first = 0; first < 2 * fps; first++) // two periods of the lamp
            {
                var (violation, blink) = (new ViolationFlash(), new AlarmBlink());
                var shown = -1;
                for (var i = 0; i < first + fps && shown < 0; i++)
                {
                    if (i == first)
                    {
                        violation.Trigger(reduced, false);
                    }
                    violation.Tick(1.0 / fps, reduced, false, blink.Settled);
                    blink.Tick(i / (double)fps, violation.Level > 0, reduced, false);
                    // "Reduce flashing" rises slowly from zero: its first visible frame is the one after the start.
                    shown = violation.Level > 0 ? i : -1;
                }
                Assert.That(shown, Is.GreaterThanOrEqualTo(first), $"a violation at {first / (double)fps:0.000} s never shows");
                Assert.That((shown - first) / (double)fps, Is.LessThanOrEqualTo(0.25 + 1.0 / fps), $"a violation at {first / (double)fps:0.000} s");
            }
        }

        [Test]
        public void AViolationDoesNotFlashOverAnElectrocution()
        {
            var flash = new ViolationFlash();
            flash.Trigger(false, true);
            Assert.That(flash.Tick(Frame, false, true), Is.Zero, "one reported during it");
            flash.Trigger(false, false);
            Assert.That(flash.Tick(Frame, false, false), Is.EqualTo(ViolationFlash.Peak));
            Assert.That(flash.Tick(Frame, false, true), Is.Zero, "one that is running");
            Assert.That(flash.Tick(Frame, false, false), Is.Zero, "and it does not come back");
            flash = new ViolationFlash();
            flash.Trigger(false, false);
            Assert.That(flash.Tick(Frame, false, false, false), Is.Zero, "waits for the lamp");
            Assert.That(flash.Tick(Frame, false, true, false), Is.Zero);
            Assert.That(flash.Tick(Frame, false, false), Is.Zero, "one that was waiting is dropped");
        }

        [Test]
        public void TheAlarmBlinksOnceASecondAndHoldsStillWhenAsked()
        {
            static List<bool> Run(bool hold, bool reduced, bool dying)
            {
                var blink = new AlarmBlink();
                return Enumerable.Range(0, 100).Select(i => blink.Tick(i / 25.0, hold && i > 0, reduced, dying)).ToList();
            }
            var seen = Run(false, false, false);
            Assert.That(seen.Zip(seen.Skip(1)).Count(p => p.First != p.Second), Is.InRange(6, 7), "four seconds");
            Assert.That(Run(true, false, false).Distinct().Count(), Is.EqualTo(1), "a violation flash shows");
            Assert.That(Run(false, true, false), Is.All.True);
            Assert.That(Run(false, false, true), Is.All.True);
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
            var differences = ViewfinderModel.Differences(ViewfinderModel.Of(game, Array.Empty<ThermalSource>(), Straight)!);
            Assert.That(differences.Select(l => l.Text), Has.Member("No joint in view").And.None.Contains("°C"));
        }

        /// <summary>T-445: the picture of the whole site names no temperature, and the joints lie in it with the colours of their own scale.</summary>
        [Test]
        public void ThePictureOfTheSiteNamesNoTemperatureAndHoldsTheJoints()
        {
            var none = Thermal.ViewfinderViewFor(new List<ViewfinderSpot>(), 20, false);
            foreach (var veiled in new[] { false, true })
            {
                var lines = ViewfinderModel.SiteLines(none, veiled).Select(l => l.Text).ToList();
                Assert.That(lines, Does.Contain("Shows heat, not voltage"));
                Assert.That(lines.Contains("Heavy rain: no clear picture"), Is.EqualTo(veiled));
                Assert.That(string.Join(" ", lines).Any(char.IsDigit), Is.False);
            }
            Assert.That((ViewfinderModel.OwnScale(none), ViewfinderModel.ShowsJoint(none)), Is.EqualTo((((double, double)?)null, false)));
            var joint = Thermal.ViewfinderViewFor(new List<ViewfinderSpot> { new ViewfinderSpot("L2", 0.5, 0.5, 0.05, 95) }, 20, false);
            Assert.That(ViewfinderModel.OwnScale(joint), Is.EqualTo((joint.MinC - 20, joint.MaxC - 20)));
            var (w, h) = ViewfinderModel.Cells;
            var (over, map) = (ViewfinderModel.Joints(joint), ViewfinderModel.HeatMap(joint));
            var middle = h / 2 * w + w / 2;
            Assert.That(over[middle * 4 + 3], Is.EqualTo(255));
            Assert.That(over.Skip(middle * 4).Take(3), Is.EqualTo(map.Skip(middle * 3).Take(3)), "the reading's colour is the old one");
            Assert.That(over[3], Is.Zero, "the corner shows the site");
            var (overAgain, mapAgain) = (Enumerable.Repeat((byte)7, over.Length).ToArray(), Enumerable.Repeat((byte)7, map.Length).ToArray());
            Assert.That(ViewfinderModel.Joints(joint, overAgain), Is.SameAs(overAgain).And.EqualTo(over), "nothing of the frame before stays");
            Assert.That(ViewfinderModel.HeatMap(joint, mapAgain), Is.SameAs(mapAgain).And.EqualTo(map));
            var before = GC.GetAllocatedBytesForCurrentThread();
            ViewfinderModel.Joints(joint, overAgain);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(1000), "no garbage in every frame");
            // A camera with this field of view sees just the image that the joints are projected into.
            var fov = ViewfinderModel.HeatFovDeg(70, 16.0 / 9) * Math.PI / 360;
            Assert.That(ViewfinderModel.Project((0, 1.65 + Math.Tan(fov) * 5, 5), Straight)!.Value.V, Is.Zero.Within(1e-9));
            Assert.That(ViewfinderModel.Project((Math.Tan(fov) * Thermal.ViewfinderAspect * 5, 1.65, 5), Straight)!.Value.U, Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void InHeatAndSnowTheViewfinderGivesOnlyTheDifference()
        {
            var game = TestRuns.Plain();
            game.Held = ViewfinderModel.Tool;
            var lines = ViewfinderModel.Differences(ViewfinderModel.Of(game, Joints(), Straight)!);
            Assert.That(lines.Select(l => l.Text), Has.Member("Hottest: L2").And.Member("L2: at least 66 K hotter than L1 and L3").And.None.Contains("°C"));
            Assert.That(lines.Single(l => l.Row).Text, Does.Contain("66 K"));
        }
    }
}
