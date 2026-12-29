#nullable enable

using System.Globalization;
using System.Numerics;
using HvGame.Player;
using HvGame.Stations;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>The gestures and the posture of the worker's mood (T-470).</summary>
    public class MoodBodyTests
    {
        private const double Dt = 1.0 / 60;

        private static readonly WorkerGlb Glb = new();
        private static readonly List<RigBone> Idle = Glb.Pose("Idle", 0);

        private static readonly MoodGesture[] WithHands =
            { MoodGesture.WipeForehead, MoodGesture.Drink, MoodGesture.RubHands, MoodGesture.BrushSleeve, MoodGesture.Dismiss };

        private static RigBone Bone(string name) => Idle.Single(b => CasualtyRig.Plain(b.Name) == name);

        private static (Vector3 Shoulder, Vector3 Elbow, Vector3 Wrist, Vector3 Fingers) Arm(HandAt hand, bool right)
        {
            var end = right ? "R" : "L";
            var (s, e, w) = (Bone("UpperArm" + end).At, Bone("LowerArm" + end).At, Bone("Wrist" + end).At);
            var (elbow, wrist) = ArmReach.Bend(s, hand.Wrist, Vector3.Distance(s, e), Vector3.Distance(e, w), ArmReach.Pole(right ? 1 : -1));
            return (s, elbow, wrist, wrist + hand.Fingers * 0.17f);
        }

        private static List<MoodGesture> Seen(WorkerMood mood, string weather, double seconds = 300, Func<double, (Hush Hush, double Moved, bool Free)>? play = null)
        {
            var body = new MoodBody(mood, weather, new Random(3));
            var seen = new List<MoodGesture>();
            MoodGesture? last = null;
            for (var t = 0.0; t < seconds; t += Dt)
            {
                var (hush, moved, free) = play?.Invoke(t) ?? (Hush.None, 0, true);
                body.Tick(Dt, hush, moved > 0, 0, free);
                if (body.Gesture is { } g && last == null)
                {
                    seen.Add(g);
                }
                last = body.Gesture;
            }
            return seen;
        }

        [Test]
        public void EveryMoodHasGesturesInEveryExtremeWeatherAndNoneElsewhere([Values] WorkerMood mood)
        {
            Assert.Multiple(() =>
            {
                foreach (var weather in MoodChoice.Weathers)
                {
                    var seen = Seen(mood, weather);
                    Assert.That(seen.Count, Is.InRange(8, 18), $"{weather}: now and then in five minutes");
                    Assert.That(seen.Distinct(), Is.EquivalentTo(MoodBody.Of(mood, weather)), weather);
                }
                Assert.That(Seen(mood, "normal").Concat(Seen(mood, "haze")), Is.Empty);
            });
        }

        [Test]
        public void NoneWhileHeWalksHoldsAToolOrConcentrates()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Seen(WorkerMood.Grumpy, "snow", play: _ => (Hush.None, 0.03, true)), Is.Empty);
                Assert.That(Seen(WorkerMood.Grumpy, "snow", play: _ => (Hush.None, 0, false)), Is.Empty);
                foreach (var hush in Enum.GetValues<Hush>().Where(h => h != Hush.None))
                {
                    Assert.That(Seen(WorkerMood.Grumpy, "snow", play: _ => (hush, 0, true)), Is.Empty, hush.ToString());
                }
            });
        }

        [TestCase(0.03, true, Hush.None)]
        [TestCase(0, false, Hush.None)]
        [TestCase(0, true, Hush.Danger)]
        [TestCase(0, true, Hush.Dialog)]
        public void AStepAToolOrADangerEndsAGestureAtOnce(double moved, bool free, Hush hush)
        {
            var body = new MoodBody(WorkerMood.Quiet, "extreme_heat", new Random(1));
            while (body.Weight < 1)
            {
                body.Tick(Dt, Hush.None, false, 0, true);
            }
            var dt = hush == Hush.Dialog ? 0 : Dt; // the time stands still behind a dialog
            for (var t = 0.0; t < MoodBody.BreakS + 0.02; t += Dt / 2)
            {
                body.Tick(t == 0 ? dt : dt / 2, hush, moved > 0, 0, free);
            }
            Assert.That((body.Gesture, body.Weight), Is.EqualTo(((MoodGesture?)null, 0.0)));
        }

        [Test]
        public void GrumpyShakesHisHeadAfterAMistakeAndTheOthersDoNot()
        {
            foreach (var mood in Enum.GetValues<WorkerMood>())
            {
                var body = new MoodBody(mood, "heavy_rain", new Random(1));
                body.Mistake();
                for (var i = 0; i < 30; i++)
                {
                    body.Tick(Dt, Hush.None, false, 0, true);
                }
                Assert.That(body.Gesture is MoodGesture.ShakeHead or MoodGesture.Dismiss, Is.EqualTo(mood == WorkerMood.Grumpy));
            }
        }

        [Test]
        public void WithoutAMoodOrInOrdinaryWeatherTheBodyIsAsBefore()
        {
            foreach (var body in new[] { new MoodBody(null, "snow", new Random(1)), new MoodBody(WorkerMood.Cheerful, "haze", new Random(1)) })
            {
                body.Mistake();
                for (var i = 0; i < 2000; i++)
                {
                    body.Tick(Dt, Hush.None, i % 600 < 300, 0.1, true);
                    Assert.That((body.Gesture, body.Shoulders, body.HeadYaw, body.HeadPitch, body.Bounce), Is.EqualTo(((MoodGesture?)null, 0.0, 0.0, 0.0, 0.0)));
                }
                Assert.That(body.AfterStation, Is.EqualTo(WorkerMove.ThumbsUp));
            }
        }

        [Test]
        public void TheThumbsUpIsAFistWithTheThumbUp([Values] bool left)
        {
            var pose = new WorkerThumb(Idle, left).Bones;
            var (end, side) = (left ? "L" : "R", left ? -1 : 1);
            Vector3 At(string name) => pose.Single(b => CasualtyRig.Plain(b.Name) == name + end).At;
            var (wrist, knuckle) = (At("Wrist"), At("Middle2"));
            var thumb = Vector3.Normalize(At("Thumb3") - At("Thumb2"));
            Assert.Multiple(() =>
            {
                Assert.That(Vector3.Distance(wrist, WorkerThumb.Wrist with { X = side * WorkerThumb.Wrist.X }), Is.LessThan(0.01), "in reach, in front of the chest");
                Assert.That(wrist.Y, Is.GreaterThan(At("LowerArm").Y + 0.1), "the forearm is raised");
                Assert.That(thumb.Y, Is.GreaterThan(0.95), "the thumb is up");
                Assert.That(At("Thumb3").Y, Is.GreaterThan(new[] { "Index2", "Index3", "Index4", "Middle2", "Pinky2" }.Max(f => At(f).Y)), "above the fist");
                foreach (var finger in new[] { "Index", "Middle", "Ring", "Pinky" })
                {
                    var (first, tip) = (At(finger + "3") - At(finger + "2"), At(finger + "4") - At(finger + "3"));
                    Assert.That(Vector3.Dot(Vector3.Normalize(tip), Vector3.Normalize(knuckle - wrist)), Is.LessThan(-0.3), finger + " is closed");
                    Assert.That(side * (At(finger + "4") - At(finger + "2")).X, Is.LessThan(0.06), finger + " towards the palm");
                }
            });
        }

        [Test]
        public void TheThumbRisesBeforeTheSummaryAndGoesDownAgain()
        {
            Assert.That(new MoodBody(WorkerMood.Cheerful, "snow", new Random(1)).AfterStation, Is.EqualTo(WorkerMove.GoodJob));
            Assert.That(new MoodBody(WorkerMood.Grumpy, "snow", new Random(1)).AfterStation, Is.EqualTo(WorkerMove.Nod));
            var moves = new WorkerMoves();
            moves.Play(WorkerMove.GoodJob);
            var up = 0.0;
            for (var t = 0.0; t < 2; t += Dt)
            {
                moves.Tick(Dt);
                up += moves.Thumb >= 1 && t < UiFlow.SummaryDelaySeconds ? Dt : 0;
                Assert.That(moves.Weight, Is.Zero, "no clip under it");
            }
            Assert.That(up, Is.GreaterThan(0.5), "seen before the summary covers him");
            Assert.That((moves.Thumb, moves.Current), Is.EqualTo((0.0, (WorkerMove?)null)));
        }

        [Test]
        public void TheSpringyWalkKeepsTimeWithTheSteps()
        {
            var glb = new WorkerGlb();
            int Bone(string name) => glb.Bones.ToList().FindIndex(b => b.Name == name);
            var (left, right, chest) = (Bone("Foot.L"), Bone("Foot.R"), Bone("Chest"));
            var (body, clock) = (new MoodBody(WorkerMood.Cheerful, "extreme_heat", new Random(1)), new HvGame.Audio.StepClock());
            const double speed = 1.4, seconds = 1.333;
            var (steps, low, high) = (new List<double>(), new List<double>(), new List<double>());
            for (var i = 0; i < 480; i++)
            {
                var pose = glb.Pose("Walk", (float)(i * Dt * WorkerBlend.WalkTimeScale(speed) % seconds));
                body.Tick(Dt, Hush.None, true, pose[left].At.Z - pose[right].At.Z, false);
                if (clock.Tick(Dt, 0, -speed * i * Dt, 0, (pose[left].At.Y, pose[right].At.Y), true, out _))
                {
                    steps.Add(body.Bounce);
                }
                (pose[chest].At.Y < 1.27f ? low : high).Add(body.Bounce);
            }
            Assert.That(steps, Has.Count.GreaterThan(8));
            Assert.That(steps.Skip(1), Is.All.LessThan(0.75 * MoodBody.BounceM), "on the way down when a foot lands");
            Assert.That(low.Average(), Is.LessThan(0.3 * high.Average()), "low where the walk is low: it adds to it");
        }

        [Test]
        public void TheWalkSaysTheMood()
        {
            double[] Walk(WorkerMood mood, string weather, Hush hush = Hush.None)
            {
                var body = new MoodBody(mood, weather, new Random(1));
                double bounce = 0;
                for (var i = 0; i < 300; i++)
                {
                    body.Tick(Dt, hush, true, 0.68 * Math.Sin(i * 0.1), true);
                    bounce = Math.Max(bounce, body.Bounce);
                }
                return new[] { bounce, body.HeadPitch, body.Shoulders };
            }
            Assert.Multiple(() =>
            {
                Assert.That(Walk(WorkerMood.Cheerful, "extreme_heat")[0], Is.InRange(0.01, MoodBody.BounceM), "springy");
                Assert.That(Walk(WorkerMood.Cheerful, "snow")[0], Is.Zero, "not on snow");
                Assert.That(Walk(WorkerMood.Cheerful, "extreme_heat", Hush.Danger), Is.All.Zero, "nor near danger");
                Assert.That(Walk(WorkerMood.Quiet, "volcanic_ash")[1], Is.GreaterThan(0.2), "the eyes on slippery ground");
                Assert.That(Walk(WorkerMood.Grumpy, "heavy_rain")[2], Is.GreaterThan(0.3), "shoulders up");
                Assert.That(Walk(WorkerMood.Grumpy, "extreme_heat")[2], Is.LessThan(-0.15), "shoulders low");
            });
        }

        [Test]
        public void TheHandsReachTheirPlaceAndNoArmGoesThroughTheBody([ValueSource(nameof(WithHands))] MoodGesture gesture)
        {
            Vector3? lastWrist = null;
            Assert.Multiple(() =>
            {
                for (var f = 0.0; f <= 1.0001; f += 0.01)
                {
                    var (right, left) = MoodBody.Hands(gesture, f);
                    foreach (var (hand, isRight) in new[] { (right, true), (left, false) }.Where(h => h.Item1 != null))
                    {
                        var arm = Arm(hand!.Value, isRight);
                        Assert.That(Vector3.Distance(arm.Wrist, hand.Value.Wrist), Is.LessThan(0.03), $"{f:F2}: within reach");
                        for (var k = 0f; k <= 1; k += 0.1f)
                        {
                            foreach (var p in new[] { Vector3.Lerp(arm.Elbow, arm.Wrist, k), Vector3.Lerp(arm.Wrist, arm.Fingers, k) })
                            {
                                var chest = MathF.Pow(p.X / 0.135f, 2) + MathF.Pow((p.Z + 0.055f) / 0.115f, 2);
                                Assert.That(p.Y is < 0.9f or > 1.4f || chest > 1, $"{f:F2}: {p:F3} is inside the chest");
                                var head = (p - new Vector3(0, 1.62f, -0.045f)) / new Vector3(0.1f, 0.15f, 0.115f);
                                Assert.That(head.Length(), Is.GreaterThan(1), $"{f:F2}: {p:F3} is inside the head");
                            }
                        }
                        if (isRight)
                        {
                            Assert.That(lastWrist == null || Vector3.Distance(lastWrist.Value, arm.Wrist) < 0.075, $"{f:F2}: no jump");
                            lastWrist = arm.Wrist;
                        }
                    }
                }
            });
        }

        [Test]
        public void HeDrinksFromTheMouthOfTheBottle()
        {
            var (mouth, along, seen) = MoodBody.Bottle(0.55);
            Assert.Multiple(() =>
            {
                Assert.That(seen);
                Assert.That(Vector3.Distance(mouth, MoodBody.Mouth), Is.LessThan(0.005));
                Assert.That(along.Y, Is.GreaterThan(0), "tilted up");
                Assert.That(MoodBody.Bottle(0.05).Seen || MoodBody.Bottle(0.99).Seen, Is.False);
            });
        }

        /// <summary>Writes the posed body for a picture into the folder HVGAME_MOOD_POSES; not a test.</summary>
        [Test]
        public void WritePoses()
        {
            if (Environment.GetEnvironmentVariable("HVGAME_MOOD_POSES") is not { Length: > 0 } folder)
            {
                Assert.Ignore("only with HVGAME_MOOD_POSES");
                return;
            }
            Directory.CreateDirectory(folder);
            static List<string> Skin(IReadOnlyList<RigBone> bones)
            {
                var moves = bones.Select((b, i) => (Turn: b.Turn * Quaternion.Conjugate(Glb.Bones[i].Turn), Bone: b, Bind: Glb.Bones[i])).ToArray();
                return Glb.Vertices.Select(v => v.Joints.Zip(v.Weights, (j, w) =>
                    w * (Vector3.Transform(v.At - moves[j].Bind.At, moves[j].Turn) + moves[j].Bone.At)).Aggregate((a, b) => a + b))
                    .Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.X:F4} {p.Y:F4} {p.Z:F4}")).ToList();
            }
            File.WriteAllLines(Path.Combine(folder, "thumb-right.txt"), Skin(new WorkerThumb(Idle, false).Bones));
            File.WriteAllLines(Path.Combine(folder, "thumb-left.txt"), Skin(new WorkerThumb(Idle, true).Bones));
            foreach (var gesture in WithHands)
            {
                foreach (var f in new[] { 0.2, 0.5, 0.7 })
                {
                    var bones = Pose(gesture, f);
                    var lines = Skin(bones);
                    if (gesture == MoodGesture.Drink)
                    {
                        var (mouth, along, _) = MoodBody.Bottle(f);
                        lines.AddRange(Enumerable.Range(0, 400).Select(i => mouth + along * MoodBody.BottleM * i / 400f)
                            .Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.X:F4} {p.Y:F4} {p.Z:F4}")));
                    }
                    File.WriteAllLines(Path.Combine(folder, $"{gesture}-{f * 100:F0}.txt"), lines);
                }
            }
        }

        // The arms turned as WorkerGestures turns them: each bone by the shortest way, its children with it.
        private static List<RigBone> Pose(MoodGesture gesture, double f)
        {
            var bones = Idle.ToList();
            void Point(string name, Vector3 along)
            {
                var at = bones.FindIndex(b => CasualtyRig.Plain(b.Name) == name);
                var turn = CasualtyRig.Between(Vector3.Transform(Vector3.UnitY, bones[at].Turn), Vector3.Normalize(along));
                var pivot = bones[at].At;
                for (var i = 0; i < bones.Count; i++)
                {
                    var k = i;
                    while (k >= 0 && k != at)
                    {
                        k = bones[k].Parent;
                    }
                    if (k == at)
                    {
                        bones[i] = bones[i] with { At = pivot + Vector3.Transform(bones[i].At - pivot, turn), Turn = turn * bones[i].Turn };
                    }
                }
            }
            var (right, left) = MoodBody.Hands(gesture, f);
            foreach (var (hand, end) in new[] { (right, "R"), (left, "L") })
            {
                if (hand is { } h)
                {
                    var arm = Arm(h, end == "R");
                    Point("UpperArm" + end, arm.Elbow - arm.Shoulder);
                    Point("LowerArm" + end, arm.Wrist - arm.Elbow);
                    Point("Wrist" + end, h.Fingers);
                }
            }
            return bones;
        }
    }
}
