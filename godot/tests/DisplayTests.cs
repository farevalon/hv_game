#nullable enable

using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-394: the automatic resolution of the 3D picture and the frame times of normal play.</summary>
public class DisplayTests
{
    /// <summary>A computer: GPU time for the full window's pixels and a fixed part, CPU time, ms; a display with vertical sync at 60 Hz or none.</summary>
    private sealed record Computer(double FullGpuMs, double FixedMs, double CpuMs, bool VSync = true, bool Measures = true)
    {
        public (double Ms, double Gpu) Frame(double scale)
        {
            var gpu = FixedMs + FullGpuMs * scale * scale;
            var ms = Math.Max(gpu, CpuMs);
            return (VSync ? Math.Ceiling(ms / (1000 / 60.0) - 1e-6) * 1000 / 60 : ms, Measures ? gpu : 0);
        }
    }

    private static List<(double At, double Scale)> Play(PictureScale picture, Computer pc, double seconds, Func<double, bool>? playing = null)
    {
        var changes = new List<(double, double)>();
        for (var t = 0.0; t < seconds;)
        {
            var (ms, gpu) = pc.Frame(picture.Scale);
            t += ms / 1000;
            if (picture.Frame(ms, gpu, playing?.Invoke(t) ?? true))
            {
                changes.Add((t, picture.Scale));
            }
        }
        return changes;
    }

    private static PictureScale At(int lines, double quality = 1, int? last = null)
    {
        var picture = new PictureScale();
        picture.Start(lines, quality, last);
        return picture;
    }

    [TestCase(720, 1.0, 720)]
    [TestCase(1080, 1.0, 720)]
    [TestCase(1440, 1.0, 720)]
    [TestCase(2160, 1.0, 720)]
    [TestCase(600, 1.0, 600)] // never more than the window has
    [TestCase(1080, 0.7, 504)] // low quality, as before
    public void TheStepsGoFromTheWindowDownToTheLimit(int window, double quality, int least)
    {
        var picture = At(window, quality);
        Assert.That(picture.Steps[0], Is.EqualTo(1));
        Assert.That(picture.Steps, Is.Ordered.Descending);
        Assert.That(picture.Steps[^1] * window, Is.EqualTo(least).Within(1));
        Assert.That(picture.Scale, Is.EqualTo(picture.Steps[^1]), "smooth first, then sharper");
    }

