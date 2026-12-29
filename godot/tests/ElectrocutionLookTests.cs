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
            var blink = new AlarmBlink();
            var overlay = new ElectrocutionOverlay { Reduced = reduced };
            var values = new List<double> { 0 };
            for (var i = 0; i / (double)fps < seconds; i++)
            {
                var t = i / (double)fps;
                var elapsed = t - strike;
                var dying = elapsed >= 0 && elapsed < Death;
                violation.Trigger(reduced, dying); // the worst case: the rules report one in every frame
                var red = violation.Tick(1.0 / fps, reduced, dying, !alarms || blink.Settled);
                var frame = overlay.Tick(1.0 / fps, dying, dying ? Death - elapsed : 0, false);
                var arc = dying ? ElectrocutionLook.ArcLevel(elapsed, reduced) : 0;
                var bolt = dying ? ElectrocutionLook.BoltLevel(elapsed, reduced) : 0;
                var glow = dying ? ElectrocutionLook.Body(elapsed, FallPlan.Free(0), reduced).Glow : 0;
                var lamp = blink.Tick(t, violation.Level > 0, reduced, dying) && alarms ? 0.15 : 0;
                var v = red + scene * (frame.Flash * frame.FlashAlpha + 0.5 * arc + 0.2 * glow) + 0.2 * bolt + lamp;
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
                Assert.That(ElectrocutionLook.Body(t, FallPlan.Free(1), false).Glow, Is.EqualTo(arc), "the body glows with the arc");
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
            static List<double> Run(bool hold, bool reduced, bool dying)
            {
                var blink = new AlarmBlink();
                return Enumerable.Range(0, 5000).Select(i => blink.Tick(i * Step, hold && i > 0, reduced, dying) ? 1.0 : 0).ToList();
            }
            var on = Run(false, false, false);
            Assert.That(Transitions(on), Has.Count.InRange(9, 10), "five seconds");
            Assert.That(MaxFlashesPerSecond(Transitions(on)), Is.EqualTo(1));
            Assert.That(Run(true, false, false).Distinct().Count(), Is.EqualTo(1), "a violation flash shows");
            Assert.That(Run(false, true, false).Concat(Run(false, false, true)), Is.All.EqualTo(1));
        }

        [Test]
        public void TheBoltsStandSteadilyAndFadeOnce([Values] bool reduced)
        {
            var levels = Enumerable.Range(-1, 3300).Select(i => ElectrocutionLook.BoltLevel(i * Step, reduced)).ToList();
            Assert.That(Transitions(levels), Has.Count.EqualTo(2), "they appear and go once");
            Assert.That(levels.Max(), Is.EqualTo(1).Within(0.02), "readable");
            Assert.That(ElectrocutionLook.LightEnergy + 0.95, Is.LessThan(1.5), "with the daylight it does not bleach a grey housing");
        }

        [Test]
        public void TheBoltsReachFromThePartToTheWorkerAndPassOnBothSides()
        {
            foreach (var (from, to) in new[]
            {
                (new Vector3(1, 3, -2), new Vector3(2, 1.25f, 0)), (new Vector3(0, 1.3f, -0.3f), new Vector3(0, 1.25f, 0)),
                (new Vector3(0, 3, 0), new Vector3(0, 1.25f, 0)),
            })
            {
                var middle = new List<Vector3>();
                for (var bolt = 0; bolt < ElectrocutionLook.Bolts; bolt++)
                {
                    var a = ElectrocutionLook.Bolt(from, to, bolt, 0);
                    Assert.That((a[0], a.Length), Is.EqualTo((from, ElectrocutionLook.Segments + 1)));
                    Assert.That(Vector3.Distance(a[^1], to), Is.LessThan(bolt == 0 ? 1e-6f : 0.25f), "the chest or an arm");
                    Assert.That(ElectrocutionLook.Bolt(from, to, bolt, 0), Is.EqualTo(a), "a shape stays while it is shown");
                    Assert.That(ElectrocutionLook.Bolt(from, to, bolt, 1), Is.Not.EqualTo(a));
                    middle.Add(a.Aggregate((p, q) => p + q) / a.Length);
                }
                Assert.That(Vector3.Distance(middle[1], middle[2]), Is.GreaterThan(0.35f), "one on either side");

                var arc = ElectrocutionLook.Arc(from, to, 0);
                Assert.That(arc, Has.Count.EqualTo(ElectrocutionLook.Pieces));
                Assert.That(arc.Select(p => p.Width).Distinct().Count(), Is.GreaterThan(10), "thinner towards the end, not one width");
                Assert.That(arc.All(p => p.Width is > 0 and <= 0.11f && float.IsFinite(p.To.X + p.To.Y + p.To.Z)), Is.True);
                Assert.That(arc.Average(p => Vector3.Distance(p.From, p.To)), Is.LessThan(0.35f), "short pieces, no scribble");
                Assert.That(arc.Max(p => Vector3.Distance(p.To, (from + to) / 2)), Is.LessThan(Vector3.Distance(from, to) + 0.6f), "the branches stay near");
            }
        }
    }
}
