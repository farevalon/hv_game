#nullable enable

using NUnit.Framework;
using V3 = HvGame.Run;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>
    /// T-420: the 3D picture's resolution, the frame times for the log. Version 3's own tests say what is right;
    /// here its classes run next to ours, frame by frame.
    /// </summary>
    public class DisplayTests
    {
        /// <summary>A computer: GPU time for the full window's pixels and a fixed part, CPU time, ms; with or without vertical sync, with or without the GPU's clock.</summary>
        public sealed record Computer(double FullGpuMs, double FixedMs, double CpuMs, bool VSync = true, bool Measures = true)
        {
            public (double Ms, double Gpu) Frame(double scale, double jitter)
            {
                var gpu = (FixedMs + FullGpuMs * scale * scale) * jitter;
                var ms = Math.Max(gpu, CpuMs);
                return (VSync ? Math.Ceiling(ms / (1000 / 60.0) - 1e-6) * 1000 / 60 : ms, Measures ? gpu : 0);
            }
        }

        private static readonly Computer[] Computers =
        {
            new(8, 1, 4), new(18, 2, 6), new(70, 4, 8), new(6, 1, 40), new(18, 2, 6, Measures: false), new(18, 2, 6, VSync: false), new(12, 2, 6, false, false),
        };

        [Test]
        public void TheResolutionGoesAsInVersion3([ValueSource(nameof(Computers))] Computer pc, [Values(720, 1080, 2160)] int lines, [Values(1, 0.7)] double quality)
        {
            foreach (var (last, hertz) in new (int?, double)[] { (null, 60), (lines, 144), (864, 0) })
            {
                var (ours, theirs, chance) = (new PictureScale(), new V3.PictureScale(), new Random(1));
                ours.Start(lines, quality, last, hertz);
                theirs.Start(lines, quality, last, hertz);
                Assert.That(ours.Steps, Is.EqualTo(theirs.Steps));
                var (t, changes) = (0.0, 0);
                for (var i = 0; t < 400; i++)
                {
                    var hitch = chance.Next(40) == 0 ? 2.5 : 0.95 + 0.1 * chance.NextDouble();
                    var (ms, gpu) = pc.Frame(ours.Scale, i % 9000 < 4000 ? hitch : 1);
                    t += ms / 1000;
                    gpu = last == 864 && i % 700 > 400 ? 0 : gpu; // a driver with gaps: without a frame at full size nothing is Unity's own (T-506)
                    var playing = i % 3000 > 100;
                    var changed = ours.Frame(ms, gpu, playing);
                    Assert.That((changed, ours.Scale), Is.EqualTo((theirs.Frame(ms, gpu, playing), theirs.Scale)), $"{t:0.0} s");
                    changes += changed ? 1 : 0;
                    if (i == 9000)
                    {
                        ours.ForgetFailures();
                        theirs.ForgetFailures();
                    }
                }
                if (pc == Computers[2] && last == lines && lines > 720)
                {
                    Assert.That(changes, Is.GreaterThan(0), "a slow computer goes down");
                }
            }
        }

        /// <summary>One frame at full size says how sharp the picture can be at once; never coarser (T-501).</summary>
        [TestCase(2.7, 60, 720, 1080)] // the maintainer's card
        [TestCase(8.3, 60, 864, 1080)]
        [TestCase(12, 60, 720, 1080)]
        [TestCase(14, 60, 720, 972)]
        [TestCase(12, 144, 720, 972)] // 72 fps on a fast screen
        [TestCase(41.8, 60, 720, 720)] // busy or slow: nothing changes
        [TestCase(41.8, 60, 864, 864)]
        [TestCase(41.8, 60, 1080, 1080)]
        [TestCase(0, 60, 720, 720)]
        [TestCase(double.NaN, 60, 720, 720)]
        public void AFrameAtFullSizeMakesThePictureSharperNeverCoarser(double fullMs, double hertz, int last, double lines)
        {
            var picture = new PictureScale();
            picture.Start(1080, 1, last, hertz);
            for (var i = 0; i < 90; i++)
            {
                picture.Frame(picture.FrameMs, 0, true); // it settles first
            }
            var before = picture.Scale;
            var changed = picture.Sharpen(fullMs);
            Assert.That(picture.Scale * 1080, Is.EqualTo(lines).Within(0.1));
            Assert.That(changed, Is.EqualTo(picture.Scale != before));
        }

        /// <summary>
        /// A computer with vertical sync and the game's own <see cref="AutomaticPicture"/>: a frame at full size takes <paramref name="fullMs"/> of work, times what else the
        /// computer does at that second, which slows down a frame drawn beside the window too, or not (<paramref name="hidden"/>: late for another reason than drawing).
        /// <paramref name="panels"/> is what the panels add to each frame but not to that one. Returns the lines at each second, how often a frame at full size was drawn
        /// in play, and the changes. <paramref name="told"/>: whether the driver tells its time in this frame; <paramref name="hitch"/>: one frame is late now, whatever is drawn.
        /// </summary>
        private static (List<double> Lines, int Tries, int Changes) Play(double fullMs, Func<double, double> load, double seconds, double gpuClock = 0, bool hidden = false,
            Func<double, bool>? loading = null, AutomaticPicture? picture = null, double panels = 0, Func<double, bool>? dialog = null, Func<double, int>? view = null,
            Func<double, bool>? told = null, Func<double, bool>? hitch = null)
        {
            const double refresh = 1000 / 60.0;
            var (lines, tries, changes) = (new List<double>(), 0, 0);
            if (picture == null)
            {
                picture = new AutomaticPicture();
                picture.Fit(1080, 1, 60);
            }
            picture.NewRun();
            for (double t = 0, ms = refresh; t < seconds; t += ms / 1000)
            {
                var now = t;
                var pixels = fullMs * picture.Scale * picture.Scale;
                var work = panels + (hidden ? pixels + fullMs * (load(t) - 1) : pixels * load(t)); // fewer pixels do not make other work shorter
                var playing = !(dialog?.Invoke(t) ?? false);
                ms = refresh * Math.Ceiling(work / refresh) * (hitch?.Invoke(t) ?? false ? 2 : 1);
                double Full()
                {
                    tries += playing ? 1 : 0;
                    return fullMs * (hidden ? 1 : load(now));
                }
                changes += picture.Frame(ms, told?.Invoke(t) ?? true ? gpuClock * work : 0, playing, false, loading?.Invoke(t) ?? false, view?.Invoke(t) ?? 0, Full) ? 1 : 0;
                if (lines.Count <= t)
                {
                    lines.Add(1080 * picture.Scale);
                }
            }
            TestContext.Out.WriteLine($"{tries} tries, {changes} changes: {string.Join(" ", lines.Select(l => l.ToString("0")))}");
            return (lines, tries, changes);
        }

        [Test]
        public void AFastCardIsAlwaysSharp([Values(0, 1)] double gpuClock)
        {
            var (lines, tries, _) = Play(1.5, _ => 1, 60, gpuClock);
            Assert.That(lines, Is.All.EqualTo(1080));
            Assert.That(tries, Is.Zero, "nothing to win");
        }

        /// <summary>
        /// The candidate of 2026-12-30 began with 864 lines after one measurement during the loading, stayed there and stored it. Now every run begins at full height,
        /// whatever the one before ended with.
        /// </summary>
        [Test]
        public void ARunBeginsAtFullHeightWhateverHappenedBefore()
        {
            var picture = new AutomaticPicture();
            picture.Fit(1080, 1, 60);
            var (lines, _, _) = Play(1.5, _ => 25, 12, picture: picture);
            Assert.That(lines[^1], Is.LessThan(1080), "busy to the end");
            for (var run = 0; run < 3; run++)
            {
                Assert.That(Play(1.5, _ => 1, 20, picture: picture).Lines, Is.All.EqualTo(1080));
            }
            picture.Fit(1440, 1, 144);
            Assert.That(picture.Scale, Is.EqualTo(1), "nor another window");
        }

        [Test]
        public void SlowFirstFramesDoNotBlurThePicture()
        {
            Assert.That(Play(1.5, t => t < 0.6 ? 300 : 1, 20).Lines, Is.All.EqualTo(1080), "one long picture is not play");
            Assert.That(Play(1.5, t => t < 3 ? 28 : 1, 20).Lines, Is.All.EqualTo(1080), "41.8 ms each while the run is prepared");
            Assert.That(Play(1.5, t => t < 9 ? 28 : 1, 20, loading: t => t < 9).Lines, Is.All.EqualTo(1080), "materials");
        }

        /// <summary>Late frames for 3 s, again and again: other work on the computer, which a driver without a clock cannot tell from a slow card.</summary>
        [Test]
        public void BurstsOfOtherWorkDoNotKeepAFastCardCoarse([Values(15, 25, 40)] int every, [Values] bool hidden, [Values(18, 22, 45)] double burstMs)
        {
            var picture = new AutomaticPicture();
            picture.Fit(1080, 1, 60);
            for (var run = 0; run < 2; run++)
            {
                var (lines, _, _) = Play(2.7, t => t % every > every - 3 ? burstMs / 2.7 : 1, 600, hidden: hidden, picture: picture);
                if (hidden)
                {
                    Assert.That(lines, Is.All.EqualTo(1080), "the card is asked, and it is fast");
                }
                for (var t = 0; t < lines.Count; t++)
                {
                    if (t % every >= 5 && t % every < every - 3)
                    {
                        Assert.That(lines[t], Is.EqualTo(1080), $"{t} s: more than 5 s after a burst");
                    }
                }
            }
        }

        /// <summary>Other work for a longer time: the picture may get coarser, and is sharp again soon after.</summary>
        [TestCase(5, 5)]
        [TestCase(30, 20)] // then the tries are rarer
        public void ABusyComputerIsSharpAgainWhenItIsFree(int busy, int after)
        {
            foreach (var hidden in new[] { false, true })
            {
                var (lines, _, _) = Play(1.5, t => t > 10 && t < 10 + busy ? 25 : 1, 60 + busy, hidden: hidden);
                Assert.That(lines.Take(10), Is.All.EqualTo(1080));
                if (hidden)
                {
                    Assert.That(lines, Is.All.EqualTo(1080), "the card is asked, and it is fast");
                }
                Assert.That(lines.Skip(10 + busy + after), Is.All.EqualTo(1080));
            }
        }

        /// <summary>A card that cannot draw the whole picture in one refresh gets a coarser one within seconds, keeps it, and is not asked again and again.</summary>
        [Test]
        public void ASlowCardGetsACoarserPictureAndKeepsIt([Values(18, 22, 30, 40)] double fullMs, [Values(0, 1)] double gpuClock)
        {
            var (lines, tries, changes) = Play(fullMs, _ => 1, 600, gpuClock);
            Assert.That(lines.FindIndex(l => l < 1080), Is.InRange(1, 7), "about 5 s after the first 2 s, which do not count");
            var last = lines.Skip(12).Distinct().ToList();
            Assert.That(last, Has.Count.EqualTo(1), "it does not swing");
            var work = fullMs * Math.Pow(last[0] / 1080, 2);
            Assert.That(work <= 1000 / 60.0 || last[0] == 720, $"{work:0.0} ms: even, or as coarse as allowed");
            Assert.That(changes, Is.LessThan(5));
            Assert.That(tries, gpuClock > 0 ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Zero : Is.LessThan(12), "a jerk each");
        }

        /// <summary>After a long load the tries are rare, but a dialog, the pause and another view bring the next one at once (T-502).</summary>
        [Test]
        public void AfterALongLoadADialogOrAnotherViewMakesItSharp()
        {
            static double Load(double t) => t > 10 && t < 310 ? 25 : 1;
            var alone = Play(1.5, Load, 700).Lines;
            Assert.That(alone.Skip(610), Is.All.EqualTo(1080), "at the latest");
            var dialog = Play(1.5, Load, 340, dialog: t => t is > 320 and < 322).Lines;
            Assert.That(dialog.Take(320).Last(), Is.LessThan(1080));
            Assert.That(dialog.Skip(322), Is.All.EqualTo(1080), "behind the dialog");
            var view = Play(1.5, Load, 340, view: t => t > 320 ? 1 : 0).Lines;
            Assert.That(view.Skip(323), Is.All.EqualTo(1080), "2 s after V");
        }

        /// <summary>A card near its limit: one direction of view fits, the other does not (T-502). It swung every few seconds.</summary>
        [Test]
        public void ACardNearItsLimitDoesNotSwing([Values(6, 10, 15, 25)] int every)
        {
            var (_, tries, changes) = Play(11.5, t => t % (2 * every) < every ? 1 : 18.5 / 11.5, 600);
            Assert.That(changes, Is.LessThan(12), "the waits after a failed step up: 60, 120, 240 and 300 s");
            Assert.That(tries, Is.LessThan(60));
        }

        // How often 4.0.0 changed the resolution in 10 minutes, for views that alternate every 6, 10, 15, 25, 35, 45, 60 and 90 s: calculated with its own classes.
        private static int[] Before(double fullMs, double hardMs, double gpuClock) =>
            gpuClock == 0 ? (fullMs < 9 ? new[] { 99, 59, 39, 23, 17, 13, 9, 5 } : new[] { 9, 9, 9, 9, 17, 9, 9, 5 })
            : hardMs < 20 ? new[] { 5, 5, 5, 5, 17, 13, 9, 6 }
            : fullMs < 5 ? new[] { 11, 11, 11, 11, 21, 17, 13, 8 } : new[] { 12, 12, 12, 12, 20, 16, 13, 9 };

        /// <summary>
        /// Two directions of view, of which one is too much for the card (T-507): never more changes than in 4.0.0, for easy views from 3 ms on, and clearly fewer where it swung. The first version of
        /// 4.0.1 was tested from 9 ms on only, and went from 5 to 99 changes below.
        /// </summary>
        [Test]
        public void TwoDirectionsOfViewChangeTheResolutionNoMoreThanBefore([Values(6, 10, 15, 25, 35, 45, 60, 90)] int every, [Values(3, 5, 6, 7.5, 8.3, 9, 10, 11.5)] double fullMs,
            [Values(17, 18.5, 22)] double hardMs, [Values(0, 1)] double gpuClock)
        {
            var (lines, _, changes) = Play(fullMs, t => t % (2 * every) < every ? 1 : hardMs / fullMs, 600, gpuClock);
            var before = Before(fullMs, hardMs, gpuClock)[Array.IndexOf(new[] { 6, 10, 15, 25, 35, 45, 60, 90 }, every)];
            Assert.That(changes, Is.LessThanOrEqualTo(before));
            if (fullMs < 5)
            {
                return; // so fast a card is never held back: what slows it down is other work on the computer
            }
            Assert.That(changes, Is.LessThanOrEqualTo(gpuClock == 0 ? (every == 35 ? 17 : 9) : hardMs < 20 ? 7 : 13));
            var late = Enumerable.Range(10, 590).Count(t => t % (2 * every) >= every && hardMs * lines[t] * lines[t] / 1080 / 1080 > 1000 / 60.0);
            Assert.That(late, Is.LessThan(60), "late seconds");
        }

        /// <summary>
        /// T-507's longer waits are for a card near its limit only: a fast one that other work slowed down now and then is sharp again at once. If the work comes back within 30 s twice, version 3's rule
        /// gives the sharp step up for this run, as in 4.0.0: without it such a card swung up to 99 times in 10 minutes.
        /// </summary>
        [Test]
        public void AFastCardWithADriversTimeIsNotHeldBack([Values(40, 70)] int every)
        {
            var (lines, _, _) = Play(2.7, t => t % every > every - 3 ? 22 / 2.7 : 1, 600, 1);
            for (var t = 0; t < lines.Count; t++)
            {
                if (t % every >= 5 && t % every < every - 3)
                {
                    Assert.That(lines[t], Is.EqualTo(1080), $"{t} s");
                }
            }
        }

        /// <summary>T-505: a late frame now and then took the wait for the next try back to its beginning, so the picture stayed coarse.</summary>
        [Test]
        public void ALateFrameNowAndThenDoesNotKeepAFastCardCoarse([Values(1.6, 2, 3, 5, 9)] double every, [Values(5, 20, 30)] int busy, [Values(0, 1)] double gpuClock)
        {
            var last = 0.0;
            bool Hitch(double t)
            {
                var now = t - last >= every;
                last = now ? t : last;
                return now;
            }
            var (lines, _, _) = Play(1.5, t => t > 10 && t < 10 + busy ? 25 : 1, 200, gpuClock, hitch: Hitch);
            Assert.That(lines.Skip(10).Min(), Is.LessThan(1080), "it was coarse");
            Assert.That(lines.Skip(10 + busy + 60), Is.All.EqualTo(1080), "sharp again within a minute");
        }

        /// <summary>
        /// T-506: a driver that tells its time only now and then: in one frame of many, in some seconds, or no more after the first ones. It is judged as if it told it always,
        /// or never; a second without a time was taken for a driver without a clock, and one time for a driver with one.
        /// </summary>
        [Test]
        public void ADriverThatTellsItsTimeNowAndThenNeitherSwingsNorStaysCoarse([Values] Gaps gaps)
        {
            var (frames, chance) = (0, new Random(3));
            bool Told(double t) => gaps switch
            {
                Gaps.OneFrameInTen => frames++ % 10 == 0,
                Gaps.OneFrameInNinety => frames++ % 90 == 0,
                Gaps.OneFrameInAThousand => frames++ % 1000 == 0,
                Gaps.EverySecondSecond => t % 2 < 1,
                Gaps.OneSecondInSeven => t % 7 < 1,
                Gaps.NoMore => t < 4,
                Gaps.LateInTheRun => t > 60,
                _ => chance.Next(40) == 0,
            };
            Assert.That(Play(1.5, _ => 1, 120, 1, told: Told).Lines, Is.All.EqualTo(1080), "a fast card");
            var (busy, _, some) = Play(1.5, t => t > 10 && t < 20 ? 25 : 1, 200, 1, told: Told);
            Assert.That(busy.Skip(20 + 30), Is.All.EqualTo(1080), "and after other work");
            Assert.That(some, Is.LessThan(8));
            foreach (var slow in new double[] { 18, 22, 30 })
            {
                var (lines, _, changes) = Play(slow, _ => 1, 600, 1, told: Told);
                Assert.That(lines.FindIndex(l => l < 1080), Is.InRange(1, 14), $"{slow} ms: a slow card");
                Assert.That(lines.Skip(30).Distinct().Count(), Is.EqualTo(1), $"{slow} ms: it does not swing");
                Assert.That(slow * Math.Pow(lines[^1] / 1080, 2) <= 1000 / 60.0 || lines[^1] == 720, $"{slow} ms: even, or as coarse as allowed");
                Assert.That(changes, Is.LessThan(5));
            }
            Assert.That(Play(11.5, t => t % 70 < 35 ? 1 : 18.5 / 11.5, 600, 1, told: Told).Changes, Is.LessThanOrEqualTo(17), "near the limit: no more than a driver without a clock");
        }

        public enum Gaps { OneFrameInTen, OneFrameInNinety, OneFrameInAThousand, OneInForty, EverySecondSecond, OneSecondInSeven, NoMore, LateInTheRun }

        /// <summary>T-503, the half that is solved: if the driver tells the time, it holds the panels too, and they count.</summary>
        [Test]
        public void WithADriversTimeThePanelsCount()
        {
            var (lines, _, changes) = Play(11, _ => 1, 600, 1, panels: 8);
            Assert.That(11 * Math.Pow(lines[^1] / 1080, 2) + 8, Is.LessThanOrEqualTo(1000 / 60.0));
            Assert.That(changes, Is.LessThan(5));
        }

        /// <summary>Late for a reason that fewer pixels do not help: the card is fast, so the picture stays sharp. Without a driver's time, panels that are too much count as such a reason: open, T-503.</summary>
        [Test]
        public void ASlowComputerWithAFastCardStaysSharp()
        {
            Assert.That(Play(1.5, _ => 1, 600, panels: 20).Lines, Is.All.EqualTo(1080));
        }

        /// <summary>Where no frame can be drawn beside the window it goes as in version 3, a step at a time.</summary>
        [Test]
        public void WithoutAMeasurementTheLateFramesDecide()
        {
            var picture = new PictureScale();
            picture.Start(1080, 1, 1080);
            var (low, t) = (1.0, 0.0);
            for (; t < 240; t += (t < 10 ? 2 : 1) / 60.0)
            {
                picture.Frame((t < 10 ? 2 : 1) * 1000 / 60.0, 0, true, () => 0);
                low = Math.Min(low, picture.Scale);
            }
            Assert.That(low, Is.LessThan(1));
            Assert.That(picture.Scale, Is.EqualTo(1), "and up again");
        }

        [Test]
        public void TheProbeWaitsForEvenPlayAndGetsRarer()
        {
            var probe = new PictureProbe();
            double Until(double limit, Func<double, double> frame, bool calm = true)
            {
                for (var t = 0.0; t < limit;)
                {
                    var ms = frame(t);
                    t += ms / 1000;
                    if (probe.Due(ms, 1000 / 60.0, calm))
                    {
                        return t;
                    }
                }
                return -1;
            }
            Assert.That(Until(60, _ => 1000 / 60.0, false), Is.EqualTo(-1), "a dialog, loading or a step up that just failed");
            Assert.That(Until(60, t => t % 1 < 0.02 ? 40 : 1000 / 60.0), Is.EqualTo(-1), "a late frame every second");
            probe.Reset();
            foreach (var wait in PictureProbe.WaitsS)
            {
                Assert.That(Until(400, _ => 1000 / 60.0), Is.EqualTo(wait).Within(0.05));
            }
            Assert.That(Until(400, _ => 1000 / 60.0), Is.EqualTo(PictureProbe.WaitsS[^1]).Within(0.05), "again and again");
            probe.Early();
            Assert.That(Until(400, _ => 1000 / 60.0), Is.EqualTo(PictureProbe.WaitsS[0]).Within(0.05), "another view");
            Assert.That(Until(400, _ => 1000 / 60.0), Is.EqualTo(PictureProbe.WaitsS[^1]).Within(0.05), "one try");
            probe.Reset();
            Assert.That(Until(60, _ => 1000 / 60.0), Is.EqualTo(PictureProbe.WaitsS[0]).Within(0.05));
        }

        /// <summary>A frame that was fast alone, but play is not: down again, and no second try for a minute.</summary>
        [Test]
        public void ASharpPictureThatWasTooMuchIsTakenBackAndNotTriedAgainSoon()
        {
            var picture = new PictureScale();
            picture.Start(1080, 1, 720);
            for (var i = 0; i < 61; i++)
            {
                picture.Frame(1000 / 60.0, 0, true);
            }
            Assert.That(picture.Sharpen(3), Is.True);
            var t = 0.0;
            for (; picture.Scale == 1 && t < 10; t += 1 / 30.0)
            {
                picture.Frame(1000 / 30.0, 0, true); // every frame is late
            }
            Assert.That(t, Is.LessThan(4));
            for (; t < 50; t += 1 / 60.0)
            {
                picture.Frame(1000 / 60.0, 0, true);
                Assert.That(picture.MaySharpen, Is.False);
                Assert.That(picture.Sharpen(3), Is.False);
                Assert.That(picture.Scale, Is.LessThan(1));
            }
        }

        [Test]
        public void ThePictureHas720LinesToFullResolution()
        {
            var picture = new PictureScale();
            picture.Start(1080, 1, null);
            Assert.That((picture.Steps[0], picture.Steps[^1] * 1080), Is.EqualTo((1.0, 720.0)));
            Assert.That(picture.Scale, Is.EqualTo(picture.Steps[^1]), "smooth first, then sharper");
            Assert.That(Enum.GetValues<PictureResolution>().Select(PictureScale.Of), Is.EqualTo(new double?[] { null, 1, 0.8, 2.0 / 3 }));
        }

        [Test]
        public void TheLogSaysTheSameAsVersion3()
        {
            var (ours, theirs, chance) = (new PlayStats(), new V3.PlayStats(), new Random(2));
            var (moments, theirMoments) = (new PlayMoments(), new V3.PlayMoments());
            Assert.That(ours.Line("run", 1920, 1080, "automatic", "medium"), Is.EqualTo(theirs.Line("run", 1920, 1080, "automatic", "medium")));
            for (var i = 0; i < 20000; i++)
            {
                var ms = chance.Next(300) == 0 ? 20 + 200 * chance.NextDouble() : 10 + 8 * chance.NextDouble();
                var (play, dying, lines, quality) = (i % 2500 > 200, i % 4000 is > 3000 and < 3200, i % 7000 > 3500 ? 864 : 720, i > 15000 ? 2 : 1);
                var tool = (i / 1700 % 3) switch { 0 => null, 1 => "detector", _ => "earthing" };
                var garbage = i / 777;
                var moment = moments.Of(ms, play, dying, lines, quality, garbage);
                var theirMoment = theirMoments.Of(ms, play, dying, lines, quality, garbage);
                Assert.That((int)moment, Is.EqualTo((int)theirMoment));
                Assert.That(PlayMoments.Words(moment), Is.EqualTo(V3.PlayMoments.Words(theirMoment)));
                ours.Add(ms, play, tool, lines, 1000 / 60.0, moment);
                theirs.Add(ms, play, tool, lines, 1000 / 60.0, theirMoment);
                if (i % 1000 == 999)
                {
                    Assert.That(ours.Line("run", 1920, 1080, "automatic", "high"), Is.EqualTo(theirs.Line("run", 1920, 1080, "automatic", "high")));
                }
            }
            Assert.That(ours.Line("quit", 1920, 1080, "fixed", "low"), Does.StartWith("[Display] quit: window 1920x1080, 3D 1280x720 to 1536x864 (fixed), quality low; "));
            ours.Reset();
            Assert.That(ours.Line("quit", 1, 1, "fixed", "low"), Is.EqualTo("[Display] quit: no play measured"));
        }

        /// <summary>T-457: the features that the benchmark turns off have version 3's names and combinations.</summary>
        [Test]
        public void TheBenchmarkTurnsOffWhatVersion3Does()
        {
            Assert.That(BenchmarkPlan.Features, Is.SubsetOf(V3.BenchmarkPlan.Features).And.SupersetOf(new[] { "ash", "storm", "heat", "weather" }));
            foreach (var off in new[] { null, "", "ash", "ash,heat", "ash+weather,storm" })
            {
                Assert.That(BenchmarkPlan.Combinations(off), Is.EqualTo(V3.BenchmarkPlan.Combinations(off)), off);
            }
            Assert.That(BenchmarkPlan.Combinations("all").Select(c => c.Single()), Is.EqualTo(BenchmarkPlan.Features));
            Assert.That(BenchmarkPlan.SizeOf(new[] { "game", "-batchmode", "--benchmark" }), Is.EqualTo((1920, 1080)), "Unity's own screen would be 640 x 480");
            Assert.That(BenchmarkPlan.SizeOf(new[] { "-screen-width", "2560", "-screen-height", "1440" }), Is.EqualTo((2560, 1440)));
            Assert.That(() => BenchmarkPlan.SizeOf(new[] { "-screen-width", "wide" }), Throws.ArgumentException);
            Assert.That(BenchmarkPlan.SizeWarning((1920, 1080), (1920, 1080)), Is.Null);
            Assert.That(BenchmarkPlan.SizeWarning((1920, 1080), (640, 480)), Does.Contain("640x480").And.Contain("1920x1080"));
            Assert.That(() => BenchmarkPlan.Combinations("ash,rain"), Throws.ArgumentException.With.Message.Contains("--off=rain"));
        }

        [Test]
        public void TheBenchmarkSaysTheSameAsVersion3()
        {
            var times = Enumerable.Range(1, 900).Select(i => i % 100 == 0 ? 60.0 + i / 100 : 10 + i % 7).ToList();
            Assert.That(FrameTimes.Summary(times), Is.EqualTo(V3.FrameTimes.Summary(times)));
            Assert.That(FrameTimes.Hitches(times), Is.EqualTo(V3.BenchmarkPlan.Hitches(times)).And.Contains("and 3 more"));
            Assert.That(FrameTimes.Worst(new[] { 10.0, 90, 200, 10 }), Is.EqualTo("200 ms at 0.3 s"));
            Assert.That(FrameTimes.Worst(new double[0]), Is.EqualTo("0 ms at 0.0 s"));
            Assert.That((FrameTimes.Summary(new double[0]), FrameTimes.Hitches(new double[0])), Is.EqualTo(("no frames", "none")));
        }

        [Test]
        public void AFrameAllocatesNothing()
        {
            var (stats, picture, moments, automatic) = (new PlayStats(), new PictureScale(), new PlayMoments(), new AutomaticPicture());
            Func<double> full = () => 20;
            automatic.Fit(1080, 1, 60);
            picture.Start(1080, 1, 1080);
            void Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    stats.Add(16, true, "detector", 720, 16.7, moments.Of(16, true, false, 720, 1, 0));
                    picture.Frame(16, 20, true);
                    automatic.Frame(i % 3 == 0 ? 34 : 16, 0, true, false, false, 0, full);
                }
            }
            Frames(1000);
            var before = GC.GetAllocatedBytesForCurrentThread();
            Frames(10000);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