    [Test]
    public void ItBeginsWithThePictureThatRanWell()
    {
        Assert.That(At(1080, last: 864).Scale, Is.EqualTo(0.8));
        Assert.That(At(1080, last: 1080).Scale, Is.EqualTo(1));
        Assert.That(At(720, last: 864).Scale, Is.EqualTo(1));
        Assert.That(At(1080, last: 100).Scale, Is.EqualTo(2 / 3.0).Within(1e-9));
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void AFastComputerGetsTheWindowsResolution(bool vsync, bool measures)
    {
        var picture = At(1080);
        var changes = Play(picture, new Computer(8, 1, 4, vsync, measures), 120);
        Assert.That(picture.Scale, Is.EqualTo(1));
        Assert.That(changes, Has.Count.EqualTo(picture.Steps.Count - 1));
        Assert.That(changes.Zip(changes.Skip(1), (a, b) => b.At - a.At), Is.All.GreaterThanOrEqualTo(PictureScale.RaiseAfterS));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ASlowComputerStaysAtTheLimit(bool measures)
    {
        var picture = At(1080, last: 1080);
        var changes = Play(picture, new Computer(70, 4, 8, Measures: measures), 60); // about 35 ms at 720 lines
        Assert.That(picture.Scale, Is.EqualTo(picture.Steps[^1]));
        Assert.That(changes.Zip(changes.Skip(1), (a, b) => b.At - a.At), Is.All.GreaterThanOrEqualTo(PictureScale.LowerAfterS - 0.001));
        Assert.That(changes[^1].At, Is.LessThan(8), "soon");
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void InBetweenItSettlesAndKeepsTheFrameRate(bool vsync, bool measures)
    {
        var pc = new Computer(18, 2, 6, vsync, measures); // 20 ms at 1080 lines, 10 ms at 720
        foreach (var last in new int?[] { null, 1080 })
        {
            var picture = At(1080, last: last);
            Play(picture, pc, 120);
            var later = Play(picture, pc, 600);
            Assert.That(pc.Frame(picture.Scale).Ms, Is.LessThanOrEqualTo(1.01 * picture.FrameMs));
            Assert.That(later, Has.Count.LessThanOrEqualTo(measures ? 0 : 4), "it does not swing"); // unmeasured: two tries, up and down
            Assert.That(Play(picture, pc, 1200), Is.Empty, "a step that failed twice is not tried again");
        }
    }

    [Test]
    public void AStepThatFailedTwiceIsLeftAlone()
    {
        var pc = new Computer(18, 2, 6, Measures: false);
        var picture = At(1080);
        Play(picture, pc, 600);
        var settled = picture.Scale;
        picture.Start(720, 1, 720); // F11: a window, and back
        picture.Start(1080, 1, (int)(1080 * settled));
        Assert.That(Play(picture, pc, 600), Is.Empty, "the same session");
        picture.ForgetFailures(); // another quality
        Assert.That(Play(picture, pc, 600), Is.Not.Empty);
    }

    [TestCase(1920, 1080, 1280, 720, 1.5)]
    [TestCase(1280, 720, 1280, 720, 1)]
    [TestCase(800, 600, 800, 600, 1)]
    [TestCase(640, 480, 640, 480, 1)]
    [TestCase(1000, 1000, 1000, 720, 1)]
    [TestCase(1920, 600, 1280, 600, 1)]
    [TestCase(1080, 1920, 1080, 720, 1)]
    [TestCase(3840, 2160, 1280, 720, 3)]
    public void TextsAreNeverDrawnSmallerThanTheirSize(int width, int height, int baseWidth, int baseHeight, double scale)
    {
        var (w, h) = PanelLayout.Base(width, height);
        Assert.That((w, h), Is.EqualTo((baseWidth, baseHeight)));
        Assert.That(Math.Min((double)width / w, (double)height / h), Is.EqualTo(scale)); // aspect "expand"
    }

    [Test]
    public void FewerPixelsAreNoCureForASlowProcessor()
    {
        var picture = At(1080, last: 1080);
        Assert.That(Play(picture, new Computer(6, 1, 40), 60), Is.Empty);
        Assert.That(picture.Scale, Is.EqualTo(1));
    }

    [Test]
    public void NothingChangesOutsidePlay()
    {
        var picture = At(1080, last: 1080);
        Assert.That(Play(picture, new Computer(70, 4, 8), 60, _ => false), Is.Empty);
        Assert.That(Play(picture, new Computer(70, 4, 8), 60, t => t % 2 < 1), Is.Empty, "one second of play is no measurement");
    }

    [Test]
    public void OneHitchChangesNothing()
    {
        var picture = At(1080, last: 1080);
        for (var i = 0; i < 3000; i++)
        {
            Assert.That(picture.Frame(i % 300 == 200 ? 400 : 16.7, 15.5, true), Is.False);
        }
    }

    /// <summary>T-399: about every eighth frame late, 53 frames a second on average, is the user's jerky picture.</summary>
    [TestCase(8, true)]
    [TestCase(200, false)]
    public void AFewLateFramesAreTooMany(int oneIn, bool goesDown)
    {
        var picture = At(1080, last: 1080);
        var changed = false;
        for (var i = 1; i < 600; i++)
        {
            changed |= picture.Frame(i % oneIn == 0 ? 33.4 : 16.7, 16, true);
        }
        Assert.That(changed, Is.EqualTo(goesDown));
        Assert.That(picture.Scale < 1, Is.EqualTo(goesDown));
    }

    [TestCase(60, 16.67)]
    [TestCase(59.95, 16.68)]
    [TestCase(75, 13.33)]
    [TestCase(120, 16.67)]
    [TestCase(144, 13.89)]
    [TestCase(30, 33.33)]
    [TestCase(-1, 16.67)]
    public void TheFrameTimeFollowsTheScreen(double hertz, double ms) => Assert.That(PictureScale.FrameFor(hertz), Is.EqualTo(ms).Within(0.01));

    [Test]
    public void TheMomentsExplainASlowFrame()
    {
        var moments = new PlayMoments();
        PlayMoment Frame(double ms = 10, bool play = true, bool dying = false, int lines = 720, int quality = 1, int collections = 0) =>
            moments.Of(ms, play, dying, lines, quality, collections);
        Assert.That(Frame(), Is.EqualTo(PlayMoment.Start));
        Frame(PlayMoments.StartS * 1000);
        Assert.That(Frame(), Is.EqualTo(PlayMoment.None));
        Frame(play: false);
        Frame(play: false, quality: 2);
        Assert.That(Frame(quality: 2), Is.EqualTo(PlayMoment.Dialog | PlayMoment.Quality));
        Frame(1000, quality: 2);
        Assert.That(Frame(quality: 2, lines: 777, collections: 1), Is.EqualTo(PlayMoment.Resolution | PlayMoment.Garbage));
        Frame(1000, quality: 2, lines: 777, collections: 1);
        Assert.That(Frame(quality: 2, lines: 777, collections: 1, dying: true), Is.EqualTo(PlayMoment.Death));
        Assert.That(PlayMoments.Words(PlayMoment.Death | PlayMoment.Resolution), Is.EqualTo("3D resolution changed, death sequence"));
        Assert.That(PlayMoments.Words(PlayMoment.None), Is.EqualTo("nothing special"));
    }

    [Test]
    public void TheStatisticsNameTheSlowFramesAndTheToolChanges()
    {
        var stats = new PlayStats();
        void Frames(int n, double ms, string? tool, bool play = true)
        {
            for (var i = 0; i < n; i++)
            {
                stats.Add(ms, play, tool, 720, 1000 / 60.0, ms == 60 ? PlayMoment.Death : PlayMoment.None);
            }
        }
        Frames(1, 10, null);
        Frames(2, 1000, null); // the first two seconds
        Assert.That(stats.Frames, Is.Zero);
        Assert.That(stats.Line("run", 1920, 1080, "automatic", "medium"), Is.EqualTo("[Display] run: no play measured"));
        Frames(980, 10, null);
        Frames(1, 500, null, play: false); // a dialog
        Frames(1, 400, null); // the frame that closed it
        Frames(15, 20, null);
        Frames(1, 35, "detector");
        Frames(1, 30, "detector");
        Frames(100, 10, "detector");
        Frames(1, 60, "detector"); // a second later: not the tool's
        Assert.That(stats.Frames, Is.EqualTo(1098));
        Assert.That(stats.WorstMs, Is.EqualTo(60));
        Assert.That(stats.WorstAfterToolMs, Is.EqualTo(35));
        Assert.That(stats.SlowestPercentMs, Is.EqualTo(20.25));
        Assert.That(stats.Line("run", 1920, 1080, "automatic", "medium"), Is.EqualTo(
            "[Display] run: window 1920x1080, 3D 1280x720 (automatic), quality medium; 97.8 fps, 0.3 % late, 1 % slower than 20.3 ms, worst 60.0 ms at 13 s (death sequence), worst after a tool change 35.0 ms (1098 frames)"));
        stats.Add(10, true, "detector", 864, 1000 / 60.0);
        Assert.That(stats.Line("quit", 1920, 1080, "automatic", "medium"), Does.Contain("3D 1280x720 to 1536x864"));
        stats.Reset();
        Assert.That((stats.Frames, stats.WorstMs, stats.SlowestPercentMs), Is.EqualTo((0, 0.0, 0.0)));
    }

    [Test]
    public void AFrameAllocatesNothing()
    {
        var (stats, picture, moments) = (new PlayStats(), At(1080), new PlayMoments());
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

    [Test]
    public void TheChoicesAreStored()
    {
        var store = new MemorySettingsStore();
        var settings = new UserSettings(store);
        Assert.That((settings.FullScreen, settings.Resolution, settings.AutomaticLines), Is.EqualTo((true, PictureResolution.Automatic, (int?)null)));
        settings.FullScreen = false;
        settings.AutomaticLines = 864;
        foreach (var choice in Enum.GetValues<PictureResolution>())
        {
            settings.Resolution = choice;
            Assert.That(new UserSettings(store).Resolution, Is.EqualTo(choice));
        }
        Assert.That((new UserSettings(store).FullScreen, new UserSettings(store).AutomaticLines), Is.EqualTo((false, (int?)864)));
        store.Set(UserSettings.ResolutionKey, "4k");
        store.Set(UserSettings.AutomaticLinesKey, "-3");
        Assert.That((settings.Resolution, settings.AutomaticLines), Is.EqualTo((PictureResolution.Automatic, (int?)null)));
        Assert.That(StartModel.ResolutionLabels, Has.Length.EqualTo(Enum.GetValues<PictureResolution>().Length));
        Assert.That(PictureScale.Of(PictureResolution.Automatic), Is.Null);
    }
}
