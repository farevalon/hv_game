using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using NUnit.Framework;
using Overlay = HvGame.Ui.ElectrocutionOverlay;

namespace HvGame.UnityXr.Tests
{
    /// <summary>
    /// Everything that changes the brightness in the headset, everywhere in the view, with a thunderstorm (T-565): at most three flashes, which are six opposite changes, in
    /// any second (WCAG 2.3.1), even if a lightning were as bright as the screen can be. As version 3's XrFlashTests (T-487), whose electrocution's clock this takes. These counts
    /// protect the person who wears the headset; never relax them.
    /// </summary>
    [Parallelizable(ParallelScope.All)] // long and pure: each case has its own objects
    public class XrFlashTests
    {
        private const double Frame = 1 / 72.0;

        private static readonly double Death = Rules.Game.DeathSeconds;

        private static readonly double[] Scenes = { 0.05, 0.12, 0.28, 0.43, 0.6, 0.8, 1 }, Degrees = { 0, 22, 27, 30, 36, 37, 38, 40, 42.4, 44, 46, 48, 50, 52.5, 57, 60 };

        private static readonly StormTimes Times = RepoData.Pool.Weather.Single(w => w.Storm != null).Storm!.Light;

        /// <summary>What the player and the rules do in one frame. <c>Due</c>: a storm begins whose lightning is due now.</summary>
        private readonly record struct Act(bool Turn = false, bool Jump = false, bool Strike = false, bool Hot = false, double Away = 0, bool Mistake = false, bool Burn = false,
            bool Due = false);

        private readonly record struct Result(int Most, string Where, int Lightnings, double Waited);

        private static StormShow StormBefore(double left, bool reduced)
        {
            var show = new StormShow(Times, "distant");
            for (left = StormLight.Stroke(Times, "near", 0)!.Value.Flash - left; left > 0; left -= 0.01)
            {
                show.Tick(Math.Min(0.01, left), "near", reduced, false);
            }
            return show;
        }

        /// <summary>The most opposite changes of a tenth or more in any second, over every scene and at every angle; how many lightnings there were, and the longest wait of one.</summary>
        private static Result Play(IEnumerable<Act> acts, bool reduced)
        {
            var (comfort, red, glow) = (new XrComfort(), new ViolationFlash(), new HeatGlow());
            var counts = (from scene in Scenes from degrees in Degrees select (Scene: scene, Degrees: degrees, Count: new Counter())).ToArray();
            var overlay = new Overlay { Reduced = reduced };
            var (struck, burns, flames, arc, at) = (-1.0, false, 0.0, (Light: 0.0, Bolts: 0.0), 0);
            StormShow? storm = null;
            var (lightnings, waited, longest) = (0, 0.0, 0.0);
            foreach (var act in acts)
            {
                var alpha = reduced ? 1 : HvGame.Ui.Palette.FlashStrobeAlpha;
                var dying = struck >= 0;
                if (act.Turn && !dying)
                {
                    comfort.Turned();
                }
                if (act.Jump && !dying)
                {
                    comfort.Blink();
                }
                if ((act.Strike || act.Burn) && !dying)
                {
                    (struck, dying, burns) = (0, true, act.Burn);
                }
                if (act.Mistake)
                {
                    red.Trigger(reduced, dying);
                }
                var violation = red.Tick(Frame, reduced, dying);
                var heat = glow.Tick(Frame, act.Hot && !dying, dying && burns ? struck : -1, reduced);
                if (act.Due && storm is not { Light: > 0 })
                {
                    (storm, waited) = (StormBefore(Frame / 2, reduced), 0);
                }
                if (storm != null) // as DesktopUi
                {
                    var (lit, strikes) = (storm.Light, storm.Strike);
                    storm.Tick(Frame, "near", reduced, StormShow.Waits(violation, heat, dying, false) || (lit <= 0 && comfort.SkyWaits));
                    lightnings += lit <= 0 && storm.Light > 0 ? 1 : 0;
                    waited += storm.Strike < 0 ? Frame : 0;
                    longest = Math.Max(longest, waited);
                }
                var sky = storm?.Light ?? 0;
                var frame = overlay.Tick(Frame, dying, dying ? Death - struck : 0, false, burns);
                var cover = comfort.Tick(Frame, dying ? 0 : act.Away, true, frame.Black,
                    XrComfort.FlashShare * (dying ? frame.FlashAlpha * frame.Flash : violation), heat, dying, sky);
                Assert.That(comfort.SkyCounts, Is.True.Or.EqualTo(sky > 0), "a lightning that is lit counts");
                foreach (var (scene, degrees, count) in counts)
                {
                    var lit = Math.Min(1, scene + 0.5 * arc.Light + 0.2 * arc.Bolts + 0.5 * flames); // one frame late, as the scene may be
                    lit += (1 - lit) * sky; // up to full white: no guess of how bright a lightning is
                    count.See(at, XrComfort.Light(cover, lit, degrees * Math.PI / 180));
                }
                flames = dying && burns ? BurnLook.Level(struck) * FlameLook.Sway(struck, 0, reduced) : 0;
                arc = XrArc.At(dying && !burns ? struck : -1, reduced, cover.Flash / (XrComfort.FlashShare * alpha));
                at++;
                if (dying && (struck += Frame) >= Death)
                {
                    struck = -1;
                    comfort.Blink(); // the respawn
                }
            }
            var worst = counts.MaxBy(c => c.Count.Most);
            return new Result(worst.Count.Most, $"{worst.Degrees} degrees from the middle, over a scene of {worst.Scene}", lightnings, longest);
        }

