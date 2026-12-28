#nullable enable

using HvGame.Audio;
using HvGame.Rules;
using HvGame.Run;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-297: a run's ambient sounds are main.js's (hum, buzz and the stations' own), and E01's strain is audible.</summary>
    public class AmbientSourcesTests
    {
        private static RunPlan Run(params string[] ids)
        {
            var pool = TestRuns.Pool;
            return RunPlan.For(pool, ids.Select(id => pool.Cases.Single(c => c.Id == id)).ToList(), null, 1);
        }

        private static void Isolate(RunPlan run, int index) => ((ISet<int>)run.Game.Deenergised).Add(index);

        [Test]
        public void C10sPanelHumsUntilTheSupplyIsSwitchedOff()
        {
            var run = Run("C06", "C10");
            var sources = AmbientSources.For(run);
            Assert.That(sources.Select(s => s.Kind), Is.EqualTo(new[] { "transformer", "buzz", "transformer" }),
                "tank, background, C10's panel; LV stations do not buzz");
            var panel = sources[2];
            Assert.That(panel.Level, Is.SameAs(run.Game.Pool.Voltages["lv460"]));
            Assert.That(panel.IsLive(), Is.True);
            Isolate(run, 0);
            Assert.That(panel.IsLive(), Is.True, "another station's isolation does not silence it");
            Isolate(run, 1);
            Assert.That(panel.IsLive(), Is.False);
            Assert.That(sources[0].IsLive() && sources[1].IsLive(), Is.True, "the rest of the site stays live");
        }

        [Test]
        public void C12sLooseJointBuzzesOnTopOfTheStation()
        {
            var run = Run("C12");
            var sources = AmbientSources.For(run);
            Assert.That(sources.Select(s => s.Kind), Is.EqualTo(new[] { "transformer", "buzz", "buzz", "buzz" }));
            var joint = sources[3];
            Assert.That(joint.Level, Is.SameAs(run.Game.Pool.Voltages["hv24"]));
            Assert.That(joint.Box.Max.X - joint.Box.Min.X, Is.LessThan(0.2), "one terminal pad, not the whole disconnector");
            Assert.That(joint.IsLive(), Is.True);
        }

        [Test]
        public void AStationsBuzzStopsWhenItIsIsolated()
        {
            var run = Run("C09");
            var buzz = AmbientSources.For(run)[2];
            Assert.That(buzz.IsLive(), Is.True);
            Isolate(run, 0);
            Assert.That(buzz.IsLive(), Is.False);
        }

        [Test]
        public void TheFansJoinInUnderStrainOnly()
        {
            Assert.That(SoundCues.FanGain("transformer", 1.2, true), Is.EqualTo(1.2));
            Assert.That(SoundCues.FanGain("transformer", 1.2, false), Is.Zero);
            Assert.That(SoundCues.FanGain("buzz", 1, true), Is.Zero);
        }

        [Test]
        public void TheFansAreLowPassedNoiseThatLoops()
        {
            var fans = SoundSynth.Fans(new Random(1));
            Assert.That(fans, Has.Length.EqualTo(2 * SoundSynth.SampleRate));
            Assert.That(SoundSynth.Peak(fans), Is.InRange(0.005f, 0.05f), "noise at gain 0.05, less what the filter takes");
            var steps = fans.Zip(fans.Skip(1), (a, b) => Math.Abs(b - a)).Max();
            Assert.That(steps, Is.LessThan(SoundSynth.Peak(fans) / 3), "no hiss: high frequencies are filtered out");
            Assert.That(Math.Abs(fans[0] - fans[^1]), Is.LessThanOrEqualTo(steps), "no click where the loop starts again");
        }

        [Test]
        public void TheStrainedHumDoesNotClip()
        {
            var random = new Random(1);
            var strained = SoundCues.StrainFactor * (SoundSynth.Peak(SoundSynth.Hum()) + SoundSynth.Peak(SoundSynth.Fans(random)));
            var others = SoundSynth.Peak(SoundSynth.Buzz(random)) + SoundSynth.Peak(SoundBank.Siren(SoundBank.SirenPeriodSeconds));
            Assert.That(strained + others, Is.LessThan(1), "at the tank, with a buzz at full gain and the siren");
        }
    }
}
