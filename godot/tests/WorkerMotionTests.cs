#nullable enable

using HvGame.Player;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-384: steps that do not slide, calm standing, the shade at the feet and the painted pictures.</summary>
    public class WorkerMotionTests
    {
        private static readonly WorkerGlb Glb = new();

        [TestCase("Walk", WorkerBlend.WalkClipMps)]
        [TestCase("Run", WorkerBlend.RunClipMps)]
        public void TheStandingFootMovesBackAsFastAsTheWorkerWalks(string clip, double pace)
        {
            var speeds = new List<double>();
            const float dt = 0.01f;
            foreach (var foot in new[] { "Foot.L", "Foot.R" })
            {
                var i = Glb.Bones.ToList().FindIndex(b => b.Name == foot);
                var path = Enumerable.Range(0, clip == "Walk" ? 133 : 79).Select(k => Glb.Pose(clip, k * dt)[i].At).ToList();
                var ground = path.Min(p => p.Y);
                speeds.AddRange(path.Zip(path.Skip(1)).Where(p => p.First.Y < ground + 0.012f && p.Second.Y < ground + 0.012f)
                    .Select(p => (double)(p.Second.Z - p.First.Z) / dt)); // facing -z: the foot moves to +z
            }
            speeds.Sort();
            Assert.That(speeds[speeds.Count / 2], Is.EqualTo(pace).Within(0.06 * pace));
            var speed = clip == "Walk" ? PlayerMotion.WalkSpeed : PlayerMotion.RunSpeed;
            var scale = clip == "Walk" ? WorkerBlend.WalkTimeScale(speed) : WorkerBlend.RunTimeScale(speed);
            Assert.That(scale * pace, Is.EqualTo(speed).Within(1e-9), "not clamped at the game's speeds");
        }

        private static WorkerMotion Walked(double right, double ahead)
        {
            var motion = new WorkerMotion();
            for (var i = 0; i < 90; i++)
            {
                motion.Update(right / 60, ahead / 60, 0, 1 / 60.0);
            }
            return motion;
        }

        [Test]
        public void TheLegsTurnTowardsTheWay()
        {
            Assert.That((Walked(0, 2.2).Legs, Walked(0, 2.2).Backwards), Is.EqualTo((0.0, false)));
            Assert.That((Walked(0, -2.2).Legs, Walked(0, -2.2).Backwards), Is.EqualTo((0.0, true)));
            Assert.That(Walked(1, 1).Legs, Is.EqualTo(-Math.PI / 4).Within(0.01), "to the right: a negative yaw");
            Assert.That(Walked(-1, -1).Legs, Is.EqualTo(-Math.PI / 4).Within(0.01), "back and left: backwards on the same diagonal");
            Assert.That(Walked(-1, -1).Backwards, Is.True);
            Assert.That(Walked(2, 0).Legs, Is.EqualTo(-WorkerMotion.MaxTurn).Within(0.01));
            var motion = Walked(2, 0);
            for (var i = 0; i < 90; i++)
            {
                motion.Update(0, 0, 1, 1 / 60.0);
            }
            Assert.That(motion.Legs, Is.EqualTo(0), "straight again when standing");
        }

        [Test]
        public void StandingIsCalm()
        {
            var motion = new WorkerMotion();
            var (moved, last) = (0.0, 0.0);
            for (var i = 0; i < 3600; i++)
            {
                motion.Update(0, 0, 1, 1 / 60.0);
                Assert.That(Math.Abs(motion.Breath) + Math.Abs(motion.Lean) + Math.Abs(motion.Glance), Is.LessThan(0.1), "small");
                Assert.That(i == 0 ? 0 : Math.Abs(motion.Glance - last) * 60, Is.LessThan(0.1), "slow");
                (moved, last) = (Math.Max(moved, Math.Abs(motion.Breath)), motion.Glance);
            }
            Assert.That(moved, Is.GreaterThan(0.01), "it breathes");
            motion.Update(0, 0, 0, 1 / 60.0);
            Assert.That((Math.Abs(motion.Breath), Math.Abs(motion.Lean)), Is.EqualTo((0.0, 0.0)), "not while something else moves the body");
        }

        [Test]
        public void TheShadeLiesUnderWhatTouchesTheGround()
        {
            float Dark(string clip, float at, string bone)
            {
                var i = Glb.Bones.ToList().FindIndex(b => b.Name == bone);
                return ShadeSpots.All.Single(s => s.Bone == bone).Darkness(Glb.Pose(clip, at)[i].At.Y);
            }
            Assert.That(ShadeSpots.All.Select(s => Glb.Bones.Any(b => b.Name == s.Bone)), Is.All.True);
            Assert.That(Dark("Idle", 0, "Foot.L"), Is.GreaterThan(0.5));
            Assert.That(Dark("Idle", 0, "Hips") + Dark("Idle", 0, "Head"), Is.EqualTo(0));
            Assert.That(Dark("Death", 9, "Hips"), Is.GreaterThan(0.3), "the lying body");
            Assert.That(Dark("Death", 9, "Chest"), Is.GreaterThan(0.3));
            Assert.That(ShadeSpots.All[0].Darkness(1.0f), Is.EqualTo(0), "none below somebody on a ladder");
        }

        [Test]
        public void TheClothIsSeamlessReliefWithoutColour()
        {
            var cloth = WorkerPaint.Cloth();
            const int n = WorkerPaint.Size;
            double Step(int a, int b) => Math.Abs(cloth[3 * a] - cloth[3 * b]);
            var inside = Enumerable.Range(0, n).Average(y => Step(y * n + 100, y * n + 101));
            var seam = Enumerable.Range(0, n).Average(y => Step(y * n + n - 1, y * n));
            Assert.That(seam, Is.LessThan(3 * inside + 1));
            foreach (var channel in new[] { 0, 1 })
            {
                Assert.That(Enumerable.Range(0, n * n).Average(i => cloth[3 * i + channel]), Is.EqualTo(127.5).Within(3), "level on average");
            }
            Assert.That(Enumerable.Range(0, n * n).Min(i => cloth[3 * i + 2]), Is.GreaterThan(190), "gentle folds");
        }

        [Test]
        public void TheFaceHasOpenOrClosedEyesAndEndsInTheSkin()
        {
            int White(byte[] face) => Enumerable.Range(0, face.Length / 4).Count(i => face[4 * i + 3] > 200 && face[4 * i] > 200 && face[4 * i + 2] > 180);
            var (open, closed) = (WorkerPaint.Face(false), WorkerPaint.Face(true));
            Assert.That(White(open), Is.InRange(60, 600));
            Assert.That(White(closed), Is.EqualTo(0));
            for (var i = 0; i < WorkerPaint.Size; i++)
            {
                foreach (var edge in new[] { i, i * WorkerPaint.Size, i * WorkerPaint.Size + WorkerPaint.Size - 1, (WorkerPaint.Size - 1) * WorkerPaint.Size + i })
                {
                    Assert.That(open[4 * edge + 3], Is.EqualTo(0), "clear at the edge, where the back of the head begins");
                }
            }
        }

        /// <summary>T-480: the face went right through the head, and its mouth showed on the back of the neck. The back has a picture of its own now: skin with the neck's shade.</summary>
        [Test]
        public void TheBackOfTheHeadHasNoFace([Values(false, true)] bool closed)
        {
            const int n = WorkerPaint.Size;
            var (face, head) = (WorkerPaint.Face(closed), WorkerPaint.Head(closed));
            Assert.That(head, Has.Length.EqualTo(2 * face.Length));
            for (var i = 0; i < n * n; i++)
            {
                var (x, y) = (i % n, i / n);
                int Left(int channel) => head[4 * (y * 2 * n + x) + channel];
                int Right(int channel) => head[4 * (y * 2 * n + n + x) + channel];
                for (var channel = 0; channel < 4; channel++)
                {
                    if (Left(channel) != face[4 * i + channel])
                    {
                        Assert.Fail($"the face in front has changed at {x}, {y}");
                    }
                }
                if (Right(3) > 90 || (Right(3) > 0 && Right(0) > 0x60))
                {
                    Assert.Fail($"more than a shade at the back, at {x}, {y}: {Right(0)} {Right(1)} {Right(2)}, {Right(3)}");
                }
            }
        }
    }
}
