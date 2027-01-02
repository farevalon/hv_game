#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-487: everything that changes the brightness in the headset, everywhere in the view: at most three flashes, which are six opposite changes, in any
    /// second (WCAG 2.3.1). A lightning counts as bright as the screen can be, whatever it really is (T-563). These counts protect the person who wears it; never relax them.
    /// </summary>
    [Parallelizable(ParallelScope.All)] // long and pure: each case has its own objects
    public class XrFlashTests
    {
        private const double Frame = 1 / 72.0;

        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        private static readonly double[] Scenes = { 0.05, 0.12, 0.28, 0.43, 0.6, 0.8, 1 }, Degrees = { 0, 22, 27, 30, 36, 37, 38, 40, 42.4, 44, 46, 48, 50, 52.5, 57, 60 };

        /// <summary>What the player and the rules do in one frame.</summary>
        private readonly record struct Act(bool Turn = false, bool Jump = false, bool Strike = false, bool Hot = false, double Away = 0, bool Mistake = false, bool Burn = false,
            bool Due = false, bool Says = false); // Due: a storm begins whose lightning is due now; Says: a message is to be shown

        private static readonly StormTimes Times = TestRuns.Pool.Weather.Single(w => w.Storm != null).Storm!.Light;

        private static StormShow StormBefore(double left, bool reduced)
        {
            var show = new StormShow(Times, "distant");
            for (left = StormLight.Stroke(Times, "near", 0)!.Value.Flash - left; left > 0; left -= 0.01)
            {
                show.Tick(Math.Min(0.01, left), "near", reduced, false);
            }
            return show;
        }

        private static (int Most, string Where) Changes(IEnumerable<Act> acts, bool reduced)
        {
            var seen = Play(acts, reduced);
            return (seen.Most, seen.Where);
        }

        private readonly record struct Result(int Most, string Where, int Lightnings, double Waited);

        /// <summary>
        /// The most opposite changes of a tenth or more in any second, over every scene and at every angle, and where; how many lightnings there were, and the longest wait
        /// of one. <paramref name="ruled"/> false: without the rule for the lightning. <paramref name="boxed"/>: with the bright box of a message before every scene (T-572). The acts are frames at <paramref name="fps"/>.
        /// </summary>
        private static Result Play(IEnumerable<Act> acts, bool reduced, bool ruled = true, int fps = 72, bool boxed = false)
        {
            var dt = 1.0 / fps;
            StormShow? storm = null;
            var (lightnings, waited, longest) = (0, 0.0, 0.0);
            var (comfort, boards) = (new XrComfort(), new SteadyBoards());
            var red = new ViolationFlash();
            var counts = (from scene in Scenes from degrees in Degrees select (Scene: scene, Degrees: degrees, Count: new Counter(fps))).ToArray();
            var overlay = new ElectrocutionOverlay { Reduced = reduced };
            var (struck, burns, flames, glow, arc, at) = (-1.0, false, 0.0, new HeatGlow(), (Light: 0.0, Bolts: 0.0), 0);
            foreach (var act in acts)
            {
                var alpha = reduced ? 1 : Palette.FlashStrobeAlpha;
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
                var violation = red.Tick(dt, reduced, dying);
                var heat = glow.Tick(dt, act.Hot && !dying, dying && burns ? struck : -1, reduced);
                if (act.Due && storm is not { Light: > 0 })
                {
                    (storm, waited) = (StormBefore(dt / 2, reduced), 0);
                }
                if (storm != null) // as UiRoot
                {
                    var dark = storm.Light <= 0;
                    storm.Tick(dt, "near", reduced, StormShow.Waits(violation, heat, dying, false) || dark && comfort.SkyWaits);
                    lightnings += dark && storm.Light > 0 ? 1 : 0;
                    waited += storm.Strike < 0 ? dt : 0;
                    longest = Math.Max(longest, waited);
                }
                var sky = storm?.Light ?? 0;
                var frame = overlay.Tick(dt, dying, dying ? Death - struck : 0, false, burns);
                boards.Begin(dt, comfort.SkyWaits, comfort.Black, comfort.Fades);
                var says = boards.Show(boards.Message, boxed && act.Says);
                var cover = comfort.Tick(dt, dying ? 0 : act.Away, true, frame.Black,
                    XrComfort.FlashShare * (dying ? frame.FlashAlpha * frame.Flash : violation), heat, still: dying, sky: ruled ? sky : 0, boards: boards.Flashes);
                var clear = cover.ClearDeg * Math.PI / 180;
                foreach (var (scene, degrees, count) in counts)
                {
                    // XrShade's shader.
                    var angle = degrees * Math.PI / 180;
                    var g = cover.Glow * FlashSchedule.Smooth((angle - 0.35) / 0.55);
                    var black = Math.Max(cover.Dark, FlashSchedule.Smooth((angle - clear) / 0.25));
                    var lit = Math.Min(1, scene + 0.5 * arc.Light + 0.2 * arc.Bolts + 0.5 * flames); // one frame late, as the nodes may be
                    lit += (1 - lit) * sky; // up to full white: no guess of how bright a lightning is
                    lit = says ? 0.75 : lit;
                    count.See(at, (1 - black) * (cover.Flash + 0.42 * g * (1 - cover.Flash) + lit * (1 - cover.Flash) * (1 - g)));
                }
                flames = dying && burns ? BurnLook.Level(struck) * FlameLook.Sway(struck, 0, reduced) : 0; // the light of the clothes, as in AllLightsTests
                arc = XrArc.At(dying && !burns ? struck : -1, reduced, cover.Flash / (XrComfort.FlashShare * alpha));
                at++;
                if (dying && (struck += dt) >= Death)
                {
                    struck = -1;
                    comfort.Blink(); // the respawn
                }
            }
            var worst = counts.MaxBy(c => c.Count.Most);
            return new Result(worst.Count.Most, $"{worst.Degrees} degrees from the middle, over a scene of {worst.Scene}", lightnings, longest);
        }

        private sealed class Counter(int fps)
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
                if (_way > 0 && light > _extreme || _way < 0 && light < _extreme)
                {
                    _extreme = light;
                }
                if (Math.Abs(light - _extreme) < 0.1)
                {
                    return;
                }
                (_way, _extreme) = (Math.Sign(light - _extreme), light);
                _turns.Enqueue(frame);
                while (_turns.Peek() <= frame - fps)
                {
                    _turns.Dequeue();
                }
                Most = Math.Max(Most, _turns.Count);
            }
        }

        [Test]
        public void ATurnThenAStrikeOnAJump([Values] bool reduced, [Values(0, 1, 2)] int before)
        {
            for (var gap = 2; gap < 90; gap++)
            {
                for (var second = 8; second < 60; second += before == 0 ? 100 : 4)
                {
                    var strike = 36 + before * second + gap;
                    var acts = Enumerable.Range(0, strike + 72 * 4).Select(i => new Act(
                        Turn: i >= 36 && i < strike && (i - 36) % second == 0 && (i - 36) / second <= before, Jump: i == strike, Strike: i == strike));
                    var (most, where) = Changes(acts, reduced);
                    Assert.That(most, Is.LessThanOrEqualTo(6), $"{before + 1} turns {second} frames apart, the strike {gap} frames later: {where}");
                }
            }
        }

        /// <summary>
        /// T-511: into the flames on a jump, with quick jumps and turns before it, the heat's glow and the red flash of the warning; an electrocution straight
        /// after the way back.
        /// </summary>
        [Test]
        public void BurningClothesWithFadeAndFlash([Values] bool reduced, [Values] bool red, [Values(0, 1, 2)] int turnsBefore, [Values] bool struckAfter)
        {
            var end = (int)Math.Ceiling(Death / Frame);
            for (var gap = 2; gap < 90; gap += 4)
            {
                for (var second = 10; second < 60; second += 9)
                {
                    var burn = 36 + 2 * second + gap;
                    var acts = Enumerable.Range(0, burn + end + 72 * (struckAfter ? 5 : 2)).Select(i => new Act(
                        Turn: turnsBefore > 0 && i >= 36 && i < burn && (i - 36) % second == second / 2 && (i - 36) / second < turnsBefore,
                        Jump: i >= 36 && i <= burn && (i == burn || (i - 36) % second == 0),
                        Hot: i >= burn - gap && i < burn, Mistake: red && i == burn - gap, Burn: i == burn,
                        Strike: struckAfter && i == burn + end + gap));
                    var (most, where) = Changes(acts, reduced);
                    Assert.That(most, Is.LessThanOrEqualTo(6), $"jumps {second} frames apart, the clothes burn {gap} frames later: {where}");
                }
            }
        }

        /// <summary>Four minutes of a person who turns, jumps, leans, gets too hot, makes mistakes, is struck and burns, in a random order that the seed fixes.</summary>
        [Test]
        public void MinutesOfWildPlay([Range(1, 40)] int seed, [Values] bool reduced)
        {
            var random = new Random(seed);
            var (busy, hot, away) = (random.NextDouble() * 0.12, false, 0.0);
            IEnumerable<Act> Play()
            {
                for (var i = 0; i < 72 * 240; i++)
                {
                    hot = random.NextDouble() < 0.02 ? !hot : hot;
                    away = random.NextDouble() < 0.02 ? random.NextDouble() < 0.7 ? 0 : random.NextDouble() : away;
                    var strike = random.NextDouble() < 0.004;
                    var burn = !strike && random.NextDouble() < 0.004;
                    yield return new Act(random.NextDouble() < busy, strike || burn || random.NextDouble() < busy / 2, strike, hot, away, random.NextDouble() < 0.02, burn);
                }
            }
            var (most, where) = Changes(Play(), reduced);
            Assert.That(most, Is.LessThanOrEqualTo(6), where);
            Assert.That(most, Is.GreaterThan(1), "something was seen");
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

        /// <summary>T-572: a mistake, then an accident at the end of quick jumps, and around it the prompt goes and a message comes.</summary>
        [Test]
        public void AnAccidentWhileTheMessagesChange([Values] bool reduced, [Values] bool burns, [Values(0, 1, 2)] int jumps, [Values(0, 200)] int due)
        {
            for (var goes = -48; goes <= 48; goes += 6)
            {
                for (var comes = 6; comes <= 60; comes += 9)
                {
                    const int strike = 240;
                    var acts = Enumerable.Range(0, strike + 72 * 5).Select(i => new Act(Jump: i <= strike && i >= strike - 22 * jumps && (strike - i) % 22 == 0, Strike: !burns && i == strike,
                        Burn: burns && i == strike, Mistake: i == strike - 30, Due: i == due, Says: i > 20 && (i < strike + goes || i >= strike + goes + comes))).ToList();
                    var seen = Play(acts, reduced, boxed: true);
                    Assert.That(seen.Most / 2, Is.LessThanOrEqualTo(3), $"it goes {goes} frames after the accident and comes {comes} later: {seen.Where}"); // two opposite changes are a flash
                }
            }
        }

        /// <summary>
        /// T-572: two minutes of a person who turns, jumps, makes mistakes, is struck and burns in a storm, while messages come and go as they like, each as large as the whole view.
        /// Hardly ever does that make four flashes; before T-572 nothing held the messages back.
        /// </summary>
        [Test]
        public void MinutesOfQuickPlayWithAMessage([Values] bool reduced)
        {
            var most = Enumerable.Range(1, 40).Select(seed =>
            {
                var random = new Random(seed);
                var (busy, says, often) = (random.NextDouble() * 0.03, false, random.NextDouble() * 0.03); // up to two turning steps, a jump and two changes of the message a second
                IEnumerable<Act> Acts()
                {
                    for (var i = 0; i < 72 * 120; i++)
                    {
                        says ^= random.NextDouble() < often;
                        var (strike, burn) = (random.NextDouble() < 0.002, random.NextDouble() < 0.001);
                        yield return new Act(random.NextDouble() < busy, strike || burn || random.NextDouble() < busy / 2, strike, Mistake: random.NextDouble() < 0.01, Burn: burn && !strike,
                            Due: random.NextDouble() < 0.01, Says: says);
                    }
                }
                return Play(Acts(), reduced, boxed: true).Most / 2;
            }).ToList();
            TestContext.Out.WriteLine($"flashes a second at most: {string.Join(" ", most)}");
            Assert.That(most.Max(), Is.LessThanOrEqualTo(4));
            Assert.That(most.Count(m => m > 3), Is.LessThanOrEqualTo(1));
        }

        /// <summary>
        /// Three quick turning steps in a lightning: without the rule that is more than three flashes in a second. Three jumps are not: the count keeps the third one dark until
        /// the first is forgotten.
        /// </summary>
        [Test]
        public void ThreeQuickTurnsInALightning([Values] bool reduced, [Values(36, 72, 120)] int fps)
        {
            var (with, without) = (0, 0);
            for (var apart = 0.08; apart < 0.45; apart += 0.03)
            {
                for (var late = -0.1; late < (reduced ? 1.5 : 0.7); late += 0.04)
                {
                    int At(double seconds) => (int)Math.Round(seconds * fps);
                    var turns = new[] { 0, 1, 2 }.Select(n => At(1.5 + late + n * apart)).ToHashSet();
                    var acts = Enumerable.Range(0, At(4 + late)).Select(i => new Act(Turn: turns.Contains(i), Due: i == At(1.5))).ToList();
                    with = Math.Max(with, Play(acts, reduced, fps: fps).Most);
                    without = Math.Max(without, Play(acts, reduced, ruled: false, fps).Most);
                }
            }
            Assert.That((with <= 6, without > 6), Is.EqualTo((true, true)), $"{with} changes with the rule, {without} without");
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
