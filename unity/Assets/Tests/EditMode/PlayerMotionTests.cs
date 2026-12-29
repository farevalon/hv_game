using System;
using HvGame.Game;
using NUnit.Framework;

namespace HvGame.Tests
{
    /// <summary>T-89: the movement maths, above all the area limit area/2 − 0.3 (web/js/main.js).</summary>
    public class PlayerMotionTests
    {
        private const float Eps = 1e-4f;

        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [TestCase(-1, 0)]
        [TestCase(0, -1)]
        [TestCase(-7.5 + 1.2, 4.0 - 8.5)]
        public void YawTowardsWalksAlongTheDirection(double dx, double dz)
        {
            var yaw = PlayerMotion.YawTowards(dx, dz);
            var (sx, sz) = PlayerMotion.Step(0f, 1f, yaw, false, 1f);
            var length = Math.Sqrt(dx * dx + dz * dz);
            Assert.AreEqual(dx / length * PlayerMotion.WalkSpeed, sx, Eps);
            Assert.AreEqual(dz / length * PlayerMotion.WalkSpeed, sz, Eps);
            Assert.AreEqual(0f, PlayerMotion.YawTowards(0, 0));
        }

        [TestCase(0.0)]
        [TestCase(1.0)]
        [TestCase(-2.5)]
        [TestCase(3.0)]
        public void V1YawFacesTheSameWay(double v1Yaw)
        {
            // controls.js: the rig looks along (-sin yaw, -cos yaw); lookAt(x, z) sets yaw = atan2(-dx, -dz).
            var yaw = PlayerMotion.FromV1Yaw(v1Yaw);
            var (sx, sz) = PlayerMotion.Step(0f, 1f, yaw, false, 1f);
            Assert.AreEqual(-Math.Sin(v1Yaw) * PlayerMotion.WalkSpeed, sx, Eps);
            Assert.AreEqual(-Math.Cos(v1Yaw) * PlayerMotion.WalkSpeed, sz, Eps);
            Assert.LessOrEqual(Math.Abs(yaw), Math.PI + Eps);
            Assert.AreEqual(PlayerMotion.YawTowards(3, -4), PlayerMotion.FromV1Yaw(Math.Atan2(-3, 4)), Eps);
        }

        [Test]
        public void PointerLookWaitsForTheLockToSettle()
        {
            // T-261: the lock click's own pointer move must not turn the view.
            var settle = new PointerLookSettle();
            Assert.IsFalse(settle.Allow(false), "unlocked: no pointer look");
            Assert.IsFalse(settle.Allow(true), "the frame the lock is taken");
            Assert.IsFalse(settle.Allow(true), "the next frame");
            Assert.IsTrue(settle.Allow(true));
            Assert.IsTrue(settle.Allow(true));
            Assert.IsFalse(settle.Allow(false), "Esc released the lock");
            Assert.IsFalse(settle.Allow(true), "a new lock settles again");
            Assert.IsFalse(settle.Allow(true));
            Assert.IsTrue(settle.Allow(true));
        }

        [Test]
        public void PlayerIsInPlayWithoutTheLock()
        {
            // T-263, main.js controls.enabled: in play from the spawn; keys move before the first click.
            var activity = new PlayActivity();
            Assert.IsTrue(activity.Update(false, true), "in play from the spawn, unlocked");
            Assert.IsTrue(activity.Update(false, true), "stays in play while unlocked");
            Assert.IsTrue(activity.Update(true, true), "the click takes the lock");
            Assert.IsFalse(activity.Update(false, true), "the browser's Esc releases the lock during play: pause");
            Assert.IsFalse(activity.Update(false, false), "the pause screen is open");
            Assert.IsTrue(activity.Update(false, true), "Resume closes it: keys move again, unlocked");
        }

