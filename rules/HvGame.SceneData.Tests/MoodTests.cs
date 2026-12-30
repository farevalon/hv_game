#nullable enable

using System.Numerics;
using HvGame.Game;
using HvGame.GodotTests;
using HvGame.Rules;
using HvGame.SceneData;
using NUnit.Framework;
using Audio = HvGame.Audio;
using Player = HvGame.Player;
using Ui = HvGame.Ui;

namespace HvGame.SceneData.Tests
{
    /// <summary>The worker's mood (T-471) is version 3's: the same sounds, silences, gestures and places of the hands, compared side by side.</summary>
    public class MoodTests
    {
        private const double Dt = 1 / 60.0;

        private static readonly WorkerMood?[] Moods = { null, WorkerMood.Quiet, WorkerMood.Cheerful, WorkerMood.Grumpy };

        private static Ui.WorkerMood? Theirs(WorkerMood? mood) => (Ui.WorkerMood?)(int?)mood;

        [Test]
        public void TheVoicesAreVersion3sSampleBySample()
        {
            Assert.That((Mumbling.Count, MoodSounds.Tunes.Count), Is.EqualTo((Audio.Mumbling.Count, Audio.MoodSounds.Tunes.Count)));
            for (var i = 0; i < Mumbling.Count; i++)
            {
                Assert.That(Mumbling.Spelling(i), Is.EqualTo(Audio.Mumbling.Spelling(i)));
                Assert.That(Mumbling.Seconds(i), Is.EqualTo(Audio.Mumbling.Seconds(i)));
                Assert.That(Mumbling.Render(i).SequenceEqual(Audio.Mumbling.Render(i)), $"mumble {i}");
                Assert.That(Mumbling.Render(i, mask: true).SequenceEqual(Audio.Mumbling.Render(i, mask: true)), $"mumble {i} through the mask");
            }
            for (var i = 0; i < MoodSounds.Tunes.Count; i++)
            {
                Assert.That(MoodSounds.HumSeconds(i), Is.EqualTo(Audio.MoodSounds.HumSeconds(i)));
                Assert.That(MoodSounds.Hum(i).SequenceEqual(Audio.MoodSounds.Hum(i)), $"tune {i}");
                Assert.That(MoodSounds.Hum(i, mask: true).SequenceEqual(Audio.MoodSounds.Hum(i, mask: true)), $"tune {i} through the mask");
            }
        }

        /// <summary>T-473: loud enough to be heard over the weather that makes room, through the dust mask too, and still below every warning, with which he breaks off.</summary>
        [Test]
        public void EveryVoiceIsHeardAndQuieterThanEveryWarningToTheEar([Values] bool mask)
        {
            Assert.That((MoodSounds.Ear, MoodVoice.BreakS), Is.EqualTo((Audio.MoodSounds.Ear, Audio.MoodVoice.BreakS)));
            Assert.That((MoodVoice.FirstS, MoodVoice.FirstMoreS, MoodVoice.RestS, MoodVoice.RestMoreS),
                Is.EqualTo((Audio.MoodVoice.FirstS, Audio.MoodVoice.FirstMoreS, Audio.MoodVoice.RestS, Audio.MoodVoice.RestMoreS)));
            var warnings = SoundBank.Names.Where(n => n is "warning" or "violation" or "siren" or "zap").Min(n => EarLevel.Loudest(SoundBank.Render(n)));
            foreach (var clip in Enumerable.Range(0, Mumbling.Count).Select(i => MoodVoice.Render(WorkerMood.Grumpy, i, mask)).Concat(Enumerable.Range(0, MoodSounds.Tunes.Count).Select(i => MoodVoice.Render(WorkerMood.Cheerful, i, mask))))
            {
                Assert.That(EarLevel.Loudest(clip), Is.EqualTo(MoodSounds.Ear).Within(3).Percent);
                Assert.That(20 * Math.Log10(warnings / EarLevel.Loudest(clip)), Is.GreaterThan(3.5));
                Assert.That(20 * Math.Log10(EarLevel.Loudest(clip) / (WeatherAmbience.VoiceShare * MoodSounds.Ear)), Is.GreaterThan(8.5), "over the weather that makes room");
            }
        }