        private sealed class Counter
        {
            private readonly Queue<int> _turns = new();
            private double _extreme = double.NaN;
            private int _way;

            public int Most { get; private set; }

            public void See(int frame, double light)
            {
                if (double.IsNaN(_extreme))
                {
                    _extreme = light;
                }
                if ((_way > 0 && light > _extreme) || (_way < 0 && light < _extreme))
                {
                    _extreme = light;
                }
                if (Math.Abs(light - _extreme) < 0.1)
                {
                    return;
                }
                (_way, _extreme) = (Math.Sign(light - _extreme), light);
                _turns.Enqueue(frame);
                while (_turns.Peek() <= frame - 72)
                {
                    _turns.Dequeue();
                }
                Most = Math.Max(Most, _turns.Count);
            }
        }

        /// <summary>Quick jumps and turns before, in the frame of and after the beginning of a lightning.</summary>
        [Test]
        public void JumpsAndTurnsAroundALightning([Values] bool reduced, [Values] bool turns, [Values(0, 1, 2, 3)] int before)
        {
            for (var apart = 6; apart < 72; apart += 3)
            {
                for (var gap = 0; gap < 90; gap += 7)
                {
                    var due = 36 + before * apart + gap;
                    var acts = Enumerable.Range(0, due + 72 * 9).Select(i => (At: i, Step: i >= 36 && ((i < due && (i - 36) / apart < before) || i >= due) && (i - 36) % apart == 0))
                        .Select(a => new Act(Turn: turns && a.Step, Jump: !turns && a.Step || a.At == due, Due: a.At == due)).ToList();
                    var seen = Play(acts, reduced);
                    Assert.That(seen.Most, Is.LessThanOrEqualTo(6), $"{before} steps {apart} frames apart, the lightning due {gap} frames later: {seen.Where}");
                }
            }
        }

        /// <summary>An accident, a mistake or the heat at every moment of a lightning.</summary>
        [Test]
        public void AnAccidentInALightning([Values] bool reduced, [Values] bool burns, [Values] bool mistake, [Values(0, 1, 2)] int jumps)
        {
            for (var late = -40; late < 420; late += 9)
            {
                var (due, strike) = (150, 150 + late);
                var acts = Enumerable.Range(0, strike + 72 * 9).Select(i => new Act(Jump: i == strike || (i < strike && i >= strike - 20 * jumps && (strike - i) % 20 == 0),
                    Strike: !burns && i == strike, Burn: burns && i == strike, Mistake: mistake && i == strike - 30, Hot: burns && i >= strike - 30 && i < strike, Due: i == due)).ToList();
                var seen = Play(acts, reduced);
                Assert.That(seen.Most, Is.LessThanOrEqualTo(6), $"{late} frames after the lightning was due: {seen.Where}");
            }
        }

