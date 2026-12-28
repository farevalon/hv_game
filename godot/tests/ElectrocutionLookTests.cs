#nullable enable

using System.Numerics;
using System.Text.RegularExpressions;
using HvGame.Player;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;
using static HvGame.GodotTests.FlashCount;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-372: the electrocution in the scene, the violation flash and the alarm blink. The tests count the flashes of
    /// everything together: at most 3 in any second, and one steady fade with "Reduce flashing" (WCAG 2.3.1). They
    /// protect photosensitive players; never relax them.
    /// </summary>
    public class ElectrocutionLookTests
    {
        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        /// <summary>
        /// The brightness of the whole view, sampled at <paramref name="fps"/> and held between the frames, while an
        /// electrocution starts at <paramref name="strike"/> and violations are reported every frame.
        /// </summary>
        private static List<double> View(double strike, bool reduced, int fps, double seconds, bool alarms, double scene = 1)
        {
            var violation = new ViolationFlash();
            var overlay = new ElectrocutionOverlay { Reduced = reduced };
            var values = new List<double> { 0 };
            for (var i = 0; i / (double)fps < seconds; i++)
            {
                var t = i / (double)fps;
                var elapsed = t - strike;
                var dying = elapsed >= 0 && elapsed < Death;
                violation.Trigger(reduced, dying); // the worst case: the rules report one in every frame
                var red = violation.Tick(1.0 / fps, reduced, dying);
                var frame = overlay.Tick(1.0 / fps, dying, dying ? Death - elapsed : 0, false);
                var arc = dying ? ElectrocutionLook.ArcLevel(elapsed, reduced) : 0;
                var glow = dying ? ElectrocutionLook.Body(elapsed, 0, reduced).Glow : 0;
                var lamp = alarms && AlarmBlink.On(t, reduced, dying) ? 0.15 : 0;
                var v = red + scene * (frame.Flash * frame.FlashAlpha + 0.5 * arc + 0.2 * glow) + lamp;
                while (values.Count <= (i + 1) * 1000.0 / fps)
                {
                    values.Add(v);
                }
            }
            return values;
        }

        [Test]
        public void EverythingTogetherStaysAtThreeFlashesASecond([Values(24, 30, 60, 144)] int fps, [Values] bool alarms)
        {
            for (var strike = 0.0; strike < 2; strike += 0.05) // whatever the violation flash and the lamp just did
            {
                var times = Transitions(View(strike, false, fps, strike + Death, alarms));
                Assert.That(MaxFlashesPerSecond(times), Is.InRange(2, 3), $"strike at {strike:0.00} s");
            }
        }

        [Test]
        public void ReduceFlashingIsOneSteadyFade([Values(24, 30, 60, 144)] int fps)
        {
            var arc = new List<double> { 0 };
            for (var t = 0.0; t < Death; t += Step)
            {
                arc.Add(ElectrocutionLook.ArcLevel(Math.Floor(t * fps) / fps, true));
            }
            Assert.That(Transitions(arc), Has.Count.EqualTo(2), "the arc and its light rise and fall once");
            Assert.That(arc.Max(), Is.LessThan(0.6));
            for (var strike = 0.0; strike < 4; strike += 0.1)
            {
                var times = Transitions(View(strike, true, fps, strike + Death, true));
                Assert.That(MaxFlashesPerSecond(times), Is.LessThanOrEqualTo(2), $"strike at {strike:0.0} s: a faint red one before it at most");
            }
        }

        [Test]
        public void TheArcPulsesWithTheFullViewFlash()
        {
            for (var t = 0.0; t < Death; t += Step)
            {
                var flash = FlashSchedule.Opacity(t);
                var arc = ElectrocutionLook.ArcLevel(t, false);
                Assert.That(arc, Is.LessThanOrEqualTo(flash + 1e-12), $"{t}: never brighter while the view is dark");
                Assert.That(ElectrocutionLook.Body(t, 1, false).Glow, Is.EqualTo(arc), "the body glows with the arc");
            }
            var shapes = Enumerable.Range(0, 600).Select(i => FlashSchedule.BoltShape(i * Step)).Distinct();
            Assert.That(shapes, Is.EqualTo(new[] { 0, 1 }), "a new shape once per pulse");
            Assert.That(FlashSchedule.BoltShape(0.5, true), Is.EqualTo(0));
        }

        [Test]
        public void AViolationFlashIsShortRareAndEndsWithAnElectrocution()
        {
            var flash = new ViolationFlash();
            flash.Trigger(false, true);
            Assert.That(flash.Tick(0.01, false, true), Is.EqualTo(0), "none while dying");
            flash.Trigger(false, false);
            Assert.That(flash.Tick(0.1, false, false), Is.EqualTo(ViolationFlash.Peak));
            Assert.That(flash.Tick(0.1, false, true), Is.EqualTo(0), "the strobe takes over");
            Assert.That(flash.Tick(0.1, false, false), Is.EqualTo(0), "and the old flash does not come back");

            var values = new List<double> { 0 };
            var starts = 0;
            flash = new ViolationFlash();
            for (var i = 0; i < 10_000; i++)
            {
                flash.Trigger(false, false);
                values.Add(flash.Tick(Step, false, false));
                starts += values[^1] > values[^2] + 0.1 ? 1 : 0;
            }
            Assert.That(starts, Is.EqualTo(10), "one a second at most");
            var js = File.ReadAllText(Path.Combine(RepoData.Root, "web", "js", "hud.js"));
            var m = Regex.Match(js, "PALETTE\\[\"([a-z-]+)\"\\], ([0-9.]+)\\), ([0-9.]+)\\);\n  \\}");
            Assert.That((m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value), Is.EqualTo((ViolationFlash.Token, "0.45", "0.6")), "hud.js alarm()");
        }

        [Test]
        public void TheAlarmBlinksOnceASecondAndHoldsStillWhenAsked()
        {
            var on = Enumerable.Range(0, 5000).Select(i => AlarmBlink.On(i * Step, false, false) ? 1.0 : 0).ToList();
            Assert.That(MaxFlashesPerSecond(Transitions(on)), Is.EqualTo(1));
            Assert.That(Enumerable.Range(0, 5000).All(i => AlarmBlink.On(i * Step, true, false) && AlarmBlink.On(i * Step, false, true)), Is.True);
        }

        [Test]
        public void TheBoltsJoinThePartAndTheChest()
        {
            var (from, to) = (new Vector3(1, 3, -2), new Vector3(2, 1.25f, 0));
            for (var bolt = 0; bolt < ElectrocutionLook.Bolts; bolt++)
            {
                var a = ElectrocutionLook.Bolt(from, to, bolt, 0);
                Assert.That((a[0], a[^1], a.Length), Is.EqualTo((from, to, ElectrocutionLook.Segments + 1)));
                Assert.That(ElectrocutionLook.Bolt(from, to, bolt, 0), Is.EqualTo(a), "a shape stays while it is shown");
                Assert.That(ElectrocutionLook.Bolt(from, to, bolt, 1), Is.Not.EqualTo(a));
                for (var i = 0; i < a.Length; i++)
                {
                    Assert.That(Vector3.Distance(a[i], Vector3.Lerp(from, to, i / (float)ElectrocutionLook.Segments)),
                        Is.LessThan(0.14f * Vector3.Distance(from, to)));
                }
            }
        }

        [Test]
        public void TheBodyIsThrownAwayFromThePartAndTheCameraFollows()
        {
            var start = ElectrocutionLook.Body(0.3, 0, false);
            Assert.That((start.Collapse, Math.Abs(start.Offset.Z) < 0.05), Is.EqualTo((0.0, true)));
            var end = ElectrocutionLook.Body(2, 0, false); // the part is straight ahead (-z)
            Assert.That(end.Collapse, Is.EqualTo(1));
            Assert.That(end.Offset.Z, Is.EqualTo(ElectrocutionLook.ThrownBackM).Within(1e-9));
            Assert.That(end.Offset.Y, Is.EqualTo(0).Within(1e-9), "on the ground");
            Assert.That(ElectrocutionLook.Camera(0, false, false).PullOut, Is.EqualTo(0));
            Assert.That(ElectrocutionLook.Camera(2.5, false, false).PullOut, Is.EqualTo(2.5));
            Assert.That(ElectrocutionLook.Camera(2, true, false).Drop, Is.EqualTo(1.3), "first person: to the ground");
            Assert.That(ElectrocutionLook.Camera(0.2, false, true).ShakeX, Is.EqualTo(0), "no shaking with Reduce flashing");
            Assert.That(ThirdPersonCamera.Distance(0, null, pullOut: 2.5), Is.EqualTo(ThirdPersonCamera.FullDistance(2.5)).Within(1e-12));
        }
    }
}
