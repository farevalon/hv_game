#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>T-418: the start screen's texts, the typed seed and the stored settings.</summary>
    public class StartTests
    {
        [Test]
        public void OnlyTheDesktopVersionNamesTheStationsThatAreNotBuilt()
        {
            Assert.That(StartModel.UnbuiltLine(new[] { "C04", "C09" }, desktop: true), Does.StartWith("Not built in this version yet: C04, C09."));
            Assert.That(StartModel.UnbuiltLine(new[] { "C04", "C09" }, desktop: false), Is.Empty, "version 2 looks as it was released");
            Assert.That(StartModel.UnbuiltLine(Array.Empty<string>(), desktop: true), Is.Empty);
        }

        [Test]
        public void EveryReleaseAndTheWholePoolCanBeChosen()
        {
            var releases = StartModel.Releases(TestRuns.Pool);
            Assert.That(releases[0], Is.EqualTo(("v2.0", "Release v2.0")));
            Assert.That(releases[releases.Count - 1], Is.EqualTo(("", $"All {TestRuns.Pool.Cases.Count} cases")));
            foreach (var (name, _) in releases)
            {
                var options = RunOptions.FromUrl(RunOptions.FromUrl("?release=v2.0", () => 1, desktop: true).QueryFor(35, name), () => 1, desktop: true);
                Assert.That((options.Seed, options.Release, options.WholePool), Is.EqualTo((35L, name, name.Length == 0)));
                Assert.That(StartModel.Of(TestRuns.Pool, 35, options.WholePool ? null : options.Release).Cases, Has.Count.EqualTo(5));
            }
        }

        [TestCase("42", 42L)]
        [TestCase(" 0 ", 0L)]
        [TestCase("4294967295", 4294967295L)]
        [TestCase("4294967296", null)]
        [TestCase("-1", null)]
        [TestCase("1e3", null)]
        [TestCase("", null)]
        public void ATypedSeedIsAWholeNumberOrRefused(string text, long? seed) => Assert.That(StartModel.ParseSeed(text), Is.EqualTo(seed));

        [Test]
        public void SettingsAreStoredUnderTheirKeysAndReadBack()
        {
            var store = new MemorySettingsStore();
            var settings = new UserSettings(store);
            Assert.That((settings.View, settings.Quality, settings.Resolution, settings.FullScreen, settings.Sound, settings.ReduceFlash),
                Is.EqualTo((ViewMode.Third, QualityLevel.Medium, PictureResolution.Automatic, true, true, false)));
            settings.View = ViewMode.First;
            settings.Quality = QualityLevel.High;
            settings.Resolution = PictureResolution.P67;
            settings.ReduceFlash = true;
            settings.Sound = false;
            var again = new UserSettings(store);
            Assert.That((again.View, again.Quality, again.Resolution, again.ReduceFlash, again.Sound),
                Is.EqualTo((ViewMode.First, QualityLevel.High, PictureResolution.P67, true, false)));
        }

        [Test]
        public void TheRemoteMouseFollowsTheGuessUntilItIsChosen()
        {
            var settings = new UserSettings(new MemorySettingsStore()) { RemoteLikely = true };
            Assert.That(settings.RemoteMouse);
            settings.RemoteMouse = false;
            Assert.That(settings.RemoteMouse, Is.False);
        }

        private sealed class Target : IGraphicsTarget
        {
            public (QualityLevel, PictureResolution)? Got { get; private set; }

            public void Apply(QualityLevel quality, PictureResolution resolution) => Got = (quality, resolution);
        }

        [Test]
        public void TheGraphicsChoiceReachesTheRenderer()
        {
            var target = new Target();
            GraphicsChoice.Target = target;
            try
            {
                GraphicsChoice.Apply(new UserSettings(new MemorySettingsStore()) { Quality = QualityLevel.Low, Resolution = PictureResolution.P80 });
            }
            finally
            {
                GraphicsChoice.Target = null;
            }
            Assert.That(target.Got, Is.EqualTo((QualityLevel.Low, PictureResolution.P80)));
        }
    }
}