        [Test]
        public void TheWeatherMakesRoomAsInVersion3([ValueSource(typeof(Atmosphere), nameof(Atmosphere.Ids))] string weather)
        {
            Assert.That((WeatherAmbience.VoiceShare, WeatherAmbience.DipS, WeatherAmbience.BackS),
                Is.EqualTo((Audio.WeatherAmbience.VoiceShare, Audio.WeatherAmbience.DipS, Audio.WeatherAmbience.BackS)));
            var (ours, theirs) = (new WeatherAmbience(weather), new Audio.WeatherAmbience(weather));
            var none = Array.Empty<(string, double)>();
            var deepest = 1.0;
            for (var i = 0; i < 600; i++)
            {
                var (voice, roof, storm) = (i % 300 is > 100 and < 220, i > 300 ? 0.6 : 0, 0.5 + 0.5 * Math.Sin(i * 0.01));
                ours.Tick(Dt, i > 500, roof, false, false, none, voice, storm);
                theirs.Tick(Dt, i > 500, roof, false, false, none, voice, storm);
                Assert.That((ours.Share, ours.StepShare), Is.EqualTo((theirs.Share, theirs.StepShare)));
                Assert.That(ours.Loops.Select(ours.Gain), Is.EqualTo(theirs.Loops.Select(theirs.Gain)));
                deepest = Math.Min(deepest, ours.Share);
            }
            Assert.That(deepest, weather is "heavy_rain" or "thunderstorm" ? Is.LessThan(0.8) : Is.GreaterThan(0.6));
        }

        [Test]
        public void HeSpeaksAndMovesWhenVersion3sWorkerDoes([ValueSource(typeof(Atmosphere), nameof(Atmosphere.Ids))] string weather, [ValueSource(nameof(Moods))] WorkerMood? mood)
        {
            var (voice, their) = (new MoodVoice(mood, weather, new Random(5)), new Audio.MoodVoice(Theirs(mood), weather, new Random(5)));
            var (body, other) = (new MoodBody(mood, weather, new Random(6)), new Player.MoodBody(Theirs(mood), weather, new Random(6)));
            var dice = new Random(7);
            var (hush, walks, free, heard, made) = (Hush.None, false, true, 0, 0);
            Assert.That((int)body.AfterStation, Is.EqualTo((int)other.AfterStation));
            for (var i = 0; i < 60 * 240; i++)
            {
                if (i % 600 == 0)
                {
                    (hush, walks, free) = (dice.Next(4) == 0 ? (Hush)dice.Next(10) : Hush.None, dice.Next(4) == 0, dice.Next(5) > 0);
                }
                if (i % 2500 == 2499)
                {
                    body.Mistake();
                    other.Mistake();
                }
                double? stride = walks ? 0.6 * Math.Sin(i * 0.1) : null;
                voice.Tick(Dt, hush);
                their.Tick(Dt, (Player.Hush)(int)hush);
                Assert.That((voice.Playing, voice.Began, voice.Level, voice.Coming), Is.EqualTo((their.Playing, their.Began, their.Level, their.Coming)));
                if (voice.Began)
                {
                    body.Speaks();
                    other.Speaks();
                    heard++;
                }
                body.Tick(Dt, hush, walks, stride, free, i < 9000, i > 3000);
                other.Tick(Dt, (Player.Hush)(int)hush, walks, stride, free, i < 9000, i > 3000);
                Assert.That(((int?)body.Gesture, body.Progress, body.Weight, body.Shoulders), Is.EqualTo(((int?)other.Gesture, other.Progress, other.Weight, other.Shoulders)));
                Assert.That((body.HeadYaw, body.HeadPitch, body.Bounce), Is.EqualTo((other.HeadYaw, other.HeadPitch, other.Bounce)));
                made += body.Gesture != null ? 1 : 0;
            }
            var shows = mood != null && MoodChoice.ShowsIn(weather);
            Assert.That(made > 0, Is.EqualTo(shows));
            Assert.That(heard > 0, Is.EqualTo(shows && mood != WorkerMood.Quiet));
        }

