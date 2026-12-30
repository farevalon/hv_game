#nullable enable

using HvGame.Audio;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-470: near danger the worker is silent and still, in ordinary weather there is no mood, and in extreme weather it can be heard.</summary>
    public class MoodCalmTests
    {
        private const double Dt = 1.0 / 60;

        private static readonly string[] Extreme = { "heavy_rain", "thunderstorm", "extreme_heat", "snow", "volcanic_ash" };

        /// <summary>The bot needs no time to read or walk: a person has this much more between two of its frames.</summary>
        private const double Slower = 25;

        private static RunPlan Plan(string weather, long seed = 1, string? release = "v2.0") =>
            RunPlan.ForSeed(TestRuns.Pool, seed, release, Selection.RunWeather(TestRuns.Pool, seed, weather));

        /// <summary>A place where nothing is near, on the way.</summary>
        private static (double X, double Z) Quiet(Game game) => (game.Start.X, game.Start.Z);

        /// <summary>
        /// Plays a whole run with the bot. In every frame the voice may sound, and a gesture may begin, only if none of the forbidden things is true,
        /// which are read here from the rules and not from <see cref="MoodCalm"/>.
        /// </summary>
        private static (int Sounds, int Gestures, HashSet<string> Silent) Play(long seed, string? release, string weather, WorkerMood mood)
        {
            MoodCalm? calm = null;
            var voice = new MoodVoice(mood, weather, new Random(5));
            var body = new MoodBody(mood, weather, new Random(6));
            var (sounds, gestures) = (0, 0);
            var silent = new HashSet<string>();
            MoodRun? run = null;
            PlaythroughTests.PlaySeed(seed, release, weather, eachFrame: driver =>
            {
                var game = driver.Flow.Game;
                calm ??= new MoodCalm(game);
                if (run == null)
                {
                    run = new MoodRun(game, mood, new Random(7));
                    game.On("caseDone", e =>
                    {
                        var kase = (Case)e.Args[0]!;
                        WorkerMove? expected = kase.Id == "C10" ? null
                            : !Extreme.Contains(weather) ? WorkerMove.ThumbsUp
                            : kase.Id.StartsWith('E') || mood != WorkerMood.Cheerful ? WorkerMove.Nod : WorkerMove.GoodJob;
                        Assert.That(MoodRun.AfterStation(game, run), Is.EqualTo(expected), $"{weather}, seed {seed}: after {kase.Id}, {mood}");
                        silent.Add("after " + kase.Id);
                    });
                }
                var (x, z) = (driver.Actions.X, driver.Actions.Z);
                var dt = driver.Actions.Paused ? 0 : Dt * Slower;
                var before = body.Gesture;
                var hush = calm.Now(x, z, driver.Flow.BlocksPlay, dt);
                voice.Tick(dt, hush);
                body.Tick(dt, hush, false, 0, game.Held == null);
                var why = driver.Flow.BlocksPlay ? "dialog" : game.InEmergency ? game.Kase!.Id : game.StormActive ? "storm" : game.Kase?.Id == "C10" ? "C10" : ByTheCasualty(game, x, z) ? "by the casualty"
                    : game.VerdictAt(x, z) != Verdict.Ok ? "zone" : game.NearestFire(x, z) is { Distance: < 2 } ? "fire" : game.Dying ? "dying" : null;
                if (why != null)
                {
                    silent.Add(why);
                    Assert.That((voice.Playing != null && voice.Level >= 1) || voice.Began, Is.False, $"{weather}, seed {seed}: silent, {why}");
                    Assert.That(body.Gesture == null || before != null, $"{weather}, seed {seed}: still, {why}");
                }
                sounds += voice.Began ? 1 : 0;
                gestures += body.Gesture != null && before == null ? 1 : 0;
            });
            return (sounds, gestures, silent);
        }

        private static bool ByTheCasualty(Game game, double x, double z)
        {
            var i = game.Cases.ToList().FindIndex(c => c.Id == "C10");
            return i >= 0 && Math.Sqrt(Math.Pow(x - game.Stations[i].Approach.X, 2) + Math.Pow(z - game.Stations[i].Approach.Z, 2)) <= Game.StationRadius;
        }

        [Test]
        public void EveryExtremeWeatherLetsHimBeHeardInAFullRun([ValueSource(nameof(Extreme))] string weather, [Values(WorkerMood.Cheerful, WorkerMood.Grumpy)] WorkerMood mood,
            [Values(1, 42)] long seed)
        {
            var (sounds, gestures, _) = Play(seed, "v2.0", weather, mood);
            Assert.That(sounds, Is.InRange(2, 80));
            Assert.That(gestures, Is.Positive);
        }

        [Test]
        public void HeIsSilentInEveryEmergencyTheStormAtTheCasualtyAndAtTheFire([Values] WorkerMood mood)
        {
            var silent = new HashSet<string>();
            foreach (var seed in new long[] { 1, 3, 28, 30 }) // together every case and emergency of the pool
            {
                foreach (var weather in new[] { "heavy_rain", "thunderstorm" })
                {
                    silent.UnionWith(Play(seed, null, weather, mood).Silent);
                }
            }
            Assert.That(silent, Is.SupersetOf(new[] { "E01", "E02", "E03", "E04", "storm", "C10", "by the casualty", "dialog", "zone", "fire",
                "after C10", "after E01", "after E02", "after E03", "after E04" }));
        }

        [TestCase("normal")]
        [TestCase("haze")]
        public void OrdinaryWeatherHasNoMood(string weather)
        {
            foreach (var mood in Enum.GetValues<WorkerMood>())
            {
                var (sounds, gestures, _) = Play(1, "v2.0", weather, mood);
                Assert.That((sounds, gestures), Is.EqualTo((0, 0)));
            }
        }

        [Test]
        public void QuietHasNoVoiceAndInAshTheOthersSpeakThroughTheMask()
        {
            Assert.That(Play(1, "v2.0", "extreme_heat", WorkerMood.Quiet) is (0, > 0, _));
            foreach (var mood in Enum.GetValues<WorkerMood>())
            {
                var (ash, rain) = (new MoodVoice(mood, "volcanic_ash", new Random(1)), new MoodVoice(mood, "heavy_rain", new Random(1)));
                Assert.That((ash.HasVoice, ash.Masked, rain.Masked, ash.Count), Is.EqualTo((mood != WorkerMood.Quiet, true, false, rain.Count)));
            }
            Assert.That(new MoodVoice(null, "snow", new Random(1)).HasVoice, Is.False, "a scripted run has no mood");
        }

        [Test]
        public void AfterAnElectrocutionHeIsSilentUntilTheNextStation()
        {
            var game = Plan("snow").Game;
            using var calm = new MoodCalm(game);
            var (x, z) = Quiet(game);
            Assert.That(calm.Now(x, z, false, Dt), Is.EqualTo(Hush.None));
            var part = game.LiveParts().First();
            game.Electrocute(part, game.Pool.Voltages[part.Voltage], x, z);
            Assert.That(calm.Now(x, z, false, Dt), Is.EqualTo(Hush.Accident), "dying");
            for (var t = 0.0; t < Game.DeathSeconds + 60; t += 0.1)
            {
                game.Update(0.1, x, z);
                Assert.That(calm.Now(x, z, false, 0.1), Is.EqualTo(Hush.Accident));
            }
            Assert.That(game.Dying, Is.False);
            game.NextCase();
            Assert.That(calm.Now(x, z, false, 60), Is.EqualTo(Hush.None));
        }

        [Test]
        public void AfterAnAccidentAFinishedStationHasNoMove([Values] WorkerMood mood)
        {
            var hurt = -1;
            var after = new List<(int At, WorkerMove? Move)>();
            MoodRun? run = null;
            PlaythroughTests.PlaySeed(1, "v2.0", "snow", eachFrame: driver =>
            {
                var game = driver.Flow.Game;
                if (run == null)
                {
                    run = new MoodRun(game, mood, new Random(1));
                    game.On("caseDone", _ => after.Add((game.CaseIndex, MoodRun.AfterStation(game, run))));
                }
                if (hurt < 0 && game.CaseIndex == 1 && game.StepIndex == 1 && !game.Paused && !game.Dying)
                {
                    hurt = 1;
                    var part = game.LiveParts().First();
                    game.Electrocute(part, game.Pool.Voltages[part.Voltage], driver.Actions.X, driver.Actions.Z);
                    while (game.Dying) // over before the bot's next frame, which knows no accidents
                    {
                        game.Update(0.1, driver.Actions.X, driver.Actions.Z);
                    }
                }
            });
            Assert.That(hurt, Is.EqualTo(1));
            Assert.That(after.Select(a => a.At), Is.EqualTo(Enumerable.Range(0, after.Count)));
            Assert.That(after.Where(a => a.Move == null).Select(a => a.At), Is.EqualTo(new[] { 1 }), "only the station of the accident");
        }

        [Test]
        public void ABurnCountsAsAnAccidentToo()
        {
            var game = Enumerable.Range(1, 60).Select(s => Plan("snow", s).Game).First(g => g.Cases.Any(c => c.Id == "C11"));
            var at = game.Cases.ToList().FindIndex(c => c.Id == "C11");
            while (game.CaseIndex < at)
            {
                game.NextCase();
            }
            using var run = new MoodRun(game, WorkerMood.Cheerful, new Random(1));
            Assert.That(MoodRun.AfterStation(game, run), Is.EqualTo(WorkerMove.GoodJob));
            var fire = game.Stations[at].Fire!.Box;
            var burned = false;
            game.On("burned", _ => burned = true);
            var (x, z) = ((fire.Min.X + fire.Max.X) / 2, (fire.Min.Z + fire.Max.Z) / 2);
            for (var t = 0.0; t < 2 && !burned; t += 0.1)
            {
                game.Update(0.1, x, z);
            }
            Assert.That(burned);
            var start = Quiet(game);
            for (var t = 0.0; t < Game.DeathSeconds + 5; t += 0.1)
            {
                game.Update(0.1, start.X, start.Z);
            }
            Assert.That((game.Dying, MoodRun.AfterStation(game, run)), Is.EqualTo((false, (WorkerMove?)null)));
        }

        [Test]
        public void TheCasualtyStaysACasualtyWhenC10IsDone()
        {
            var game = Enumerable.Range(1, 60).Select(s => Plan("snow", s, null).Game).First(g => g.Cases.Any(c => c.Id == "C10"));
            var i = game.Cases.ToList().FindIndex(c => c.Id == "C10");
            using var calm = new MoodCalm(game);
            game.Results[i].Completed = true;
            Assert.That(game.CaseIndex, Is.Not.EqualTo(i));
            Assert.That(calm.Now(game.Stations[i].Approach.X, game.Stations[i].Approach.Z, false, Dt), Is.EqualTo(Hush.Casualty));
        }

        [Test]
        public void WithoutAMoodHeWavesButNeverAtC10([Values("normal", "haze", "snow")] string weather)
        {
            var game = Enumerable.Range(1, 60).Select(s => Plan(weather, s, null).Game).First(g => g.Cases.Any(c => c.Id == "C10"));
            using var none = new MoodRun(game, null, new Random(1));
            for (; game.CaseIndex < game.Cases.Count; game.NextCase())
            {
                WorkerMove? expected = game.Kase!.Id == "C10" ? null : WorkerMove.ThumbsUp;
                Assert.That((MoodRun.AfterStation(game, none), MoodRun.AfterStation(game, null)), Is.EqualTo((expected, expected)), game.Kase.Id);
            }
        }

        [Test]
        public void AFireADialogAWarningAndALadderSilenceHim()
        {
            var game = Enumerable.Range(1, 60).Select(s => Plan("snow", s).Game).First(g => g.Cases.Any(c => c.Id == "C11"));
            var fire = game.Stations[game.Cases.ToList().FindIndex(c => c.Id == "C11")].Fire!.Box;
            using var calm = new MoodCalm(game);
            var (x, z) = Quiet(game);
            Assert.Multiple(() =>
            {
                Assert.That(calm.Now((fire.Min.X + fire.Max.X) / 2 + 2, (fire.Min.Z + fire.Max.Z) / 2, false, Dt), Is.EqualTo(Hush.Danger));
                Assert.That(calm.Now(x, z, true, Dt), Is.EqualTo(Hush.Dialog));
                foreach (var part in game.LiveParts())
                {
                    Assert.That(calm.Now((part.Box.Min.X + part.Box.Max.X) / 2, (part.Box.Min.Z + part.Box.Max.Z) / 2, false, Dt), Is.Not.EqualTo(Hush.None), part.Label);
                }
            });
            game.NoPpe(game.LiveParts().First(), game.Pool.Voltages[game.LiveParts().First().Voltage]);
            Assert.That(calm.Now(x, z, false, Dt), Is.EqualTo(Hush.Warning));
            Assert.That(calm.Now(x, z, false, MoodCalm.AfterWarningS), Is.EqualTo(Hush.None));
        }

        [Test]
        public void HeBreaksOffAtOnceAndRestsLongEnough()
        {
            var voice = new MoodVoice(WorkerMood.Cheerful, "snow", new Random(2));
            var began = new List<double>();
            var played = new List<int>();
            for (var t = 0.0; t < 1200; t += Dt)
            {
                voice.Tick(Dt, Hush.None);
                if (voice.Began)
                {
                    began.Add(t);
                    played.Add(voice.Playing!.Value);
                }
            }
            var gaps = began.Zip(began.Skip(1), (a, b) => b - a).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(began[0], Is.InRange(MoodVoice.FirstS, MoodVoice.FirstS + MoodVoice.FirstMoreS + MoodVoice.LeadS + 0.1));
                Assert.That(gaps.Min(), Is.GreaterThan(MoodVoice.RestS));
                Assert.That(gaps.Max() - gaps.Min(), Is.GreaterThan(8), "irregular");
                Assert.That(gaps.Max(), Is.LessThan(35), "often enough: rest, lead and the sound itself");
                Assert.That(played.Zip(played.Skip(1)).All(p => p.First != p.Second), "never the same twice in a row");
                Assert.That(played.Distinct().Count(), Is.EqualTo(MoodSounds.Tunes.Count));
            });
            while (voice.Playing == null)
            {
                voice.Tick(Dt, Hush.None);
            }
            voice.Tick(0, Hush.Dialog); // the pause screen: no time passes
            Assert.That(voice.Level, Is.LessThan(1));
            for (var i = 0; i < 8; i++)
            {
                voice.Tick(0, Hush.Dialog);
            }
            Assert.That((voice.Playing, voice.Level), Is.EqualTo(((int?)null, 0.0)));
        }

        [Test]
        public void InAshHeSpeaksOnlyWithTheMaskOn([Values(WorkerMood.Cheerful, WorkerMood.Grumpy)] WorkerMood mood)
        {
            foreach (var weather in new[] { "volcanic_ash", "snow" })
            {
                var game = Plan(weather).Game;
                using var run = new MoodRun(game, mood, new Random(3));
                var (x, z) = Quiet(game);
                int Heard(double seconds)
                {
                    var began = 0;
                    for (var t = 0.0; t < seconds; t += Dt)
                    {
                        run.Speak(x, z, false, Dt);
                        began += run.Voice.Began ? 1 : 0;
                    }
                    return began;
                }
                game.Equipped.Add("face_shield"); // the picture shows no mask under it
                Assert.That(Heard(60) > 0, Is.EqualTo(weather != "volcanic_ash"), $"{weather}: behind the face shield");
                game.Equipped.Remove("face_shield");
                Assert.That(Heard(60), Is.Positive, $"{weather}: without it");
                for (var i = 0; i < 3600 && !run.Voice.Began; i++)
                {
                    run.Speak(x, z, false, Dt);
                }
                game.Equipped.Add("face_shield");
                for (var i = 0; i < 4; i++)
                {
                    run.Speak(x, z, false, Dt);
                }
                Assert.That(run.Voice.Playing == null, Is.EqualTo(weather == "volcanic_ash"), $"{weather}: he takes the mask off while he speaks");
            }
        }

        [Test]
        public void TheRunJoinsVoiceAndBody()
        {
            var game = RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0", Selection.RunWeather(TestRuns.Pool, 42, "extreme_heat")).Game;
            using var mood = new MoodRun(game, WorkerMood.Grumpy, new Random(3));
            var (x, z) = (game.Pool.Layout.Start.X, game.Pool.Layout.Start.Z);
            var gestures = 0;
            for (var i = 0; i < 60 * 60 && !mood.Voice.Began; i++)
            {
                mood.Speak(x, z, false, 1 / 60.0);
                mood.Move(x, z, false, 1 / 60.0, false, null, false, true); // he stands, his hands are full
            }
            Assert.That(mood.Voice.Playing, Is.Not.Null);
            for (var i = 0; i < 60; i++)
            {
                mood.Move(x, z, false, 1 / 60.0, false, null, true, true);
                gestures += mood.Body.Gesture is MoodGesture.ShakeHead or MoodGesture.Dismiss ? 1 : 0;
            }
            Assert.That(gestures, Is.GreaterThan(0), "head or hand go with the mumbling");
            for (var i = 0; i < 6; i++) // a dialog: silent within a tenth of a second
            {
                mood.Speak(x, z, true, 1 / 60.0);
                mood.Move(x, z, true, 1 / 60.0, false, null, true, true);
            }
            Assert.That(mood.Voice.Playing, Is.Null);
        }
    }
}
