using System;
using HvGame.Game;
using NUnit.Framework;

namespace HvGame.Tests
{
    /// <summary>
    /// T-265: the camera maths of web/js/controls.js (third person by default behind and above the shoulder, pulled in
    /// by an obstacle, kept above the ground; V toggles; first person at the eye) and player.js's idle/walk/run blend.
    /// </summary>
    public class ThirdPersonCameraTests
    {
        private const float Eps = 1e-4f;

        [Test]
        public void V1sOffsetsAndDistances()
        {
            // controls.js:10-15: pivot 1.6 m, THIRD_PERSON { side 0.45, up 0.35, back 3.0 }, margin 0.2, min 0.35.
            Assert.AreEqual(1.6f, ThirdPersonCamera.PivotHeight);
            Assert.AreEqual(0.45f, ThirdPersonCamera.Side);
            Assert.AreEqual(0.35f, ThirdPersonCamera.Up);
            Assert.AreEqual(3.0f, ThirdPersonCamera.Back);
            Assert.AreEqual(0.2f, ThirdPersonCamera.Margin);
            Assert.AreEqual(0.35f, ThirdPersonCamera.MinDistance);
            Assert.AreEqual(Math.Sqrt(0.45 * 0.45 + 0.35 * 0.35 + 9), ThirdPersonCamera.MaxDistance, Eps);
        }

        [Test]
        public void ThirdPersonSitsBehindAndAboveTheRightShoulderAtLevelPitch()
        {
            var (x, y, z) = ThirdPersonCamera.LocalPosition(ViewMode.Third, 0f, null);
            Assert.AreEqual(0.45f, x, Eps);
            Assert.AreEqual(1.6f + 0.35f, y, Eps);
            Assert.AreEqual(-3.0f, z, Eps);
        }

        [Test]
        public void LookingDownRaisesTheCameraAndLookingUpLowersIt()
        {
            var level = ThirdPersonCamera.LocalPosition(ViewMode.Third, 0f, null).Y;
            Assert.Greater(ThirdPersonCamera.LocalPosition(ViewMode.Third, 0.5f, null).Y, level);
            Assert.Less(ThirdPersonCamera.LocalPosition(ViewMode.Third, -0.3f, null).Y, level);
            var (dx, dy, dz) = ThirdPersonCamera.Direction(0.7f);
            Assert.AreEqual(1f, Math.Sqrt(dx * dx + dy * dy + dz * dz), Eps);
        }

        [Test]
        public void AnObstaclePullsTheCameraInFrontOfIt()
        {
            Assert.AreEqual(ThirdPersonCamera.MaxDistance, ThirdPersonCamera.Distance(0f, null), Eps);
            Assert.AreEqual(1.5f - 0.2f, ThirdPersonCamera.Distance(0f, 1.5f), Eps);
            // A hit beyond the full distance changes nothing; one at the pivot keeps the minimum distance.
            Assert.AreEqual(ThirdPersonCamera.MaxDistance, ThirdPersonCamera.Distance(0f, 10f), Eps);
            Assert.AreEqual(0.35f, ThirdPersonCamera.Distance(0f, 0.1f), Eps);
            var (x, y, z) = ThirdPersonCamera.LocalPosition(ViewMode.Third, 0f, 1.5f);
            var fromPivot = Math.Sqrt(x * x + (y - 1.6f) * (y - 1.6f) + z * z);
            Assert.AreEqual(1.3f, fromPivot, Eps);
        }

        [Test]
        public void LookingFarUpKeepsTheCameraAboveTheGround()
        {
            // Pitch −1.4 (looking up) points the offset down: the camera stops 0.3 m above the feet (controls.js:227).
            var (_, y, _) = ThirdPersonCamera.LocalPosition(ViewMode.Third, -1.4f, null);
            Assert.AreEqual(0.3f, y, 1e-3f);
            Assert.GreaterOrEqual(ThirdPersonCamera.Distance(-1.4f, null), ThirdPersonCamera.MinDistance);
        }

