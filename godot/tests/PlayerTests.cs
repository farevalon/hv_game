#nullable enable

using HvGame.Player;
using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-295: the desktop player's pure parts: v1's movement and look (controls.js), the third-person camera with its
    /// pull-in, the worker's clip blend, the footprint mover's bump (the contact rule's input) and the InputMap.
    /// </summary>
    public class PlayerTests
    {
        [Test]
        public void ForwardIsMinusZAtYawZeroAndDiagonalsAreNormalised()
        {
            var (dx, dz) = PlayerMotion.Step(1, 0, 0, false, 1);
            Assert.That(dx, Is.EqualTo(0).Within(1e-12));
            Assert.That(dz, Is.EqualTo(-PlayerMotion.WalkSpeed).Within(1e-12), "the rig looks along -z (three.js, Godot)");
            (dx, dz) = PlayerMotion.Step(0, 1, 0, false, 1);
            Assert.That(dx, Is.EqualTo(PlayerMotion.WalkSpeed).Within(1e-12), "strafe right is +x");
            (dx, dz) = PlayerMotion.Step(1, 1, 0.7, true, 0.5);
            Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(PlayerMotion.RunSpeed * 0.5).Within(1e-12));
            (dx, dz) = PlayerMotion.Step(0.5, 0, 0, false, 1);
            Assert.That(dz, Is.EqualTo(-PlayerMotion.WalkSpeed * 0.5).Within(1e-12), "a half-deflected stick walks slower");
            Assert.That(PlayerMotion.Step(0, 0, 0, false, 1), Is.EqualTo((0.0, 0.0)));
        }

        [Test]
        public void LookTurnsLikeControlsJsAndClampsThePitch()
        {
            var (yaw, pitch) = PlayerMotion.Look(0, 0, 100, -100, true, 0.016);
            Assert.That(yaw, Is.EqualTo(-0.22).Within(1e-12), "pointer right turns right (yaw decreases)");
            Assert.That(pitch, Is.EqualTo(0.22).Within(1e-12), "pointer up looks up");
            (_, pitch) = PlayerMotion.Look(0, 0, 0, -10000, true, 0.016);
            Assert.That(pitch, Is.EqualTo(PlayerMotion.MaxPitch));
            (yaw, _) = PlayerMotion.Look(0, 0, 1, 0, false, 0.5);
            Assert.That(yaw, Is.EqualTo(-PlayerMotion.StickRadiansPerSecond * 0.5).Within(1e-12));
            Assert.That(PlayerMotion.Limit(20), Is.EqualTo(9.7).Within(1e-12), "main.js: area_m / 2 - 0.3");
            Assert.Throws<ArgumentOutOfRangeException>(() => PlayerMotion.Limit(0.5));
        }

        [Test]
        public void YawTowardsFacesThePoint()
        {
            var yaw = PlayerMotion.YawTowards(0, 0, 3, 0);
            var (dx, dz) = PlayerMotion.Step(1, 0, yaw, false, 1);
            Assert.That(dx, Is.GreaterThan(2.19));
            Assert.That(Math.Abs(dz), Is.LessThan(1e-9));
        }

        [Test]
        public void TheCameraIsPulledInByAnObstacleAndKeptAboveTheGround()
        {
            var max = ThirdPersonCamera.MaxDistance;
            Assert.That(max, Is.EqualTo(Math.Sqrt(0.45 * 0.45 + 0.35 * 0.35 + 9)).Within(1e-12));
            Assert.That(ThirdPersonCamera.Distance(0, null), Is.EqualTo(max).Within(1e-12));
            Assert.That(ThirdPersonCamera.Distance(0, 1.5), Is.EqualTo(1.3).Within(1e-12), "hit minus the margin");
            Assert.That(ThirdPersonCamera.Distance(0, 0.1), Is.EqualTo(ThirdPersonCamera.MinDistance));
            // Looking up a lot swings the camera down: it stays 0.3 m above the ground.
            var pitch = 1.2;
            var d = ThirdPersonCamera.Distance(pitch, null);
            var y = ThirdPersonCamera.PivotHeight + ThirdPersonCamera.Direction(pitch).Y * d;
            Assert.That(y, Is.EqualTo(ThirdPersonCamera.MinHeight).Within(1e-9));
            var first = ThirdPersonCamera.LocalOffset(ViewMode.First, 0.5, 0.2);
            Assert.That(first, Is.EqualTo((0.0, PlayerMotion.EyeHeight - ThirdPersonCamera.PivotHeight, 0.0)));
            Assert.That(ThirdPersonCamera.Next(ViewMode.Third), Is.EqualTo(ViewMode.First));
            Assert.That(ThirdPersonCamera.Next(ViewMode.First), Is.EqualTo(ViewMode.Third));
            Assert.That(ThirdPersonCamera.Next(ViewMode.First, allowThirdPerson: false), Is.EqualTo(ViewMode.First));
            Assert.That(ThirdPersonCamera.AimSkip(ViewMode.Third, 3.05), Is.EqualTo(2.75).Within(1e-12));
            Assert.That(ThirdPersonCamera.AimSkip(ViewMode.First, 3.05), Is.Zero);
        }

        [Test]
        public void ThePullInRayPointsAtTheCameraPitchedOnce()
        {
            // T-295 review: the camera sits at LocalOffset in the pivot's pitched frame, i.e. at that offset turned
            // once by the pitch in the rig's frame. Direction(pitch) must point there (the rig turns it by its yaw
            // only); turning it by the pivot's basis again (the bug) would aim the ray elsewhere.
            foreach (var pitch in new[] { -1.2, -0.6, 0.0, 0.4, 0.9, 1.2 })
            {
                var d = ThirdPersonCamera.Distance(pitch, null);
                var camera = ThirdPersonCamera.PivotToRig(pitch, ThirdPersonCamera.LocalOffset(ViewMode.Third, pitch, null));
                var (x, y, z) = ThirdPersonCamera.Direction(pitch);
                Assert.That(Math.Sqrt(x * x + y * y + z * z), Is.EqualTo(1).Within(1e-12), "a unit direction");
                Assert.That(camera.X, Is.EqualTo(x * d).Within(1e-12), $"x at pitch {pitch}");
                Assert.That(camera.Y, Is.EqualTo(y * d).Within(1e-12), $"y at pitch {pitch}");
                Assert.That(camera.Z, Is.EqualTo(z * d).Within(1e-12), $"z at pitch {pitch}");
                var twice = ThirdPersonCamera.PivotToRig(pitch, (x, y, z));
                if (pitch != 0)
                {
                    Assert.That(Math.Abs(twice.Y - y) + Math.Abs(twice.Z - z), Is.GreaterThan(1e-3),
                        "pitching twice moves the ray off the camera");
                }
            }
            // Looking up (positive pitch) lowers the camera, as in v1.
            Assert.That(ThirdPersonCamera.Direction(0.5).Y, Is.LessThan(ThirdPersonCamera.Direction(0).Y));
        }

        [Test]
        public void TheWorkerBlendsIdleWalkAndRunBySpeed()
        {
            var blend = new WorkerBlend();
            for (var i = 0; i < 200; i++)
            {
                blend.Update(PlayerMotion.WalkSpeed, 0.016);
            }
            Assert.That(blend.Walk, Is.EqualTo(1).Within(1e-3));
            Assert.That(blend.Idle + blend.Walk + blend.Run, Is.EqualTo(1).Within(1e-9));
            for (var i = 0; i < 200; i++)
            {
                blend.Update(PlayerMotion.RunSpeed, 0.016);
            }
            Assert.That(blend.Run, Is.EqualTo(1).Within(1e-3));
            Assert.That(blend.Running, Is.EqualTo(1).Within(1e-3));
            Assert.That(WorkerBlend.IsClip("CharacterArmature|Walk", "Walk"), Is.True);
            Assert.That(WorkerBlend.IsClip("CharacterArmature_Walk", "Walk"), Is.True);
            Assert.That(WorkerBlend.IsClip("Walk", "Walk"), Is.True);
            Assert.That(WorkerBlend.IsClip("CharacterArmature|Run", "Walk"), Is.False);
        }

        [Test]
        public void AMoveIntoAnObstacleStopsAtTheBodyAndIsABump()
        {
            var box = new Box(new Vec3(-1, 0, -3), new Vec3(1, 2, -2));
            var mover = new FootprintMover(9.7) { Obstacles = new[] { box } };
            mover.Move(0, -1);
            Assert.That(mover.Bumped, Is.False);
            var bumped = false;
            for (var i = 0; i < 20; i++)
            {
                mover.Move(0, -0.1); // frame-sized steps (at most 0.36 m at 0.1 s), as in v1
                bumped |= mover.Bumped;
            }
            Assert.That(bumped, Is.True);
            Assert.That(mover.Z, Is.EqualTo(-2 + Zones.BodyRadiusM).Within(1e-4), "the body touches the box");
            mover.Move(1, 0);
            Assert.That(mover.X, Is.EqualTo(1).Within(1e-9), "slides along the wall");
            mover.Move(100, 0);
            Assert.That(mover.X, Is.EqualTo(9.7), "the movement limit is not a bump");
            Assert.That(mover.Bumped, Is.False);
            var inside = new FootprintMover(9.7) { Obstacles = new[] { box }, X = 0, Z = -2.5 };
            Assert.That(inside.PushOut(), Is.True);
            Assert.That(inside.IsFree(inside.X, inside.Z), Is.True);
        }

        [Test]
        public void TheInputMapHasV1sKeysOnceAndAGamepad()
        {
            var all = InputBindings.All;
            var keys = all.SelectMany(a => a.Value.Select(b => (Action: a.Key, Binding: b))).ToList();
            Assert.That(keys.Select(k => k.Binding), Is.Unique, "no binding drives two actions");
            foreach (var (action, key) in new[]
                     {
                         ("move_forward", "W"), ("move_back", "S"), ("move_left", "A"), ("move_right", "D"),
                         ("move_forward", "Up"), ("move_back", "Down"), ("move_left", "Left"), ("move_right", "Right"),
                         ("run", "Shift"), ("interact", "E"), ("use_tool", "X"), ("next_tool", "Q"), ("inventory", "I"),
                         ("toggle_view", "V"), ("climb_down", "C"), ("pause", "Escape"), ("mute", "M"),
                         ("task_panel", "T"),
                     })
            {
                Assert.That(all[action], Does.Contain("key:" + key), action);
            }
            for (var n = 1; n <= 9; n++)
            {
                Assert.That(all[InputBindings.Slot(n)], Is.EquivalentTo(new[] { $"key:Key{n}", $"key:Kp{n}" }));
            }
            foreach (var action in new[] { "move_forward", "move_back", "move_left", "move_right", "interact", "use_tool",
                         "next_tool", "inventory", "toggle_view", "climb_down", "pause", "look_left", "look_up" })
            {
                Assert.That(all[action].Any(b => b.StartsWith("joy:") || b.StartsWith("axis:")), Is.True,
                    $"{action} on the gamepad");
            }
        }

        [Test]
        public void TheWheelGoesThroughTheInputMapAndAClickCapturesOnlyInPlay()
        {
            // T-345: the wheel is bound in the InputMap (no raw button checks), down = next, up = previous.
            var all = InputBindings.All;
            Assert.That(all[InputBindings.CycleNext], Is.EquivalentTo(new[] { InputBindings.WheelNext }));
            Assert.That(all[InputBindings.PreviousTool], Does.Contain(InputBindings.WheelPrevious));
            Assert.That(all[InputBindings.PreviousTool], Does.Contain("joy:LeftShoulder"));
            Assert.That(InputBindings.CycleStep(true, false), Is.EqualTo(1));
            Assert.That(InputBindings.CycleStep(false, true), Is.EqualTo(-1));
            Assert.That(InputBindings.CycleStep(false, false), Is.Zero);
            // T-346: a click while paused leaves the pointer free (Esc resumes and captures it).
            Assert.That(InputBindings.ClickCaptures(captured: false, paused: false), Is.True);
            Assert.That(InputBindings.ClickCaptures(captured: false, paused: true), Is.False);
            Assert.That(InputBindings.ClickCaptures(captured: true, paused: false), Is.False);
        }
    }
}