        /// <summary>Four minutes of a person who does all this in a random order that the seed fixes, in a storm that comes again and again.</summary>
        [Test]
        public void MinutesOfWildPlayInAStorm([Range(1, 40)] int seed, [Values] bool reduced)
        {
            var random = new Random(seed);
            var (busy, wild, hot, away) = (random.NextDouble() * 0.12, seed % 2 == 0 ? 0.004 : 0.0005, false, 0.0);
            IEnumerable<Act> Acts()
            {
                for (var i = 0; i < 72 * 240; i++)
                {
                    hot = random.NextDouble() < 0.02 * wild / 0.004 ? !hot : hot;
                    away = random.NextDouble() < 0.02 ? random.NextDouble() < 0.7 ? 0 : random.NextDouble() : away;
                    var strike = random.NextDouble() < wild;
                    var burn = !strike && random.NextDouble() < wild;
                    yield return new Act(random.NextDouble() < busy, strike || burn || random.NextDouble() < busy / 2, strike, hot, away, random.NextDouble() < 5 * wild, burn,
                        random.NextDouble() < 0.02);
                }
            }
            var seen = Play(Acts(), reduced);
            Assert.That(seen.Most, Is.LessThanOrEqualTo(6), seen.Where);
            Assert.That(seen.Most, Is.GreaterThan(1), "something was seen");
            TestContext.Out.WriteLine($"{seen.Lightnings} lightnings, {seen.Most} changes at most");
        }

        /// <summary>A lightning waits for room beside a jump, comes at once when there is room, and a lit one never stands still because of itself.</summary>
        [Test]
        public void ALightningWaitsForRoomAndNoLonger([Values] bool reduced)
        {
            Act[] With(params int[] jumps) => Enumerable.Range(0, 72 * 12).Select(i => new Act(Jump: jumps.Contains(i), Due: i == 100)).ToArray();
            Assert.That(Play(With(), reduced), Has.Property("Lightnings").EqualTo(1).And.Property("Waited").LessThan(0.1));
            Assert.That(Play(With(90), reduced), Has.Property("Lightnings").EqualTo(1).And.Property("Waited").LessThan(0.1), "one jump leaves room");
            Assert.That(Play(With(70, 90), reduced), Has.Property("Lightnings").EqualTo(1).And.Property("Waited").InRange(1, 2.5), "two do not: until the first is forgotten, and the storm's hold");

            var comfort = Rested();
            Assert.That((comfort.SkyWaits, comfort.SkyCounts), Is.EqualTo((false, false)));
            comfort.Tick(Frame, 0, true, sky: 0.001);
            Assert.That((comfort.SkyWaits, comfort.SkyCounts), Is.EqualTo((false, true)), "however faint");
            for (var t = 0.0; t < 1; t += Frame)
            {
                comfort.Tick(Frame, 0, true);
            }
            Assert.That(comfort.SkyCounts, Is.True, "one second after its end it still counts");
            for (var t = 0.0; t < 0.2; t += Frame)
            {
                comfort.Tick(Frame, 0, true);
            }
            Assert.That(comfort.SkyCounts, Is.False);
        }

        // The counters begin with the view turning on, which is a change too.
        private static XrComfort Rested()
        {
            var comfort = new XrComfort();
            for (var t = 0.0; t < 1.5; t += Frame)
            {
                comfort.Tick(Frame, 0, true);
            }
            return comfort;
        }

        /// <summary>What flickers within a second is the same pulse for the count; the schedule of the storm has no flicker.</summary>
        [Test]
        public void AFlickerStaysOnePulse()
        {
            var comfort = Rested();
            for (var i = 0; i < 72 * 3; i++)
            {
                comfort.Tick(Frame, 0, true, sky: i % 20 < 5 ? 1 : 0);
                Assert.That((comfort.SkyCounts, comfort.SkyWaits), Is.EqualTo((true, false)), "one pulse, and room for a jump");
            }
        }
    }
}