        [Test]
        public void FirstPersonPutsTheCameraAtTheEye()
        {
            var (x, y, z) = ThirdPersonCamera.LocalPosition(ViewMode.First, 0.8f, 0.5f);
            Assert.AreEqual((0f, PlayerMotion.EyeHeight, 0f), (x, y, z));
            Assert.AreEqual(0f, ThirdPersonCamera.AimSkip(ViewMode.First, 3f));
        }

        [Test]
        public void VTogglesAndVrStaysInFirstPerson()
        {
            Assert.AreEqual(ViewMode.First, ThirdPersonCamera.Next(ViewMode.Third));
            Assert.AreEqual(ViewMode.Third, ThirdPersonCamera.Next(ViewMode.First));
            Assert.AreEqual(ViewMode.First, ThirdPersonCamera.Next(ViewMode.First, allowThirdPerson: false));
            Assert.AreEqual(default(ViewMode), ViewMode.Third, "third person is the default, as on /play/");
        }

        [Test]
        public void ThirdPersonAimSkipsHitsBetweenCameraAndPivot()
        {
            // main.js:301: behind = camera-to-pivot distance − 0.3.
            Assert.AreEqual(ThirdPersonCamera.MaxDistance - 0.3f,
                ThirdPersonCamera.AimSkip(ViewMode.Third, ThirdPersonCamera.MaxDistance), Eps);
            Assert.AreEqual(0f, ThirdPersonCamera.AimSkip(ViewMode.Third, 0.2f));
        }

        [Test]
        public void WorkerBlendFollowsTheSpeedLikePlayerJs()
        {
            var blend = new WorkerBlend();
            Assert.AreEqual((1f, 0f, 0f), (blend.Idle, blend.Walk, blend.Run));
            for (var i = 0; i < 200; i++)
            {
                blend.Update(PlayerMotion.WalkSpeed, 0.02f);
            }
            Assert.AreEqual(0f, blend.Idle, 1e-3);
            Assert.AreEqual(1f, blend.Walk, 1e-3);
            Assert.AreEqual(0f, blend.Run, 1e-3);
            for (var i = 0; i < 200; i++)
            {
                blend.Update(PlayerMotion.RunSpeed, 0.02f);
            }
            Assert.AreEqual(1f, blend.Run, 1e-3);
            blend.Update(0f, 0.05f);
            Assert.Greater(blend.Idle, 0f);
            Assert.Less(blend.Idle, 1f, "eased, not a jump");
            Assert.AreEqual(0.7f, WorkerBlend.WalkTimeScale(0.5f), Eps);
            Assert.AreEqual(PlayerMotion.WalkSpeed / 1.8f, WorkerBlend.WalkTimeScale(PlayerMotion.WalkSpeed), Eps);
            Assert.AreEqual(1.0f, WorkerBlend.RunTimeScale(PlayerMotion.RunSpeed), Eps);
            Assert.AreEqual(PlayerMotion.WalkSpeed / 1.31f, WorkerBlend.WalkPace(PlayerMotion.WalkSpeed), Eps); // the desktop game's (T-481)
            Assert.AreEqual(PlayerMotion.RunSpeed / 3.13f, WorkerBlend.RunPace(PlayerMotion.RunSpeed), Eps);
        }

        [TestCase("CharacterArmature|Idle", "Idle", true)]
        [TestCase("CharacterArmature_Walk", "Walk", true)]
        [TestCase("Walk", "Walk", true)]
        [TestCase("CharacterArmature|Idle_Neutral", "Idle", false)]
        [TestCase("CharacterArmature|Run_Back", "Run", false)]
        public void ClipNamesMatchTheGlbsAnimations(string imported, string clip, bool match)
        {
            Assert.AreEqual(match, WorkerBlend.IsClip(imported, clip));
        }
    }
}
