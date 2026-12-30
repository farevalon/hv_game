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

        /// <summary>A driver without a clock: one frame at full size, measured before play, says where to begin.</summary>
        [TestCase(2.7, 60, null, 1080)] // the maintainer's card: 370 fps
        [TestCase(8.3, 60, null, 1080)]
        [TestCase(8.5, 60, null, 972)]
        [TestCase(12, 60, null, 864)]
        [TestCase(8, 144, null, 972)] // 72 fps on a fast screen
        [TestCase(40, 60, null, 720)] // as before: the lowest step, then up by guesses
        [TestCase(40, 60, 864, 864)] // never down
        [TestCase(0, 60, null, 720)]
        [TestCase(double.NaN, 60, null, 720)]
        public void WithoutTheGpusTimeAMeasuredFrameSaysWhereToBegin(double fullMs, double hertz, int? last, double lines)
        {
            var picture = new PictureScale();
            picture.Start(1080, 1, last, hertz);
            var before = picture.Scale;
            var changed = picture.Begin(fullMs);
            Assert.That(picture.Scale * 1080, Is.EqualTo(lines).Within(0.1));
            Assert.That(changed, Is.EqualTo(picture.Scale != before));
        }

        [Test]
        public void ABeginningThatWasTooSharpIsTakenBackAndNotTriedAgainSoon()
        {
            var picture = new PictureScale();
            picture.Start(1080, 1, null);
            Assert.That(picture.Begin(3), Is.True);
            var t = 0.0;
            for (; picture.Scale == 1 && t < 10; t += 1 / 30.0)
            {
                picture.Frame(1000 / 30.0, 0, true); // every frame is late
            }
            Assert.That(t, Is.LessThan(4));
            for (; t < 50; t += 1 / 60.0)
            {
                picture.Frame(1000 / 60.0, 0, true);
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
            var (stats, picture, moments) = (new PlayStats(), new PictureScale(), new PlayMoments());
            picture.Start(1080, 1, 1080);
            void Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    stats.Add(16, true, "detector", 720, 16.7, moments.Of(16, true, false, 720, 1, 0));
                    picture.Frame(16, 20, true);
                }
            }
            Frames(1000);
            var before = GC.GetAllocatedBytesForCurrentThread();
            Frames(10000);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }
    }
}
