#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-487: everything that changes the brightness in the headset, everywhere in the view: at most three flashes, which are six opposite changes, in any
    /// second (WCAG 2.3.1). These counts protect the person who wears it; never relax them.
    /// </summary>
    [Parallelizable(ParallelScope.All)] // long and pure: each case has its own objects
    public class XrFlashTests
    {
        private const double Frame = 1 / 72.0;

        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        private static readonly double[] Scenes = { 0.05, 0.12, 0.28, 0.43, 0.6, 0.8, 1 }, Degrees = { 0, 22, 27, 30, 36, 37, 38, 40, 42.4, 44, 46, 48, 50, 52.5, 57, 60 };

        /// <summary>What the player and the rules do in one frame.</summary>
        private readonly record struct Act(bool Turn = false, bool Jump = false, bool Strike = false, bool Hot = false, double Away = 0, bool Mistake = false, bool Burn = false);

        /// <summary>The most opposite changes of a tenth or more in any second, over every scene and at every angle, and where.</summary>
        private static (int Most, string Where) Changes(IEnumerable<Act> acts, bool reduced)
        {
            var comfort = new XrComfort();
            var red = new ViolationFlash();
            var counts = (from scene in Scenes from degrees in Degrees select (Scene: scene, Degrees: degrees, Count: new Counter())).ToArray();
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
                var violation = red.Tick(Frame, reduced, dying);
                var heat = glow.Tick(Frame, act.Hot && !dying, dying && burns ? struck : -1, reduced);
                var frame = overlay.Tick(Frame, dying, dying ? Death - struck : 0, false, burns);
                var cover = comfort.Tick(Frame, dying ? 0 : act.Away, true, frame.Black,
                    XrComfort.FlashShare * (dying ? frame.FlashAlpha * frame.Flash : violation), heat, still: dying);
                var clear = cover.ClearDeg * Math.PI / 180;
                foreach (var (scene, degrees, count) in counts)
                {
                    // XrShade's shader.
                    var angle = degrees * Math.PI / 180;
                    var g = cover.Glow * FlashSchedule.Smooth((angle - 0.35) / 0.55);
                    var black = Math.Max(cover.Dark, FlashSchedule.Smooth((angle - clear) / 0.25));
                    var lit = Math.Min(1, scene + 0.5 * arc.Light + 0.2 * arc.Bolts + 0.5 * flames); // one frame late, as the nodes may be
                    count.See(at, (1 - black) * (cover.Flash + 0.42 * g * (1 - cover.Flash) + lit * (1 - cover.Flash) * (1 - g)));
                }
                flames = dying && burns ? BurnLook.Level(struck) * FlameLook.Sway(struck, 0, reduced) : 0; // the light of the clothes, as in AllLightsTests
                arc = XrArc.At(dying && !burns ? struck : -1, reduced, cover.Flash / (XrComfort.FlashShare * alpha));
                at++;
                if (dying && (struck += Frame) >= Death)
                {
                    struck = -1;
                    comfort.Blink(); // the respawn
                }
            }
            var worst = counts.MaxBy(c => c.Count.Most);
            return (worst.Count.Most, $"{worst.Degrees} degrees from the middle, over a scene of {worst.Scene}");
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
                while (_turns.Peek() <= frame - 72)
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
    }
}