        /// <summary>T-473: in ash he speaks only while he wears the dust mask; the arc face shield takes it off, and he breaks off at once. As in version 3.</summary>
        [Test]
        public void InAshHeSpeaksOnlyThroughTheMask([Values("volcanic_ash", "snow")] string weather)
        {
            Assert.That(Enum.GetNames<Hush>(), Is.EqualTo(Enum.GetNames<Player.Hush>()));
            var pool = SceneFixtures.GamePool;
            var game = RunPlan.For(pool, pool.Cases.Take(5).ToList(), null, 1, SceneFixtures.Scene, Selection.RunWeather(pool, 1, weather)).Game;
            var far = (X: 0.0, Z: 0.0);
            using var calm = new MoodCalm(game);
            for (var i = 0; i < 1600; i++)
            {
                var at = (X: -9.4 + i % 40 * 0.48, Z: -9.4 + i / 40 * 0.48);
                if (calm.Now(at.X, at.Z, false, 1) == Hush.None)
                {
                    far = at;
                    break;
                }
            }
            Assert.That(calm.Now(far.X, far.Z, false, 1), Is.EqualTo(Hush.None), "a place where nothing disturbs");
            using var ours = new MoodRun(game, WorkerMood.Grumpy, new Random(4));
            using var theirs = new Player.MoodRun(game, Ui.WorkerMood.Grumpy, new Random(4));
            var (with, without, shieldS) = (0, 0, 0.0);
            for (var i = 0; i < 60 * 240; i++)
            {
                if (ours.Voice.Playing != null && !ours.Voice.Began && shieldS <= -60)
                {
                    shieldS = 40; // in the middle of a sound
                    game.Equipped.Add("face_shield");
                }
                else if (shieldS > 0 && (shieldS -= Dt) <= 0)
                {
                    game.Equipped.Remove("face_shield");
                }
                else if (shieldS <= 0)
                {
                    shieldS -= Dt;
                }
                ours.Speak(far.X, far.Z, false, Dt);
                theirs.Speak(far.X, far.Z, false, Dt);
                Assert.That((ours.Voice.Playing, ours.Voice.Level, ours.Voice.Coming), Is.EqualTo((theirs.Voice.Playing, theirs.Voice.Level, theirs.Voice.Coming)), $"{i}");
                (with, without) = (with + (shieldS <= 0 && ours.Voice.Began ? 1 : 0), without + (shieldS > 0 && ours.Voice.Began ? 1 : 0));
                if (shieldS is > 0 and < 39.9 && weather == "volcanic_ash")
                {
                    Assert.That(ours.Voice.Playing, Is.Null, "he breaks off within a tenth of a second, and no voice without the mask");
                }
            }
            Assert.That(ours.Voice.Masked, Is.EqualTo(weather == "volcanic_ash"));
            Assert.That((with > 3, without > 0), Is.EqualTo((true, weather != "volcanic_ash")));
        }

        [Test]
        public void HeIsSilentWhereVersion3sWorkerIs([Values("snow", "thunderstorm", "volcanic_ash")] string weather, [Values(1, 5, 9)] int seed)
        {
            var pool = SceneFixtures.GamePool;
            var (cases, emergency) = Selection.SelectRun(pool, seed);
            var game = RunPlan.For(pool, cases, emergency, seed, SceneFixtures.Scene, Selection.RunWeather(pool, seed, weather), true).Game;
            using var ours = new MoodCalm(game);
            using var theirs = new Player.MoodCalm(game);
            var seen = new HashSet<Hush>();
            for (var x = -9.5; x < 9.6; x += 0.7)
            {
                for (var z = -9.5; z < 9.6; z += 0.7)
                {
                    var (dialog, dt) = (seen.Count % 5 == 4, 0.05);
                    game.Update(0.01, x, z);
                    var hush = ours.Now(x, z, dialog, dt);
                    Assert.That((int)hush, Is.EqualTo((int)theirs.Now(x, z, dialog, dt)), $"{x} {z}");
                    seen.Add(hush);
                }
            }
            Assert.That(seen, Has.Count.GreaterThan(1));
        }