        [Test]
        public void PanelReleasingTheLockIsNotALoss()
        {
            var activity = new PlayActivity();
            activity.Update(true, true);
            Assert.IsTrue(activity.Update(true, false), "a panel opens (input off) while the lock still holds");
            Assert.IsTrue(activity.Update(false, false), "the panel released the lock: not a loss");
            Assert.IsTrue(activity.Update(false, true), "the panel closed: in play, unlocked");
        }

        [Test]
        public void AFreePointerNeedsNoLock()
        {
            var activity = new PlayActivity();
            activity.Update(true, true, true);
            Assert.IsTrue(activity.Update(false, true, true), "remote desktop mouse: letting go of the lock is no loss");
            activity.Update(true, true);
            Assert.IsFalse(activity.Update(false, true), "without the option it is");
        }

        [Test]
        public void ClickResumesAfterALostLock()
        {
            var activity = new PlayActivity();
            activity.Update(true, true);
            Assert.IsFalse(activity.Update(false, true));
            activity.Resume();
            Assert.IsTrue(activity.InPlay, "a click on the view resumes (main.js resume)");
            Assert.IsTrue(activity.Update(false, true), "and the unlocked frame after it is no new loss");
        }

        [Test]
        public void ResumeClickWantsTheLockInTheFrameThePauseCloses()
        {
            // T-269: the WebGL plugin asks for the lock when Want turns true right after a click on a panel. Esc
            // during play: the lock is lost and the pause screen opens (input off): Want stays false, so a click on
            // the pause card asks for nothing. Resume closes it: Want turns true in that very frame (the click's
            // activation is still valid), and the lock landing a frame later is no loss and keeps the player in play.
            var activity = new PlayActivity();
            Assert.IsTrue(PlayActivity.WantsLock(true, activity.Update(true, true)), "in play, locked");
            Assert.IsFalse(PlayActivity.WantsLock(true, activity.Update(false, true)), "Esc: the lock is lost");
            Assert.IsFalse(PlayActivity.WantsLock(false, activity.Update(false, false)), "pause screen open");
            Assert.IsFalse(PlayActivity.WantsLock(false, activity.Update(false, false)), "a click on the card");
            Assert.IsTrue(PlayActivity.WantsLock(true, activity.Update(false, true)), "Resume closed it: Want on");
            Assert.IsTrue(PlayActivity.WantsLock(true, activity.Update(true, true)), "the lock lands: in play");
            Assert.IsTrue(activity.Update(true, true));
        }

        [Test]
        public void KeyboardResumeWantsTheLockButPlaysUnlocked()
        {
            // Enter on Resume: Want turns true as well, but the plugin asks only after a click (a key is no click),
            // so the run goes on unlocked with the "Click to look around" hint.
            var activity = new PlayActivity();
            activity.Update(true, true);
            activity.Update(false, true);
            activity.Update(false, false);
            var inPlay = activity.Update(false, true);
            Assert.IsTrue(PlayActivity.WantsLock(true, inPlay));
            Assert.IsTrue(PlayActivity.ShowLookHint(inPlay, true, false, false));
        }

        [TestCase(true, true, true)]
        [TestCase(false, true, false)]
        [TestCase(true, false, false)]
        [TestCase(false, false, false)]
        public void WantsLockOnlyInPlayWithoutAPanel(bool inputEnabled, bool inPlay, bool expected)
        {
            Assert.AreEqual(expected, PlayActivity.WantsLock(inputEnabled, inPlay));
        }

        [TestCase(true, true, false, false, true)]
        [TestCase(true, true, true, false, false)]
        [TestCase(true, false, false, false, false)]
        [TestCase(false, true, false, false, false)]
        [TestCase(true, true, false, true, false)]
        public void LookHintShowsOnlyInPlayUnlocked(bool inPlay, bool inputEnabled, bool locked, bool gamepad,
            bool expected)
        {
            Assert.AreEqual(expected, PlayActivity.ShowLookHint(inPlay, inputEnabled, locked, gamepad));
        }

