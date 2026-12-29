#nullable enable

using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;
using static HvGame.GodotTests.FlashCount;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-428: all lights of the view together, whenever each of them starts: at most three flashes in any second (WCAG 2.3.1). With version
    /// 3.0.0's blink the count was 4 when the alarm lamp went dark just before a violation flash and an electrocution. Never relax it.
    /// </summary>
    public class AllLightsTests
    {
        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        /// <summary>
        /// The brightness of the whole view as <c>UiRoot</c> drives it, sampled at <paramref name="fps"/> and held between the frames:
        /// violations reported in every frame from <paramref name="first"/> on, the alarm lamp (0.15 of the view; its clock starts at 0), the
        /// heat's glow and C11's fire, and an electrocution or burn at <paramref name="end"/>.
        /// </summary>
        private static List<double> View(double first, double end, bool burn, bool reduced, int fps, bool fire, double storm = double.NaN, double eruption = double.NaN)
        {
            StormShow? show = null;
            if (!double.IsNaN(storm))
            {
                var times = TestRuns.Pool.Weather.Single(w => w.Storm != null).Storm!.Light;
                show = new StormShow(times, "distant");
                for (var left = HvGame.Rules.StormLight.Stroke(times, "near", 0)!.Value.Flash - storm; left > 0; left -= 0.01)
                {
                    show.Tick(0.01, "near", reduced, false);
                }
            }
            var (violation, blink, overlay, glow) = (new ViolationFlash(), new AlarmBlink(), new ElectrocutionOverlay { Reduced = reduced }, new HeatGlow());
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
                var lamp = blink.Tick(t, violation.Level > 0, reduced, dying);
                v += lamp ? 0.15 : 0;
                var frame = overlay.Tick(dt, dying, dying ? Death - elapsed : 0, false, burn);
                v += frame.Flash * frame.FlashAlpha;
                var heat = 0.0;
                if (fire)
                {
                    heat = glow.Tick(dt, !dying && i % 3 != 0, dying && burn ? elapsed : -1, reduced);
                    v += heat + 0.5 * FireLight.At(t, reduced) / 2.2;
                }
                if (dying && burn)
                {
                    v += 0.5 * BurnLook.Level(elapsed) * Enumerable.Range(0, 8).Average(k => FlameLook.Sway(elapsed, k, reduced));
                }
                else if (dying)
                {
                    v += 0.5 * ElectrocutionLook.ArcLevel(elapsed, reduced) + 0.2 * ElectrocutionLook.BoltLevel(elapsed, reduced)
                        + 0.2 * ElectrocutionLook.Body(elapsed, FallPlan.Free(0), reduced).Glow;
                }
                if (show != null)
                {
                    // As UiRoot: the kiosk's lamp runs from here to the end of the clip in the runs with an alarm.
                    show.Tick(dt, "near", reduced, StormShow.Waits(violation.Level, heat, frame.Elapsed >= 0 || dying, false));
                    v += CloudShare * show.Light;
                }
                if (!double.IsNaN(eruption))
                {
                    v += VolcanoShare * (Volcano.Glow(eruption + t, reduced) + Volcano.Fountain(eruption + t, reduced));
                }
                while (values.Count <= (i + 1) / (Step * fps))
                {
                    values.Add(v);
                }
            }
            return values;
        }

        [Test]
        public void AllLightsTogetherStayAtThreeFlashesASecond([Values(24, 30, 60, 144)] int fps, [Values] bool reduced, [Values] bool burn, [Values] bool fire)
        {
            for (var first = 0.5; first < 1.5; first += 0.04)
            {
                for (var end = first + 0.2; end < first + 1.3; end += 0.04)
                {
                    var times = Transitions(View(first, end, burn, reduced, fps, fire));
                    Assert.That(MaxFlashesPerSecond(times), Is.InRange(1, 3), $"violations from {first:0.00} s, the end at {end:0.00} s");
                }
            }
        }

        /// <summary>The most a cloud brightens in a lightning, of the screen's full brightness (StormTests measures it): below a flash.</summary>
        internal const double CloudShare = 0.095;

        /// <summary>
        /// T-449: the same with the lightning in the clouds, which would begin <paramref name="lightning"/> seconds into the clip. The
        /// alarm lamp counts although the lightning also waits for it: the storm never comes with the emergency.
        /// </summary>
        [Test]
        public void TheStormAddsNoFourthFlash([Values(24, 60, 144)] int fps, [Values] bool reduced, [Values] bool burn, [Values(0.2, 0.45, 0.7, 1, 1.5)] double lightning)
        {
            for (var first = 0.5; first < 1.5; first += 0.1)
            {
                for (var end = first + 0.2; end < first + 1.3; end += 0.1)
                {
                    var times = Transitions(View(first, end, burn, reduced, fps, false, lightning));
                    Assert.That(MaxFlashesPerSecond(times), Is.InRange(1, 3), $"violations from {first:0.00} s, the end at {end:0.00} s");
                }
            }
        }

        /// <summary>The volcano's glow and fountain as a part of the view: far more than the distant mountain ever covers.</summary>
        private const double VolcanoShare = 0.25;

        /// <summary>T-456: the same while the volcano erupts, <paramref name="at"/> seconds after the start: its glow swells too slowly to count.</summary>
        [Test]
        public void TheEruptionAddsNoFourthFlash([Values(24, 60, 144)] int fps, [Values] bool reduced, [Values] bool burn, [Values(0, 3.5, 7, 9, 12)] double at)
        {
            for (var first = 0.5; first < 1.5; first += 0.1)
            {
                for (var end = first + 0.2; end < first + 1.3; end += 0.1)
                {
                    var times = Transitions(View(first, end, burn, reduced, fps, true, double.NaN, at));
                    Assert.That(MaxFlashesPerSecond(times), Is.InRange(1, 3), $"violations from {first:0.00} s, the end at {end:0.00} s");
                }
            }
        }

        /// <summary>The red flash is a safety message: waiting for the lamp, it is neither lost nor late.</summary>
        [Test]
        public void AViolationAtAnyMomentOfTheLampShowsWithinAQuarterOfASecond([Values(24, 30, 60, 144)] int fps, [Values] bool reduced)
        {
            for (var at = 0.5; at < 1.6; at += 0.01)
            {
                var (violation, blink) = (new ViolationFlash(), new AlarmBlink());
                var shown = double.PositiveInfinity;
                var reported = false;
                for (var i = 0; i / (double)fps < 3 && shown > 3; i++)
                {
                    var t = i / (double)fps;
                    if (!reported && t >= at)
                    {
                        violation.Trigger(reduced, false); // once: a later one must not hide a lost one
                        reported = true;
                    }
                    if (violation.Tick(1.0 / fps, reduced, false, blink.Settled) > 0)
                    {
                        shown = t;
                    }
                    blink.Tick(t, violation.Level > 0, reduced, false);
                }
                Assert.That(shown - at, Is.LessThan(0.25 + 2.0 / fps), $"reported at {at:0.00} s");
            }
        }
    }
}