        /// <summary>
        /// T-470's review: the move after every station of every case and emergency is version 3's; none at the casualty or after an accident, a nod after an
        /// emergency. The casualty silences him also when C10 is done.
        /// </summary>
        [Test]
        public void NoThumbIsUpWhereNothingWentWell([ValueSource(nameof(Moods))] WorkerMood? mood, [Values("snow", "normal")] string weather)
        {
            var pool = SceneFixtures.GamePool;
            var seen = new HashSet<string>();
            foreach (var emergency in pool.Emergencies)
            {
                foreach (var part in new[] { pool.Cases.Take(5).ToList(), pool.Cases.Skip(5).Take(5).ToList(), pool.Cases.TakeLast(5).ToList() })
                {
                    var game = RunPlan.For(pool, part, emergency, 3, SceneFixtures.Scene, Selection.RunWeather(pool, 3, weather)).Game;
                    using var ours = new MoodRun(game, mood, new Random(1));
                    using var theirs = new Player.MoodRun(game, Theirs(mood), new Random(1));
                    var shows = mood != null && weather == "snow";
                    (double X, double Z)? casualty = null;
                    for (; game.CaseIndex < game.Cases.Count; game.NextCase())
                    {
                        if (casualty is { } lies && weather == "snow" && !game.InEmergency)
                        {
                            Assert.That(ours.Calm.Now(lies.X, lies.Z, false, 60), Is.EqualTo(Hush.Casualty), "C10 is done, the person still lies there");
                        }
                        void Same(WorkerMove? expected)
                        {
                            Assert.That(MoodRun.AfterStation(game, ours), Is.EqualTo(expected), game.Kase!.Id);
                            Assert.That((int?)Player.MoodRun.AfterStation(game, theirs), Is.EqualTo((int?)expected), game.Kase!.Id);
                        }
                        var id = game.Kase!.Id;
                        seen.Add(id);
                        Same(id == "C10" ? null : !shows ? WorkerMove.ThumbsUp : id.StartsWith('E') || mood != WorkerMood.Cheerful ? WorkerMove.Nod : WorkerMove.GoodJob);
                        var approach = game.Stations[game.CaseIndex].Approach;
                        if (id == "C10")
                        {
                            game.Results[game.CaseIndex].Completed = true;
                            casualty = (approach.X, approach.Z);
                        }
                        else if (game.CaseIndex == 1 && game.LiveParts().FirstOrDefault() is { } live)
                        {
                            game.Electrocute(live, pool.Voltages[live.Voltage], approach.X, approach.Z);
                            for (var t = 0.0; t < Rules.Game.DeathSeconds + 1; t += 0.1)
                            {
                                game.Update(0.1, approach.X, approach.Z);
                            }
                            Same(shows ? null : id == "C10" ? null : WorkerMove.ThumbsUp);
                        }
                    }
                }
            }
            Assert.That(seen, Has.Count.EqualTo(pool.Cases.Count + pool.Emergencies.Count));
        }

        [Test]
        public void NoHandGoesToTheFaceInInsulatingGlovesOrUnderAShieldOrMask()
        {
            foreach (var worn in new string?[] { null, "leather_gloves", "gloves_class0", "face_shield" })
            {
                foreach (var ash in new[] { false, true })
                {
                    var look = WorkerLook.Of(i => i == worn, null, ash);
                    Assert.That(look.HandToFace, Is.EqualTo(Player.WorkerLook.Of(i => i == worn, null, ash).HandToFace), $"{worn}");
                    Assert.That(look.HandToFace, Is.EqualTo(!ash && worn != "gloves_class0" && worn != "face_shield"), $"{worn}");
                }
            }
            var moves = new WorkerMoves();
            moves.Play(WorkerMove.Nod);
            moves.Finish(null);
            Assert.That(moves.Current, Is.Null);
            moves.Play(WorkerMove.Interact);
            moves.Finish(null);
            Assert.That(moves.Current, Is.EqualTo(WorkerMove.Interact), "his work on the last step goes on");
        }

        private static readonly WorkerGlb Glb = new();

        private static List<RigBone> Idle => Glb.Pose("Idle", 0).Select(b => new RigBone(b.Name, b.Parent, b.At, b.Turn)).ToList();

        private static Quaternion[] Locals(IReadOnlyList<RigBone> bones) => bones.Select(b => b.Parent < 0 ? b.Turn
            : Quaternion.Normalize(Quaternion.Conjugate(bones[b.Parent].Turn) * b.Turn)).ToArray();