        [Test]
        public void LimitIsHalfTheAreaMinusTheMargin()
        {
            Assert.AreEqual(9.7f, PlayerMotion.Limit(20), Eps);
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayerMotion.Limit(0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayerMotion.Limit(double.NaN));
        }

        [Test]
        public void ClampStepKeepsThePlayerInsideTheLimit()
        {
            var limit = PlayerMotion.Limit(20);
            var rng = new Random(89);
            for (var i = 0; i < 2000; i++)
            {
                var x = (float)(rng.NextDouble() * 2 - 1) * limit;
                var z = (float)(rng.NextDouble() * 2 - 1) * limit;
                var dx = (float)(rng.NextDouble() * 2 - 1) * 30;
                var dz = (float)(rng.NextDouble() * 2 - 1) * 30;
                var (sx, sz) = PlayerMotion.ClampStep(x, z, dx, dz, limit);
                Assert.LessOrEqual(Math.Abs(x + sx), limit + Eps);
                Assert.LessOrEqual(Math.Abs(z + sz), limit + Eps);
            }
        }

        [Test]
        public void ClampStepLetsTheOtherAxisSlide()
        {
            var (dx, dz) = PlayerMotion.ClampStep(9.7f, 0f, 1f, 0.5f, 9.7f);
            Assert.AreEqual(0f, dx, Eps);
            Assert.AreEqual(0.5f, dz, Eps);
        }

        [Test]
        public void StepFollowsTheHeadingAtWalkAndRunSpeed()
        {
            var (dx, dz) = PlayerMotion.Step(0, 1, 0, false, 1);
            Assert.AreEqual(0f, dx, Eps);
            Assert.AreEqual(PlayerMotion.WalkSpeed, dz, Eps);
            (dx, dz) = PlayerMotion.Step(0, 1, (float)(Math.PI / 2), true, 0.5f);
            Assert.AreEqual(PlayerMotion.RunSpeed / 2, dx, Eps);
            Assert.AreEqual(0f, dz, Eps);
            (dx, dz) = PlayerMotion.Step(1, 0, 0, false, 1); // strafe right at heading +z is +x
            Assert.AreEqual(PlayerMotion.WalkSpeed, dx, Eps);
            Assert.AreEqual(0f, dz, Eps);
        }

        [Test]
        public void StepTimeIsCappedLikeMainJs()
        {
            Assert.AreEqual(0.1f, PlayerMotion.MaxStepSeconds, "main.js: Math.min(clock.getDelta(), 0.1)");
            Assert.AreEqual(GameRunner.MaxFrameSeconds, PlayerMotion.MaxStepSeconds, "player and rules use one cap");
        }

        [Test]
        public void DiagonalsAreNotFaster()
        {
            var (dx, dz) = PlayerMotion.Step(1, 1, 0.3f, false, 1);
            Assert.AreEqual(PlayerMotion.WalkSpeed, Math.Sqrt(dx * dx + dz * dz), Eps);
            Assert.AreEqual((0f, 0f), PlayerMotion.Step(0, 0, 0, true, 1));
        }

        [Test]
        public void LookScalesPointerAndStickAndClampsPitch()
        {
            var (yaw, pitch) = PlayerMotion.Look(0, 0, 100, 0, true, 1);
            Assert.AreEqual(100 * PlayerMotion.MouseRadiansPerPixel, yaw, Eps);
            (yaw, _) = PlayerMotion.Look(0, 0, 1, 0, false, 0.1f);
            Assert.AreEqual(PlayerMotion.StickRadiansPerSecond * 0.1f, yaw, Eps);
            (_, pitch) = PlayerMotion.Look(0, 0, 0, -10000, true, 1);
            Assert.AreEqual(PlayerMotion.MaxPitch, pitch, Eps, "moving the mouse down looks down, up to the limit");
            (_, pitch) = PlayerMotion.Look(0, 0, 0, 10000, true, 1);
            Assert.AreEqual(-PlayerMotion.MaxPitch, pitch, Eps);
        }
    }
}
