#nullable enable

using HvGame.Audio;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-459: the sounds of heavy rain, snow and heat and the worker's steps: loops without a seam, nothing like thunder, a buzz or an alarm,
    /// and always clearly quieter than what warns. The measured classes are pure, so Unity can run the same tests on its copies.
    /// </summary>
    public class WeatherSoundTests
    {
        private const int Rate = SoundSynth.SampleRate;
        private static readonly Dictionary<string, float[]> Loops = WeatherSounds.Names.ToDictionary(n => n, n => WeatherSounds.Render(n));
        private static readonly (string Kind, double Gain)[] Nothing = Array.Empty<(string, double)>();

        private static double Rms(IEnumerable<float> a) => Math.Sqrt(a.Average(v => (double)v * v));

        private static double Db(double loud, double quiet) => 20 * Math.Log10(loud / quiet);

        private static float[] Through(float[] a, params SoundSynth.Biquad[] filters) =>
            a.Select(v => (float)filters.Aggregate((double)v, (x, f) => f.Process(x))).ToArray();

        /// <summary>Everything new: the loops, and the steps with all variants.</summary>
        private static IEnumerable<(string Name, float[] Clip)> All() => Loops.Select(l => (l.Key, l.Value))
            .Concat(StepSounds.Grounds.SelectMany(g => Enumerable.Range(0, StepSounds.Variants).Select(v => ($"step on {g} {v}", StepSounds.Render(g, v)))));

        private static WeatherAmbience After(string? weather, double seconds, bool stopped = false, double roof = 0, bool hushed = false,
            bool siren = false, (string, double)[]? near = null, WeatherAmbience? then = null)
        {
            var air = then ?? new WeatherAmbience(weather);
            for (var t = 0.0; t < seconds; t += 1 / 60.0)
            {
                air.Tick(1 / 60.0, stopped, roof, hushed, siren, near ?? Nothing);
            }
            return air;
        }

        /// <summary>How loud all loops of <paramref name="air"/> are together, in their loudest 50 ms.</summary>
        private static double Level(WeatherAmbience air) =>
            Math.Sqrt(air.Loops.Sum(l => Math.Pow(air.Gain(l) * StepSounds.Loudest(Loops[l]), 2)));

        [Test]
        public void TheLoopsHaveNoSeam()
        {
            foreach (var (name, loop) in Loops)
            {
                var steps = loop.Skip(1).Zip(loop, (a, b) => Math.Abs(a - b)).OrderBy(d => d).ToList();
                var often = steps[(int)(0.999 * steps.Count)];
                Assert.That(Math.Abs(loop[0] - loop[^1]), Is.LessThanOrEqualTo(Math.Max(often, 1e-6)), $"{name}: no jump");
                // As loud across the end as anywhere: no hole and no bump.
                if (!WeatherSounds.Sparse(name))
                {
                    var end = Rms(loop.TakeLast(Rate / 10).Concat(loop.Take(Rate / 10)));
                    Assert.That(end / Rms(loop), Is.InRange(0.5, 1.6), name);
                    Assert.That(Rms(loop), Is.EqualTo(WeatherSounds.Rms).Within(0.002), name);
                }
                Assert.That(SoundSynth.Peak(loop), Is.InRange(0.2, 0.95), $"{name}: not cut off");
            }
            Assert.That(Loops.Values.Select(l => l.Length).Distinct().Count(), Is.EqualTo(Loops.Count));
        }

        [Test]
        public void AStepStartsAndEndsSoftly()
        {
            foreach (var ground in StepSounds.Grounds)
            {
                for (var v = 0; v < StepSounds.Variants; v++)
                {
                    var clip = StepSounds.Render(ground, v);
                    var peak = SoundSynth.Peak(clip);
                    Assert.That(clip.Take(20).Max(Math.Abs), Is.LessThan(0.25 * peak), ground);
                    Assert.That(clip.TakeLast(20).Max(Math.Abs), Is.LessThan(0.02 * peak), ground);
                    Assert.That((peak, StepSounds.Loudest(clip)), Is.EqualTo((peak, StepSounds.Rms)).Using<(float, double)>((a, b) => Math.Abs(a.Item2 - b.Item2) < 1e-3 && a.Item1 < 0.95));
                    Assert.That((double)clip.Length / Rate, Is.LessThan(2 * StepClock.RunStepM / PlayerMotion.RunSpeed), "over before the same foot's next step");
                }
            }
        }

        [Test]
        public void NothingSoundsLikeThunderABuzzOrAnAlarm()
        {
            static double Deep(float[] a) => Rms(Through(a, SoundSynth.Biquad.LowPass(110, 0.7, Rate), SoundSynth.Biquad.LowPass(110, 0.7, Rate))) / Rms(a);
            Assert.That(Deep(StormSounds.Thunder(1)), Is.GreaterThan(0.4), "the measure finds thunder");
            foreach (var (name, clip) in All())
            {
                Assert.That(Deep(clip), Is.LessThan(0.08), $"{name}: nothing deep");
            }

            // The mains: how strongly the loudness swings 50, 100 or 200 times a second.
            // Against the swings just beside it: single drops and chirps swing at every rate a little.
            static double Mains(float[] a)
            {
                var loud = a.Select(v => Math.Abs((double)v)).ToArray();
                return new[] { 50.0, 100, 200 }.Max(f => Bin(loud, f) / Math.Max(0.02 * loud.Average(), new[] { -7, -4, -2, 2, 4, 7 }.Average(d => Bin(loud, f + d))));
            }
            Assert.That(Mains(SoundSynth.ArcSizzle(1, 0.5, new Random(1))), Is.GreaterThan(8), "the measure finds an arc");
            foreach (var (name, clip) in Loops)
            {
                Assert.That(Mains(clip), Is.LessThan(3), $"{name}: no mains rhythm");
                foreach (var f in new[] { 100.0, 200, 300 })
                {
                    Assert.That(Bin(clip.Select(v => (double)v).ToArray(), f), Is.LessThan(0.01), $"{name}: no hum at {f} Hz");
                }
            }

            // The alarms are steady tones of 0.1 s and more below 1 kHz.
            foreach (var (name, clip) in All())
            {
                foreach (var f in new[] { 180.0, 220, 660, 740, 990 })
                {
                    var (window, most) = (Rate / 10, 0.0);
                    for (var i = 0; i + window <= clip.Length; i += window / 2)
                    {
                        most = Math.Max(most, Bin(clip.Skip(i).Take(window).Select(v => (double)v).ToArray(), f));
                    }
                    var gain = Loops.ContainsKey(name) ? Loudness(name) : StepSounds.Gain(name.Split(' ')[2]);
                    Assert.That(gain * most, Is.LessThan(0.004), $"{name}: no tone at {f} Hz (the quietest alarm has 0.02)");
                }
            }
        }

        private static double Bin(double[] a, double freq)
        {
            var (re, im) = (0.0, 0.0);
            for (var i = 0; i < a.Length; i++)
            {
                re += a[i] * Math.Cos(2 * Math.PI * freq * i / Rate);
                im += a[i] * Math.Sin(2 * Math.PI * freq * i / Rate);
            }
            return 2 * Math.Sqrt(re * re + im * im) / a.Length;
        }

        /// <summary>The highest volume a loop reaches.</summary>
        private static double Loudness(string loop) => new[] { "heavy_rain", "snow", "extreme_heat" }
            .SelectMany(w => new[] { After(w, 6), After(w, 6, stopped: true), After(w, 6, roof: 1) }).Max(a => a.Gain(loop));

        [Test]
        public void EveryWarningIsTwiceAsLoudAsTheWeatherWithAStep()
        {
            var step = StepSounds.Grounds.Max(StepSounds.Gain) * StepSounds.Rms;
            var named = new[] { "warning", "violation", "siren", "zap", "outage", "switching", "thud", "whoosh" };
            var quietest = named.Min(n => StepSounds.Loudest(SoundBank.Render(n)));
            foreach (var weather in new[] { "heavy_rain", "snow", "extreme_heat" })
            {
                foreach (var (stopped, roof) in new[] { (false, 0.0), (false, 0.5), (false, 1.0), (true, 0.0) })
                {
                    var level = Math.Sqrt(Math.Pow(Level(After(weather, 6, stopped, roof)), 2) + step * step);
                    TestContext.Out.WriteLine($"{weather}, stopped {stopped}, roof {roof}: {level:0.0000}, {Db(quietest, level):0.0} dB below the quietest warning");
                    Assert.That(Db(quietest, level), Is.GreaterThan(6), "before it makes way"); // the beep is over before anything could
                }
            }
            var rain = After("heavy_rain", 6);
            var before = Level(rain);
            rain.Heard("warning");
            After(null, 0.2, then: rain);
            Assert.That(Level(rain), Is.LessThan(0.35 * before), "and it makes way");
            After(null, 5, then: rain);
            Assert.That(Level(rain), Is.EqualTo(before).Within(1e-3 * before), "then comes back");
            rain.Heard("click");
            After(null, 0.2, then: rain);
            Assert.That(Level(rain), Is.EqualTo(before).Within(1e-3 * before), "a click is no warning");
            // The storm's wind and rain are louder than the beep until they give way, within a few hundredths of a second.
            var storm = After(WeatherLook.StormId, 1);
            storm.Heard("warning");
            After(null, 0.1, then: storm);
            var loud = Math.Sqrt(Math.Pow(StormSounds.WindGain * Rms(StormSounds.Wind()), 2) + Math.Pow(StormSounds.RainGain * Rms(StormSounds.Rain()), 2));
            TestContext.Out.WriteLine($"storm {loud:0.0000}, beside a warning {loud * storm.StormShare:0.0000} below the quietest warning {quietest:0.0000}");
            Assert.That(Db(quietest, loud * storm.StormShare), Is.GreaterThan(4));
            Assert.That(Level(After("heavy_rain", 6, siren: true)), Is.EqualTo(WeatherAmbience.BelowSiren * before).Within(0.01 * before));
        }

        [Test]
        public void TheHumAndTheBuzzWinInTheVicinityZone()
        {
            Assert.That(Rms(SoundSynth.Hum()), Is.EqualTo(WeatherAmbience.HumRms).Within(0.001));
            Assert.That(Rms(SoundSynth.Buzz(new Random(1))), Is.EqualTo(WeatherAmbience.BuzzRms).Within(0.0015));
            var hv = TestRuns.Pool.Voltages["hv24"];
            for (var distance = 0.0; distance <= 8; distance += 0.1)
            {
                foreach (var (kind, rms) in new[] { ("transformer", WeatherAmbience.HumRms), ("buzz", WeatherAmbience.BuzzRms) })
                {
                    var gain = SoundCues.AmbientGain(kind, distance, hv, true, false);
                    var near = new[] { (kind, gain) };
                    if (Zones.Classify(distance, hv) != Zone.Safe)
                    {
                        Assert.That(gain, Is.GreaterThanOrEqualTo(WeatherAmbience.NearGain), $"{kind} at {distance:0.0} m");
                        foreach (var (weather, stopped) in new[] { ("heavy_rain", false), ("heavy_rain", true), ("snow", false), ("extreme_heat", false) })
                        {
                            var air = After(weather, 6, stopped, near: near);
                            var step = 0.05 * StepSounds.Rms * air.Share;
                            var loops = Math.Sqrt(air.Loops.Sum(l => Math.Pow(air.Gain(l) * Rms(Loops[l]), 2)));
                            Assert.That(Db(gain * rms, Math.Sqrt(loops * loops + step * step)), Is.GreaterThan(6), $"{weather} {kind} {distance:0.0} m");
                        }
                        // The storm and the ash fall make way, too.
                        var storm = Math.Sqrt(Math.Pow(StormSounds.WindGain * Rms(StormSounds.Wind()), 2) + Math.Pow(StormSounds.RainGain * Rms(StormSounds.Rain()), 2));
                        Assert.That(Db(gain * rms, storm * WeatherAmbience.MakeWay(near, WeatherAmbience.StormLevel)), Is.GreaterThan(6));
                        Assert.That(Db(gain * rms, AshSounds.FallGain * Rms(AshSounds.Air()) * WeatherAmbience.MakeWay(near, WeatherAmbience.AshLevel)), Is.GreaterThan(6));
                    }
                }
            }
            Assert.That(WeatherAmbience.MakeWay(new[] { ("buzz", 0.05) }, WeatherAmbience.RainLevel), Is.EqualTo(1), "far away it is only rain");
        }

        [Test]
        public void TheRainStopsForTheWorkAndComesBack()
        {
            var air = After("heavy_rain", 4);
            Assert.That(air.Gain(WeatherSounds.Rain) * WeatherSounds.Rms, Is.EqualTo(WeatherAmbience.RainLevel).Within(1e-4));
            Assert.That((air.Gain(WeatherSounds.Drips), air.Gain(WeatherSounds.Roof)), Is.EqualTo((0.0, 0.0)));
            After(null, 1.5, stopped: true, then: air);
            Assert.That(air.Gain(WeatherSounds.Rain), Is.EqualTo(0.06).Within(0.002), "half of it");
            After(null, 2, stopped: true, then: air);
            Assert.That(air.Gain(WeatherSounds.Rain), Is.Zero);
            Assert.That(air.Gain(WeatherSounds.Drips) * WeatherSounds.Peak, Is.EqualTo(WeatherAmbience.DripPeak).Within(1e-4));
            After(null, 3.1, then: air); // the next station
            Assert.That((air.Gain(WeatherSounds.Drips), air.Gain(WeatherSounds.Rain)), Is.EqualTo((0.0, 0.12)).Using<(double, double)>((a, b) =>
                Math.Abs(a.Item1 - b.Item1) < 1e-3 && Math.Abs(a.Item2 - b.Item2) < 1e-3));

            // Duller under the canopy: less above 2 kHz.
            var roofed = After("heavy_rain", 6, roof: 1);
            double Bright(WeatherAmbience a) => a.Loops.Sum(l => a.Gain(l) * Rms(Through(Loops[l], SoundSynth.Biquad.HighPass(2000, 0.7, Rate))));
            Assert.That(roofed.Gain(WeatherSounds.Rain), Is.Zero.Within(1e-6));
            Assert.That(Bright(roofed), Is.LessThan(0.3 * Bright(After("heavy_rain", 6))));
        }

        [Test]
        public void TheVolumesNeverJump()
        {
            var air = new WeatherAmbience("heavy_rain");
            var last = air.Loops.ToDictionary(l => l, _ => 0.0);
            for (var i = 0; i < 1800; i++)
            {
                if (i == 700)
                {
                    air.Heard("violation");
                }
                air.Tick(1 / 60.0, i is > 400 and < 900, i > 1000 ? 1 : 0, i is < 60 or > 1500, i is > 1200 and < 1300, i is > 600 and < 660 ? new[] { ("buzz", 0.9) } : Nothing);
                foreach (var loop in air.Loops)
                {
                    Assert.That(Math.Abs(air.Gain(loop) - last[loop]), Is.LessThan(0.05), $"{loop} in frame {i}");
                    last[loop] = air.Gain(loop);
                }
            }
        }

        [Test]
        public void OnlyRainSnowAndHeatHaveLoopsOfTheirOwn()
        {
            string[] Of(string? id) => new WeatherAmbience(id).Loops.ToArray();
            foreach (var weather in TestRuns.Pool.Weather)
            {
                Assert.That(Of(weather.Id).Length > 0, Is.EqualTo(weather.Id is "heavy_rain" or "snow" or "extreme_heat"), weather.Id);
            }
            Assert.That(Of(null), Is.Empty);
            Assert.That(WeatherSounds.Names.All(n => TestRuns.Pool.Weather.Any(w => Of(w.Id).Contains(n))), "each loop is heard somewhere");
        }

        [Test]
        public void APauseSilencesEveryWeather()
        {
            foreach (var weather in TestRuns.Pool.Weather)
            {
                var air = After(null, 2, hushed: true, then: After(weather.Id, 5));
                Assert.That(air.Loops.All(l => air.Gain(l) == 0), weather.Id);
            }
            var ash = 0.13;
            for (var i = 0; i < 300; i++)
            {
                ash = AshSounds.Gain(ash, false, true, 1 / 60.0);
            }
            Assert.That(ash, Is.LessThan(0.001));
            var storm = new StormShow(TestRuns.Pool.Weather.Single(w => w.Id == WeatherLook.StormId).Storm!.Light, "distant");
            for (var i = 0; i < 1200; i++)
            {
                storm.Tick(0.1, "near", false, false);
            }
            Assert.That(StormSounds.Volumes(storm, false), Is.EqualTo((StormSounds.WindGain, StormSounds.RainGain)).Using<(double, double)>((a, b) =>
                Math.Abs(a.Item1 - b.Item1) < 0.05 && Math.Abs(a.Item2 - b.Item2) < 0.05));
            Assert.That(StormSounds.Volumes(storm, true), Is.EqualTo((0.0, 0.0)));

            using var flow = new UiFlow(TestRuns.Plain(), 42, null, new UserSettings(new MemorySettingsStore()));
            Assert.That(flow.WeatherHushed, "before Start");
            flow.Start();
            Assert.That(flow.WeatherHushed, Is.False);
            flow.Command(UiKey.Inventory);
            Assert.That((flow.Dialog, flow.WeatherHushed), Is.EqualTo((Dialog.Inventory, false)));
            flow.Command(UiKey.Inventory);
            flow.Command(UiKey.Pause);
            Assert.That((flow.Dialog, flow.WeatherHushed), Is.EqualTo((Dialog.Pause, true)));
        }

        [TestCase("Walk", 2.2, StepClock.WalkStepM)]
        [TestCase("Run", 3.6, StepClock.RunStepM)]
        public void AStepSoundsWhenTheDrawnFootComesDown(string clip, double speed, double length)
        {
            var glb = new WorkerGlb();
            var feet = new[] { "Foot.L", "Foot.R" }.Select(f => glb.Bones.ToList().FindIndex(b => b.Name == f)).ToArray();
            var (seconds, scale) = clip == "Walk" ? (1.333, WorkerBlend.WalkTimeScale(speed)) : (0.79, WorkerBlend.RunTimeScale(speed));
            (double, double) Ankles(double t) => glb.Pose(clip, (float)(t * scale % seconds)) is var p ? (p[feet[0]].At.Y, p[feet[1]].At.Y) : default;
            foreach (var fps in new[] { 30, 60 })
            {
                var (drawn, blind) = (new StepClock(), new StepClock());
                var (steps, counted) = (new List<double>(), 0);
                const double lasts = 4;
                for (var i = 0; i < lasts * fps; i++)
                {
                    var t = (double)i / fps;
                    if (drawn.Tick(1.0 / fps, 0, -speed * t, 0, Ankles(t), true, out var rung))
                    {
                        steps.Add(t);
                        Assert.That(rung, Is.False);
                    }
                    counted += blind.Tick(1.0 / fps, 0, -speed * t, 0, null, true, out _) ? 1 : 0;
                }
                var expected = lasts * speed / length;
                Assert.That(steps.Count, Is.EqualTo(expected).Within(1.6), $"{clip} at {fps}: {string.Join(" ", steps.Select(s => s.ToString("0.00")))}");
                Assert.That(counted, Is.EqualTo(expected).Within(1.6), "without a drawn worker");
                var gaps = steps.Zip(steps.Skip(1), (a, b) => b - a).ToList();
                Assert.That(gaps.Max() / gaps.Min(), Is.LessThan(1.7), "left and right alike");
            }
        }

        [Test]
        public void StandingTurningAndBeingPutSomewhereAreSilent()
        {
            foreach (var ankles in new (double, double)?[] { null, (0.02, 0.02) })
            {
                var clock = new StepClock();
                for (var i = 0; i < 600; i++)
                {
                    var x = i < 300 ? 0 : 7.5; // a respawn
                    Assert.That(clock.Tick(1 / 60.0, x, 0, 0, ankles, true, out _), Is.False);
                }
            }
            // Behind a dialog nobody walks.
            var paused = new StepClock();
            Assert.That(Enumerable.Range(0, 300).Any(i => paused.Tick(1 / 60.0, 0.03 * i, 0, 0, null, false, out _)), Is.False);
        }

        [Test]
        public void ALadderHasRungsAndAFallNone()
        {
            int Rungs(bool falls)
            {
                var (clock, count) = (new StepClock(), 0);
                for (var i = 0; i < 240; i++)
                {
                    var height = i < 60 ? 0 : i < 180 ? 1.2 : 0;
                    var counts = !falls || i is < 60 or >= 180;
                    count += clock.Tick(1 / 60.0, 0, 0, height, null, counts, out var rung) && rung ? 1 : 0;
                }
                return count;
            }
            Assert.That((Rungs(false), Rungs(true)), Is.EqualTo((4 + 3, 0)), "the last second has time for three");
        }

        [Test]
        public void TheGroundIsWhatIsDrawn()
        {
            RunPlan Run(string id) => RunPlan.ForSeed(TestRuns.Pool, 42, weather: TestRuns.Pool.Weather.Single(w => w.Id == id));
            var spawn = Run("normal").Spawn;
            var canopy = TestRuns.Pool.Layout.Canopy!;
            var (roofX, roofZ) = ((canopy.Min.X + canopy.Max.X) / 2, (canopy.Min.Z + canopy.Max.Z) / 2);
            string[] At(string weather, double storm = 0)
            {
                var ground = new StepGround(Run(weather));
                return new[] { ground.At(-9, -9, storm), ground.At(spawn.X, spawn.Z, storm), ground.At(roofX, roofZ, storm) };
            }
            Assert.That(new StepGround(Run("heavy_rain")).Roofed(roofX, roofZ), Is.EqualTo(1));
            Assert.That(new StepGround(Run("heavy_rain")).Roofed(-9, -9), Is.Zero);
            foreach (var dry in new[] { "normal", "haze", "extreme_heat", "thunderstorm" })
            {
                Assert.That(At(dry)[0], Is.EqualTo(StepSounds.Gravel), dry);
                Assert.That(At(dry)[1], Is.EqualTo(StepSounds.Paving), dry);
            }
            Assert.That(At("heavy_rain")[..2], Is.All.EqualTo(StepSounds.Wet));
            Assert.That(At("heavy_rain")[2], Is.Not.EqualTo(StepSounds.Wet), "dry under the canopy");
            Assert.That(At("thunderstorm", 1)[0], Is.EqualTo(StepSounds.Wet));
            Assert.That(At("snow")[..2], Is.EqualTo(new[] { StepSounds.Snow, StepSounds.Paving }), "the walkway is cleared");
            Assert.That(At("volcanic_ash")[..2], Is.EqualTo(new[] { StepSounds.Ash, StepSounds.Paving }));
        }
    }
}