        [Test]
        public void TheHandsReachTheirPlaces([Values(MoodGesture.WipeForehead, MoodGesture.Drink, MoodGesture.RubHands, MoodGesture.BrushSleeve, MoodGesture.Dismiss)] MoodGesture gesture, [Values] bool turned)
        {
            var idle = Idle;
            var frame = turned ? Quaternion.CreateFromYawPitchRoll(0.4f, -1.5f, 0.2f) : Quaternion.Identity; // the armature's own turn above the bones
            Quaternion[] Start()
            {
                var local = Locals(idle);
                var root = idle.FindIndex(b => b.Parent < 0);
                local[root] = Quaternion.Normalize(Quaternion.Conjugate(frame) * local[root]);
                return local;
            }
            var weather = gesture switch { MoodGesture.RubHands => "snow", MoodGesture.BrushSleeve => "volcanic_ash", _ => "extreme_heat" };
            var mood = new MoodBody(WorkerMood.Quiet, weather, new Random(1));
            var pose = new WorkerPose(idle) { Gestures = new WorkerGestures(idle, Start()) { Mood = mood } };
            mood.Show(gesture);
            while (mood.Progress < 0.5)
            {
                mood.Tick(Dt, Hush.None, false, null, true);
            }
            var turns = Start();
            pose.Apply(turns);
            var (right, left) = MoodBody.Hands(gesture, mood.Progress);
            foreach (var (hand, end) in new[] { (right, "R"), (left, "L") })
            {
                var wrist = idle.FindIndex(b => CasualtyRig.Plain(b.Name) == "Wrist" + end);
                var at = pose.Gestures.At(turns, wrist);
                if (hand is { } h)
                {
                    Assert.That(Vector3.Distance(at, h.Wrist), Is.LessThan(0.02), $"{end}: {at} instead of {h.Wrist}");
                    Assert.That(Vector3.Dot(Vector3.Transform(Vector3.UnitY, pose.Gestures.Turn(turns, wrist)), Vector3.Normalize(h.Fingers)), Is.GreaterThan(0.999f));
                }
                else
                {
                    Assert.That(Vector3.Distance(at, idle[wrist].At), Is.LessThan(1e-4), "this arm moves as always");
                }
            }
        }

        [Test]
        public void TheThumbIsUpAsInVersion3([Values] bool left)
        {
            var idle = Idle;
            var godot = new Player.WorkerThumb(Glb.Pose("Idle", 0), left);
            var gestures = new WorkerGestures(idle, Locals(idle)) { Thumb = (1, left) };
            var local = Locals(idle);
            gestures.Apply(local);
            foreach (var (bone, turn) in godot.Turns)
            {
                Assert.That(MathF.Abs(Quaternion.Dot(local[bone], turn)), Is.EqualTo(1).Within(1e-4), idle[bone].Name);
                Assert.That(Vector3.Distance(gestures.At(local, bone), godot.Bones[bone].At), Is.LessThan(1e-3), idle[bone].Name);
            }
            var (ours, theirs) = (new WorkerMoves(), new Player.WorkerMoves());
            ours.Play(WorkerMove.GoodJob);
            theirs.Play(Player.WorkerMove.GoodJob);
            for (var i = 0; i < 150; i++)
            {
                ours.Tick(Dt);
                theirs.Tick(Dt);
                Assert.That((ours.Thumb, (int?)ours.Current), Is.EqualTo((theirs.Thumb, (int?)theirs.Current)));
            }
        }

        [Test]
        public void TheShouldersRiseAndTheArmsStillHang()
        {
            var idle = Idle;
            var mood = new MoodBody(WorkerMood.Grumpy, "heavy_rain", new Random(1));
            for (var i = 0; i < 60; i++)
            {
                mood.Tick(Dt, Hush.None, false, null, false);
            }
            var gestures = new WorkerGestures(idle, Locals(idle)) { Mood = mood };
            var local = Locals(idle);
            gestures.Apply(local);
            foreach (var end in new[] { "L", "R" })
            {
                var upper = idle.FindIndex(b => CasualtyRig.Plain(b.Name) == "UpperArm" + end);
                Assert.That(gestures.At(local, upper).Y, Is.GreaterThan(idle[upper].At.Y + 0.01), "up");
                Assert.That(MathF.Abs(Quaternion.Dot(gestures.Turn(local, upper), idle[upper].Turn)), Is.EqualTo(1).Within(1e-4), "the arm hangs");
            }
        }
    }
}
