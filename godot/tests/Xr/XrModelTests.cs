#nullable enable

using HvGame.Player;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-304, T-305: the decisions of the headset's rig without a headset.</summary>
    public class XrModelTests
    {
        private static XrInput Pull => new() { Trigger = 1 };

        [Test]
        public void TheHeadingFollowsTheFaceAlsoLookingStraightDownOrUp()
        {
            Assert.That(HeadPose.Yaw(0, 0, -1, 0, 0), Is.EqualTo(0).Within(1e-9));
            Assert.That(HeadPose.Yaw(-1, 0, 0, 0, 0), Is.EqualTo(Math.PI / 2).Within(1e-9), "left is positive, as rotation.y");
            Assert.That(HeadPose.Yaw(0, -1, 0, -1, 0), Is.EqualTo(Math.PI / 2).Within(1e-9), "looking down: the top of the head points left");
            Assert.That(HeadPose.Yaw(0, 1, 0, 1, 0), Is.EqualTo(Math.PI / 2).Within(1e-9), "looking up: the top of the head points right");
        }

        [TestCase(0.4, -0.7, 0.9, 3.0, -2.0, -2.5)]
        [TestCase(0, 0, 0, 0, 8.5, 0)]
        [TestCase(-1.1, 0.2, -3.0, -5.0, 1.0, 3.1)]
        public void TheOriginPutsTheHeadOverTheFeetFacingTheAskedWay(double hx, double hz, double hyaw, double x, double z, double yaw)
        {
            var origin = HeadPose.Origin(hx, hz, hyaw, x, z, yaw);
            var (dx, dz) = HeadPose.Turn(hx, hz, origin.Yaw);
            Assert.That(origin.X + dx, Is.EqualTo(x).Within(1e-9));
            Assert.That(origin.Z + dz, Is.EqualTo(z).Within(1e-9));
            Assert.That(Math.Cos(origin.Yaw + hyaw - yaw), Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void TheFeetFollowAStepAndCatchUpWithAJumpSlowly()
        {
            Assert.That(HeadPose.Step(0.03, -0.04), Is.EqualTo((0.03, -0.04)));
            var (x, z) = HeadPose.Step(3, 4);
            Assert.That(Math.Sqrt(x * x + z * z), Is.EqualTo(HeadPose.MaxStepM).Within(1e-9));
            Assert.That(x / z, Is.EqualTo(0.75).Within(1e-9));
        }

        [Test]
        public void ATrackingThatJumpsIsNoStep()
        {
            var track = new HeadTrack();
            Assert.That(track.Jumped(0.4, 0.2, Frame), Is.False, "the first pose is no step");
            Assert.That(track.Jumped(0.4, 1.7, Frame), Is.True);
            Assert.That(track.Jumped(0.4, 1.7, Frame), Is.False, "once");
        }

        [TestCase(2.0, 1)] // walks fast
        [TestCase(3.4, 1)] // runs
        [TestCase(2.0, 2)] // each second pose is late
        [TestCase(2.0, 9)] // a hitch of 0.125 s
        public void AFastWalkIsNoJump(double speed, int every)
        {
            var track = new HeadTrack();
            for (var i = 0; i < 300; i++)
            {
                var shown = i / every * every;
                Assert.That(track.Jumped(shown * speed * Frame, 0, Frame), Is.False, $"frame {i}");
            }
        }

        [Test]
        public void AQuickLeanIsNoJump()
        {
            var track = new HeadTrack();
            for (var i = 0; i < 144; i++) // 0.35 m to and fro, once a second: up to 2.2 m/s
            {
                Assert.That(track.Jumped(0.35 * Math.Sin(i * Frame * 2 * Math.PI), 0, Frame), Is.False);
            }
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(10)]
        [TestCase(20)]
        public void ATrackingThatGlidesBackCarriesTheFeetNoFurtherThanAStep(int frames)
        {
            var (track, walked, last) = (new HeadTrack(), 0.0, 0.0);
            track.Jumped(0, 0, Frame);
            for (var i = 1; i <= frames; i++)
            {
                var x = 1.5 * i / frames;
                walked += track.Jumped(x, 0, Frame) ? 0 : x - last;
                last = x;
            }
            Assert.That(walked, Is.LessThan(HeadTrack.BurstM + HeadTrack.PersonMps * frames * Frame));
            Assert.That(walked, Is.LessThanOrEqualTo(frames <= 10 ? 0.6 : 1));
        }

        [Test]
        public void ANewMiddleOfTheRoomCountsAsAJumpAlsoAFewFramesLater()
        {
            var track = new HeadTrack();
            track.Jumped(0, 0, Frame);
            track.Settle();
            Assert.That(track.Jumped(0, 0, Frame), Is.True);
            Assert.That(track.Jumped(0, 0, Frame), Is.True);
            Assert.That(track.Jumped(0.2, 0, Frame), Is.True, "a pose that comes later, and near");
            for (var i = 3; i < HeadTrack.SettleFrames; i++)
            {
                track.Jumped(0.2, 0, Frame);
            }
            Assert.That(track.Jumped(0.21, 0, Frame), Is.False);
        }

        private const double Frame = 1 / 72.0;

        [Test]
        public void EachButtonIsOneActionPerPress()
        {
            (XrInput Input, Func<ActionFrame, bool> Is)[] buttons =
            {
                (Pull, f => f.Interact), (new() { Grip = 1 }, f => f.UseTool), (new() { A = true }, f => f.NextTool),
                (new() { B = true }, f => f.ClimbDown), (new() { X = true }, f => f.Inventory),
                (new() { Y = true }, f => f.TaskPanel), (new() { Menu = true }, f => f.Pause),
            };
            foreach (var (input, pressed) in buttons)
            {
                var controls = new XrControls();
                controls.Read(default, false);
                Assert.That(pressed(controls.Read(input, false).Frame), Is.True, input.ToString());
                Assert.That(controls.Read(input, false).Frame, Is.EqualTo(default(ActionFrame)), "held: once only");
                controls.Read(default, false);
                Assert.That(pressed(controls.Read(input, false).Frame), Is.True, "again after letting go");
            }
        }

        [Test]
        public void AnAnalogTriggerDoesNotFlutterAroundItsPoint()
        {
            var controls = new XrControls();
            var pulls = 0;
            foreach (var value in new[] { 0, 0.6, 0.7, 0.6, 0.7, 0.4, 0.7, 0.3, 0.7 })
            {
                pulls += controls.Read(new XrInput { Trigger = value }, false).Frame.Interact ? 1 : 0;
            }
            Assert.That(pulls, Is.EqualTo(2));
        }

        [Test]
        public void OnAnOpenPanelTheTriggerClicksAndNothingReachesTheWorld()
        {
            var controls = new XrControls();
            controls.Read(default, true);
            var all = controls.Read(new XrInput { Trigger = 1, Grip = 1, A = true, B = true, LeftStick = (0, 1), RightStick = (1, 0) }, true);
            Assert.That(all.Press, Is.True);
            Assert.That(all.Frame, Is.EqualTo(new ActionFrame { Pause = true }), "only B: back");
            Assert.That((all.Snap, all.TeleportAim), Is.EqualTo((0, false)));
            var closed = controls.Read(new XrInput { Trigger = 1, LeftStick = (0, 1), RightStick = (1, 0) }, false);
            Assert.That(closed.Press || closed.Frame.Interact || closed.TeleportAim || closed.Snap != 0, Is.False, "what is still held does nothing");
        }

        [Test]
        public void ThePullThatOpenedAPanelIsNoClickOnIt()
        {
            var controls = new XrControls();
            controls.Read(default, false);
            Assert.That(controls.Read(Pull, false).Frame.Interact, Is.True);
            Assert.That(controls.Read(Pull, true).Press, Is.False);
            Assert.That(controls.Read(Pull, true).Press, Is.False);
            controls.Read(default, true);
            Assert.That(controls.Read(Pull, true).Press, Is.True);
        }

        [Test]
        public void TheRightStickTurnsOncePerPushAndScrollsAPanel()
        {
            var controls = new XrControls();
            controls.Read(default, false);
            var right = new XrInput { RightStick = (1, 0) };
            Assert.That(controls.Read(right, false).Snap, Is.EqualTo(1));
            Assert.That(controls.Read(right, false).Snap, Is.EqualTo(0));
            Assert.That(controls.Read(new XrInput { RightStick = (-1, 0) }, false).Snap, Is.EqualTo(-1));
            var down = new XrInput { RightStick = (0, -1) };
            var steps = Enumerable.Range(0, 2 * XrControls.ScrollFrames).Sum(_ => controls.Read(down, true).Scroll);
            Assert.That(steps, Is.EqualTo(2));
        }

        [Test]
        public void TheLeftStickAimsWhilePushedAndGoesWhenLetGo()
        {
            var controls = new XrControls();
            controls.Read(default, false);
            var push = new XrInput { LeftStick = (0, 1) };
            Assert.That(controls.Read(push, false).TeleportAim, Is.True);
            Assert.That(controls.Read(push, false).TeleportGo, Is.False);
            var go = controls.Read(default, false);
            Assert.That((go.TeleportAim, go.TeleportGo), Is.EqualTo((false, true)));
            Assert.That(controls.Read(default, false).TeleportGo, Is.False);
            controls.Read(push, false);
            Assert.That(controls.Read(default, true).TeleportGo, Is.False, "a panel opened meanwhile");
        }

        [Test]
        public void AStickPressedInWhilePushedChangesNoSetting()
        {
            var controls = new XrControls();
            Assert.That(controls.Read(new XrInput { RightClick = true, RightStick = (0.8, 0) }, false).ChangeAngle, Is.False);
            controls.Read(default, false);
            var both = controls.Read(new XrInput { RightClick = true, LeftClick = true }, false);
            Assert.That(both.ChangeAngle && both.ChangeVignette, Is.True);
        }

        [Test]
        public void TheArcComesDownOnTheGroundAheadOfTheHand()
        {
            var points = new List<(double X, double Y, double Z)>();
            Assert.That(TeleportArc.Fill(points, 1, 1.1, 2, 0, 0, -1), Is.True);
            var end = points[^1];
            Assert.That((end.X, end.Y), Is.EqualTo((1.0, 0.0)));
            Assert.That(2 - end.Z, Is.EqualTo(TeleportArc.Speed * Math.Sqrt(2 * 1.1 / TeleportArc.Gravity)).Within(0.05));
            Assert.That(TeleportArc.Fill(points, 0, 1.1, 0, 0, 1, 0), Is.True, "straight up: back at the feet");
            Assert.That(points, Has.Count.LessThanOrEqualTo(TeleportArc.MaxPoints));
            Assert.That(TeleportArc.Fill(points, 0, 30, 0, 0, 1, 0), Is.False, "too high to come down in time");
        }

        [Test]
        public void AJumpFadesInFromBlackAndATurnOpensItsEdges()
        {
            var comfort = new XrComfort();
            Assert.That(comfort.Tick(0.01, 0, true), Is.EqualTo((0.0, XrComfort.OpenDeg)));
            comfort.Blink();
            Assert.That(comfort.Tick(XrComfort.BlinkSeconds / 2, 0, true).Dark, Is.EqualTo(1));
            Assert.That(comfort.Tick(XrComfort.BlinkSeconds, 0, true).Dark, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(comfort.Tick(0, 0, true).Dark, Is.EqualTo(0));
            comfort.Turned();
            Assert.That(comfort.Tick(0, 0, true).ClearDeg, Is.EqualTo(XrComfort.NarrowDeg).Within(1e-9));
            Assert.That(comfort.Tick(XrComfort.TurnSeconds, 0, false).ClearDeg, Is.EqualTo(XrComfort.OpenDeg), "switched off");
            Assert.That(comfort.Tick(0, 0, true).ClearDeg, Is.EqualTo(XrComfort.OpenDeg));
        }

        [Test]
        public void TheViewDarkensOnlyWithTheHeadWellAwayFromTheBody()
        {
            var comfort = new XrComfort();
            Assert.That(comfort.Tick(0, XrComfort.AwayFromM, true).Dark, Is.EqualTo(0));
            Assert.That(comfort.Tick(0, 1, true).Dark, Is.EqualTo(XrComfort.AwayDark));
        }

        [TestCase("Quest 2", 2)]
        [TestCase("Quest Pro", 2)]
        [TestCase("Quest 3", 4)]
        [TestCase("Quest 3S", 4)]
        [TestCase("GenericDevice", 2)]
        [TestCase(null, 2)]
        public void AnUnknownHeadsetRunsAsTheQuest2(string? model, int msaa) =>
            Assert.That(XrHeadset.Of(model), Is.EqualTo(new XrHeadset(QualityLevel.Low, msaa)));

        [Test]
        public void TheDisplayRunsAt72OrTheNextRateItHas()
        {
            Assert.That(XrHeadset.Rate(new[] { 60.0, 120, 72, 90 }), Is.EqualTo(72));
            Assert.That(XrHeadset.Rate(new[] { 60.0, 90, 80 }), Is.EqualTo(80));
            Assert.That(XrHeadset.Rate(new[] { 60.0 }), Is.EqualTo(60));
            Assert.That(XrHeadset.Rate(Array.Empty<double>()), Is.Null);
            Assert.That((XrHeadset.PhysicsTicks(0), XrHeadset.PhysicsTicks(89.98)), Is.EqualTo((72, 90)));
        }

        [Test]
        public void AHeadsetStartsWithReduceFlashingAndItsOwnQuality()
        {
            var store = new MemorySettingsStore();
            var settings = new UserSettings(new XrSettings(store, XrHeadset.Of("Quest 2")));
            Assert.That(settings.ReduceFlash, Is.True);
            Assert.That(settings.Quality, Is.EqualTo(QualityLevel.Low));
            Assert.That((settings.View, settings.RemoteMouse), Is.EqualTo((ViewMode.First, false)));
            settings.ReduceFlash = false; // the player's own choice stays
            settings.Quality = QualityLevel.Medium;
            settings.View = ViewMode.Third;
            Assert.That((settings.ReduceFlash, settings.Quality, settings.View), Is.EqualTo((false, QualityLevel.Medium, ViewMode.First)));
            Assert.That(new UserSettings(new MemorySettingsStore()).ReduceFlash, Is.False, "the desktop's default is as before");
        }

        [Test]
        public void TheComfortSettingsAreStored()
        {
            var store = new MemorySettingsStore();
            XrSettings Again() => new(store, XrHeadset.Of(null));
            Assert.That((Again().SnapDegrees, Again().Vignette), Is.EqualTo((30, true)));
            Assert.That(Again().NextAngle(), Is.EqualTo(45));
            Again().Vignette = false;
            Assert.That((Again().SnapDegrees, Again().Vignette), Is.EqualTo((45, false)));
            Assert.That(Again().NextAngle(), Is.EqualTo(30));
            store.Set(XrSettings.SnapKey, "720");
            Assert.That(Again().SnapDegrees, Is.EqualTo(30), "an angle that is none of the choices");
            Assert.That(XrSettings.Keys, Is.SupersetOf(UserSettings.Keys).And.Contains(XrSettings.SnapKey).And.Contains(XrSettings.VignetteKey));
        }

        [Test]
        public void TheRayFindsThePixelOfThePanel()
        {
            var middle = PanelRay.Hit((0, 0, 2), (0, 0, -1), 1.6, 0.9, 1280, 720)!.Value;
            Assert.That((middle.X, middle.Y, middle.Distance), Is.EqualTo((640.0, 360.0, 2.0)));
            var corner = PanelRay.Hit((-0.8, 0.45, 1), (0, 0, -1), 1.6, 0.9, 1280, 720)!.Value;
            Assert.That((corner.X, corner.Y), Is.EqualTo((0.0, 0.0)), "top left");
            Assert.That(PanelRay.Hit((0.81, 0, 1), (0, 0, -1), 1.6, 0.9, 1280, 720), Is.Null, "beside it");
            Assert.That(PanelRay.Hit((0, 0, -1), (0, 0, 1), 1.6, 0.9, 1280, 720), Is.Null, "from behind");
            Assert.That(PanelRay.Hit((0, 0, 1), (0, 0, 1), 1.6, 0.9, 1280, 720), Is.Null, "away from it");
        }
    }
}
