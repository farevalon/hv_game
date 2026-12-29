#nullable enable

using HvGame.Game;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;
using GodotRun = HvGame.Run.RunPlan;
using Three = HvGame.Audio;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-417: a run on the scene data sounds as version 3 does.</summary>
    public class SoundTests
    {
        private static IEnumerable<TestCaseData> Runs() => Enumerable.Range(0, GamePool.Cases.Count).Select(start =>
            new TestCaseData(Enumerable.Range(start, 5).Select(i => GamePool.Cases[i % GamePool.Cases.Count]).ToList(),
                GamePool.Emergencies[start % GamePool.Emergencies.Count]).SetArgDisplayNames($"from {GamePool.Cases[start].Id}"));

        [TestCaseSource(nameof(Runs))]
        public void ARunHasVersion3sSoundsAtTheirPlaces(List<Case> cases, Emergency emergency)
        {
            var plan = RunPlan.For(GamePool, cases, emergency, 7, Scene);
            var other = GodotRun.For(GamePool, cases, emergency, 7);
            var (here, there) = (AmbientSounds.For(plan), Three.AmbientSources.For(other));
            Assert.That(here.Select(s => (s.Kind, s.Level.Label)), Is.EqualTo(there.Select(s => (s.Kind, s.Level.Label))));
            for (var i = 0; i < here.Count; i++)
            {
                double[] Of(Box b) => new[] { b.Min.X, b.Min.Y, b.Min.Z, b.Max.X, b.Max.Y, b.Max.Z };
                Assert.That(Of(here[i].Box), Is.EqualTo(Of(there[i].Box)).Within(2 * Near), $"{here[i].Kind} {i}");
            }
            Assert.That(here.Count(s => s.Kind == AmbientSounds.Transformer), Is.EqualTo(cases.Any(c => c.Id == "C10") ? 2 : 1));
            for (var station = 0; station < plan.Game.Cases.Count; station++)
            {
                ((ISet<int>)plan.Game.Deenergised).Add(station);
                ((ISet<int>)other.Game.Deenergised).Add(station);
                Assert.That(here.Select(s => s.IsLive()), Is.EqualTo(there.Select(s => s.IsLive())), $"station {station} isolated");
            }
        }

        [Test]
        public void EveryEventSoundsAsInVersion3()
        {
            var overheat = GamePool.Emergencies.First(e => e.Effect == "overheat");
            var smoke = GamePool.Emergencies.First(e => e.Effect != "overheat");
            var events = new List<GameEvent>
            {
                new("sound", new object?[] { "zap" }), new("sound", new object?[] { "warning" }), new("burned", new object?[] { null }), new("held", new object?[] { "x" }),
                new("climb", new object?[] { null }), new("outage", new object?[] { null }), new("finished", Array.Empty<object?>()),
                new("emergency", new object?[] { overheat }), new("emergency", new object?[] { smoke }), new("caseDone", new object?[] { smoke }),
                new("caseDone", new object?[] { GamePool.Cases[0] }), new("say", new object?[] { "x" }), new("electrocuted", new object?[] { null }),
            };
            events.AddRange(AllCases.SelectMany(c => c.Steps).Select(s => s is InteractStep i ? i.Target : s is UseStep u ? u.Target : null).OfType<string>().Distinct()
                .Select(target => new GameEvent("effect", new object?[] { 0, target })));
            foreach (var e in events)
            {
                var (here, there) = (SoundCues.For(e), Three.SoundCues.For(e));
                Assert.That((here.Siren, here.Strain, here.Silence), Is.EqualTo((there.Siren, there.Strain, there.Silence)), e.Name);
                Assert.That(here.Play, Is.EqualTo(there.Play), e.Name);
                Assert.That(here.Play.Count == 0 && here.Siren == null || SoundCues.Events.Contains(e.Name), e.Name);
            }
            Assert.That(SoundCues.For(events[2]).Play, Is.EqualTo(new[] { "whoosh" }));
        }

        [Test]
        public void TheSoundsAreVersion3s()
        {
            foreach (var name in Three.SoundBank.Names)
            {
                Assert.That(SoundBank.Render(name), Is.EqualTo(Three.SoundBank.Render(name)), name);
            }
            Assert.That(Three.SoundBank.Names, Is.EqualTo(SoundBank.Names.Append(SoundBank.Whoosh)));
            Assert.That(SoundSynth.Fans(new Random(1)), Is.EqualTo(Three.SoundSynth.Fans(new Random(1))));
            Assert.That(AmbientSounds.StrainFactor, Is.EqualTo(Three.SoundCues.StrainFactor));
            var loudest = AmbientSounds.StrainFactor * SoundSynth.Peak(SoundSynth.Hum());
            Assert.That(loudest, Is.LessThan(1), "the hum recorded as loud as under strain is not cut off");
        }

        [Test]
        public void ASoundIsAsLoudAsInVersion3([Values] bool strain)
        {
            var plan = RunPlan.For(GamePool, GamePool.Cases.Take(5).ToList(), null, 7, Scene);
            foreach (var sound in AmbientSounds.For(plan))
            {
                for (var d = 0.0; d < 10; d += 0.1)
                {
                    Assert.That(AmbientSounds.Gain(sound, d, true, strain), Is.EqualTo(Three.SoundCues.AmbientGain(sound.Kind, d, sound.Level, true, strain)));
                }
                Assert.That(AmbientSounds.Gain(sound, 0, false, strain), Is.Zero);
            }
        }

        /// <summary>A sound at the right-hand side in Unity's axes comes from the right, as in version 3, whichever way the player looks.</summary>
        [Test]
        public void TheEarsAreOnTheRightSides()
        {
            var plan = RunPlan.For(GamePool, GamePool.Cases.Take(5).ToList(), null, 7, Scene);
            foreach (var sound in AmbientSounds.For(plan))
            {
                var place = SceneAxes.Point(new Point3((sound.Box.Min.X + sound.Box.Max.X) / 2, 0, (sound.Box.Min.Z + sound.Box.Max.Z) / 2));
                for (var heading = 0.0; heading < 6.28; heading += 0.3)
                {
                    var (rx, rz) = (Math.Cos(heading), -Math.Sin(heading)); // Unity: the right of someone who looks along (sin, cos)
                    var pan = AmbientSounds.Pan(sound, 1, 6, plan.Axes.Ground(rx, rz));
                    var (ux, uz) = plan.Axes.Ground(1, 6);
                    var side = (place.X - ux) * rx + (place.Z - uz) * rz;
                    Assert.That(pan * side, Is.GreaterThanOrEqualTo(0), $"{sound.Kind}, heading {heading:0.0}");
                    Assert.That(Math.Abs(pan) > 0.01, Is.EqualTo(Math.Abs(side) > 0.0125 * Math.Max(0.5, Math.Sqrt(Math.Pow(place.X - ux, 2) + Math.Pow(place.Z - uz, 2)))));
                }
            }
        }
    }
}
