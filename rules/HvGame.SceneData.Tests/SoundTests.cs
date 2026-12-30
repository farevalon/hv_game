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

        /// <summary>T-471: version 3's tests (<c>WeatherSoundTests</c>) then hold for these, too: no seam, nothing like thunder, a buzz or an alarm.</summary>
        [Test]
        public void WeatherAndStepsAreVersion3s()
        {
            Assert.That(WeatherSounds.Names, Is.EqualTo(Three.WeatherSounds.Names));
            foreach (var name in WeatherSounds.Names)
            {
                Assert.That(WeatherSounds.Render(name).AsSpan().SequenceEqual(Three.WeatherSounds.Render(name)), name);
            }
            Assert.That(StepSounds.Grounds, Is.EqualTo(Three.StepSounds.Grounds));
            Assert.That((StepSounds.Variants, StepClock.LiftedM, StepClock.LandedM), Is.EqualTo((Three.StepSounds.Variants, Three.StepClock.LiftedM, Three.StepClock.LandedM)));
            Assert.That(WeatherAmbience.StepLevel, Is.EqualTo(Three.WeatherAmbience.StepLevel));
            foreach (var ground in StepSounds.Grounds)
            {
                var loudest = Enumerable.Range(0, StepSounds.Variants).Max(v => HvGame.GodotTests.EarLevel.Loudest(StepSounds.Render(ground, v))) * StepSounds.Gain(ground);
                Assert.That(loudest, Is.EqualTo(WeatherAmbience.StepLevel).Within(5).Percent, $"{ground}: heard in every weather (T-473)");
                Assert.That(StepSounds.Gain(ground), Is.EqualTo(Three.StepSounds.Gain(ground)), ground);
                for (var v = 0; v < StepSounds.Variants; v++)
                {
                    Assert.That(StepSounds.Render(ground, v), Is.EqualTo(Three.StepSounds.Render(ground, v)), ground);
                }
            }
        }

        [Test]
        public void TheWeatherIsAsLoudAsInVersion3AndGivesWayAsMuch()
        {
            foreach (var id in GamePool.Weather.Select(w => (string?)w.Id).Append(null))
            {
                var (here, there) = (new WeatherAmbience(id), new Three.WeatherAmbience(id));
                Assert.That(here.Loops, Is.EqualTo(there.Loops), id);
                var random = new Random(471);
                var near = new List<(string Kind, double Gain)>();
                var (stopped, roof, hushed, siren) = (false, 0.0, false, false);
                for (var i = 0; i < 6000; i++)
                {
                    if (i % 90 == 0)
                    {
                        (stopped, roof, hushed, siren) = (random.Next(3) == 0, random.Next(3) / 2.0, random.Next(5) == 0, random.Next(4) == 0);
                        near.Clear();
                        near.Add((AmbientSounds.Transformer, random.NextDouble()));
                        near.Add((AmbientSounds.Buzz, random.NextDouble()));
                        var sound = new[] { "warning", "violation", "zap", "outage", "whoosh", "click", "success" }[random.Next(7)];
                        here.Heard(sound);
                        there.Heard(sound);
                    }
                    here.Tick(1 / 60.0, stopped, roof, hushed, siren, near);
                    there.Tick(1 / 60.0, stopped, roof, hushed, siren, near);
                    Assert.That((here.Level, here.Share, here.StepShare), Is.EqualTo((there.Level, there.Share, there.StepShare)), $"{id} {i}");
                    foreach (var loop in here.Loops)
                    {
                        Assert.That(here.Gain(loop), Is.EqualTo(there.Gain(loop)), $"{id} {loop} {i}");
                    }
                }
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var i = 0; i < 1000; i++)
                {
                    here.Tick(1 / 60.0, false, 0, false, false, near);
                }
                Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(1000), "no garbage in play");
            }
        }

        [Test]
        public void AFootComesDownWhenItDoesInVersion3()
        {
            var (here, there, random, steps) = (new StepClock(), new Three.StepClock(), new Random(3), 0);
            var (x, z, height, speed, drawn, counts) = (0.0, 0.0, 0.0, 0.0, false, true);
            for (var i = 0; i < 20000; i++)
            {
                if (i % 120 == 0)
                {
                    (speed, drawn, counts) = (random.Next(3) * 1.8, random.Next(2) == 0, random.Next(6) > 0);
                    height = random.Next(5) == 0 ? 1.2 : 0;
                    x += random.Next(8) == 0 ? 4 : 0;
                }
                (x, z) = (x + speed / 60, z + 0.1 * speed / 60);
                var swing = 0.11 * Math.Sin(x * Math.PI / StepClock.WalkStepM);
                var ankles = drawn ? (0.07 + Math.Max(0, swing), 0.07 + Math.Max(0, -swing)) : ((double, double)?)null;
                var down = here.Tick(1 / 60.0, x, z, height, ankles, counts, out var rung);
                Assert.That((down, rung), Is.EqualTo((there.Tick(1 / 60.0, x, z, height, ankles, counts, out var other), other)), $"{i}");
                steps += down ? 1 : 0;
            }
            Assert.That(steps, Is.GreaterThan(200));
        }

        [Test]
        public void TheGroundUnderTheShoesIsVersion3s()
        {
            var seen = new HashSet<string>();
            foreach (var weather in GamePool.Weather)
            {
                foreach (var seed in new[] { 1, 42 })
                {
                    var (cases, emergency) = Selection.SelectRun(GamePool, seed);
                    var plan = RunPlan.For(GamePool, cases, emergency, seed, Scene, weather);
                    var other = GodotRun.For(GamePool, cases, emergency, seed, weather);
                    var (here, there) = (new StepGround(plan.Scene!), new Three.StepGround(other));
                    foreach (var wet in new[] { 0.0, 1 })
                    {
                        for (var x = -9.6137; x < 9.7; x += 0.2)
                        {
                            for (var z = -9.6137; z < 9.7; z += 0.2)
                            {
                                var ground = here.At(x, z, wet);
                                Assert.That(ground, Is.EqualTo(there.At(x, z, wet)), $"{weather.Id} {seed} ({x:0.00}, {z:0.00})");
                                Assert.That(here.Roofed(x, z), Is.EqualTo(there.Roofed(x, z)).Within(1e-4));
                                Assert.That(here.Grounds, Does.Contain(ground));
                                seen.Add(ground);
                            }
                        }
                    }
                }
            }
            Assert.That(seen, Is.EquivalentTo(StepSounds.Grounds.Where(g => g != StepSounds.Ladder)));
        }

        [Test]
        public void TheStormIsAsLoudAsInVersion3()
        {
            var light = GamePool.Weather.Single(w => w.Id == Atmosphere.StormId).Storm!.Light;
            var (here, there) = (new StormShow(light, "distant"), new HvGame.World.StormShow(light, "distant"));
            for (var i = 0; i < 3000; i++)
            {
                var phase = i < 200 ? "distant" : i < 1500 ? "near" : i < 2000 ? "sheltered" : "passed";
                here.Tick(0.1, phase, false, false);
                there.Tick(0.1, phase, false, false);
                Assert.That(StormSounds.Volumes(here, i % 7 == 0), Is.EqualTo(Three.StormSounds.Volumes(there, i % 7 == 0)), $"{i}");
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
