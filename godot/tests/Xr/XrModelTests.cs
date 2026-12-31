#nullable enable

using HvGame.Player;
using HvGame.Run;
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
            controls.Read(default, true, XrControls.QuietSeconds);
            var all = controls.Read(new XrInput { Trigger = 1, Grip = 1, A = true, B = true, LeftStick = (0, 1), RightStick = (1, 0) }, true);
            Assert.That(all.Press, Is.True);
            Assert.That(all.Frame, Is.EqualTo(new ActionFrame { Pause = true }), "only B: back");
            Assert.That((all.Snap, all.TeleportAim), Is.EqualTo((0, false)));
            var closed = controls.Read(new XrInput { Trigger = 1, LeftStick = (0, 1), RightStick = (1, 0) }, false);
            Assert.That(closed.Press || closed.Frame.Interact || closed.TeleportAim || closed.Snap != 0, Is.False, "what is still held does nothing");
        }

        /// <summary>T-545: the second pull of a double one on Continue must not open the next question.</summary>
        [Test]
        public void ThePullRightAfterAPanelClosedDoesNothingInTheWorld([Values("trigger", "grip", "B")] string button, [Values(0.3, 0.7)] double after, [Values(72, 90)] int rate)
        {
            var press = button switch { "trigger" => Pull, "grip" => new XrInput { Grip = 1 }, _ => new XrInput { B = true } };
            bool Acts(XrCommands c) => c.Frame.Interact || c.Frame.UseTool || c.Frame.ClimbDown;
            var controls = new XrControls();
            controls.Read(default, true, 1.0 / rate);
            controls.Read(press, true, 1.0 / rate); // on the panel, which closes
            for (var i = 0; i < 5; i++)
            {
                Assert.That(Acts(controls.Read(press, false, 1.0 / rate)), Is.False, "still held");
            }
            for (var i = 5; i < after * rate - 1; i++)
            {
                Assert.That(Acts(controls.Read(default, false, 1.0 / rate)), Is.False);
            }
            Assert.That(Acts(controls.Read(press, false, 1.0 / rate)), Is.EqualTo(after > XrControls.QuietSeconds));
            for (var i = 0; i < rate; i++)
            {
                Assert.That(Acts(controls.Read(press, false, 1.0 / rate)), Is.False, "held until the quiet time is over: no pull of its own");
            }
            controls.Read(default, false, 1.0 / rate);
            Assert.That(Acts(controls.Read(press, false, 1.0 / rate)), Is.True, "the next one counts");
        }

        /// <summary>T-545: a dialog that has just opened, by a pull or by itself, is not clicked by the second pull.</summary>
        [Test]
        public void APullRightAfterAPanelOpenedIsNoClickOnIt([Values(0.3, 0.7)] double after, [Values(72, 90)] int rate)
        {
            var controls = new XrControls();
            controls.Read(default, false, 1.0 / rate);
            controls.Read(default, true, 1.0 / rate);
            for (var i = 0; i < after * rate - 1; i++)
            {
                controls.Read(default, true, 1.0 / rate);
            }
            for (var i = 0; i < rate; i++)
            {
                Assert.That(controls.Read(Pull, true, 1.0 / rate).Press, Is.EqualTo(after > XrControls.QuietSeconds), "nor while it is held");
            }
            controls.Read(default, true, 1.0 / rate);
            Assert.That(controls.Read(Pull, true, 1.0 / rate).Press, Is.True, "the next one counts");
        }

        [Test]
        public void ThePullThatOpenedAPanelIsNoClickOnIt()
        {
            var controls = new XrControls();
            controls.Read(default, false);
            Assert.That(controls.Read(Pull, false).Frame.Interact, Is.True);
            Assert.That(controls.Read(Pull, true).Press, Is.False);
            Assert.That(controls.Read(Pull, true).Press, Is.False);
            controls.Read(default, true, XrControls.QuietSeconds);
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
        public void AShortPressBetweenTwoDrawnFramesStillClicks()
        {
            var latch = new XrLatch();
            latch.Add(new XrCommands { Press = true, Scroll = 1 });
            latch.Add(new XrCommands { Scroll = 1 });
            latch.Add(default);
            Assert.That(latch.Take(), Is.EqualTo((true, 2)));
            Assert.That(latch.Take(), Is.EqualTo((false, 0)), "let go, once");
            latch.Add(new XrCommands { Press = true });
            Assert.That(latch.Take().Press, Is.True);
            Assert.That(latch.Take().Press, Is.True, "still held, no physics frame since");
            latch.Add(default);
            Assert.That(latch.Take().Press, Is.False);
        }

        [Test]
        public void ALostLeftControllerCancelsTheTeleport()
        {
            var controls = new XrControls();
            controls.Read(default, false);
            Assert.That(controls.Read(new XrInput { LeftStick = (0, 1) }, false).TeleportAim, Is.True);
            var lost = controls.Read(new XrInput { LeftLost = true }, false);
            Assert.That((lost.TeleportAim, lost.TeleportGo), Is.EqualTo((false, false)));
            Assert.That(controls.Read(default, false).TeleportGo, Is.False, "found again");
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
            Assert.That(comfort.Tick(0.01, 0, true), Is.EqualTo(new XrCover(0, XrComfort.OpenDeg, 0, 0)));
            comfort.Blink();
            Assert.That(comfort.Tick(Frame, 0, true).Dark, Is.EqualTo(1));
            Assert.That(comfort.Tick(XrComfort.BlinkSeconds / 2, 0, true).Dark, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(comfort.Tick(XrComfort.BlinkSeconds, 0, true).Dark, Is.EqualTo(0));
            comfort = new XrComfort();
            comfort.Turned();
            Assert.That(comfort.Tick(Frame, 0, true).ClearDeg, Is.EqualTo(XrComfort.NarrowDeg).Within(1e-9));
            Assert.That(comfort.Tick(XrComfort.TurnSeconds, 0, true).ClearDeg, Is.EqualTo(XrComfort.OpenDeg));
            comfort.Turned();
            Assert.That(comfort.Tick(Frame, 0, false).ClearDeg, Is.EqualTo(XrComfort.OpenDeg), "switched off");
        }

        [Test]
        public void TheViewDarkensOnlyWithTheHeadWellAwayFromTheBody()
        {
            var comfort = new XrComfort();
            Assert.That(comfort.Tick(0, XrComfort.AwayFromM, true).Dark, Is.EqualTo(0));
            Assert.That(comfort.Tick(0, 1, true).Dark, Is.EqualTo(XrComfort.AwayDark));
        }

        /// <summary>The most dips of a tenth or more that begin within one second.</summary>
        private static int Pulses(IReadOnlyList<double> light)
        {
            var (starts, falling, turn) = (new List<int>(), false, light[0]);
            for (var i = 0; i < light.Count; i++)
            {
                if (falling)
                {
                    turn = Math.Min(turn, light[i]);
                    if (light[i] >= turn + 0.1)
                    {
                        (falling, turn) = (false, light[i]);
                    }
                }
                else
                {
                    turn = Math.Max(turn, light[i]);
                    if (light[i] <= turn - 0.1)
                    {
                        (falling, turn) = (true, light[i]);
                        starts.Add(i);
                    }
                }
            }
            return starts.Count == 0 ? 0 : starts.Max(s => starts.Count(o => o >= s && o < s + 72));
        }

        /// <summary>The light in the middle and at the edge of the view.</summary>
        private static (double Middle, double Edge) Seen(XrCover c)
        {
            var middle = (1 - c.Dark) * (1 - c.Flash);
            var narrow = (XrComfort.OpenDeg - c.ClearDeg) / (XrComfort.OpenDeg - XrComfort.NarrowDeg);
            return (middle, middle * (1 - narrow) * (1 - c.Glow));
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void SixFlicksASecondGiveAtMostThreePulses(bool turns, bool teleports)
        {
            var comfort = new XrComfort();
            var (middle, edge) = (new List<double>(), new List<double>());
            for (var i = 0; i < 72 * 5; i++)
            {
                if (i % 12 == 0)
                {
                    if (turns && (!teleports || i % 24 == 0))
                    {
                        comfort.Turned();
                    }
                    else
                    {
                        comfort.Blink();
                    }
                }
                var cover = comfort.Tick(Frame, 0, true);
                Assert.That(!turns && i % 12 == 0 ? cover.Dark : 1, Is.EqualTo(1), "a jump is always covered");
                var (m, e) = Seen(cover);
                middle.Add(m);
                edge.Add(e);
            }
            Assert.That(Pulses(middle), Is.LessThanOrEqualTo(3));
            Assert.That(Pulses(edge), Is.InRange(1, 3));
        }

        [Test]
        public void NothingTogetherPulsesMoreThanThreeTimesASecond([Range(1, 200)] int seed)
        {
            var random = new Random(seed);
            var comfort = new XrComfort();
            var (middle, edge) = (new List<double>(), new List<double>());
            var bright = new[] { 0.15, 0.35, 0.6 }.ToDictionary(s => s, _ => new List<double>());
            var (away, glow, hot, struck, reduced, busy) = (0.0, 0.0, false, -1.0, false, random.NextDouble() * 0.15);
            for (var i = 0; i < 72 * 60; i++)
            {
                if (random.NextDouble() < busy)
                {
                    comfort.Turned();
                }
                var jumps = random.NextDouble() < busy / 2;
                away = random.NextDouble() < 0.02 ? random.NextDouble() : away;
                hot = random.NextDouble() < 0.02 ? !hot : hot;
                glow = Math.Clamp(glow + (hot ? HeatGlow.RisePerSecond : -HeatGlow.FallPerSecond) * Frame, 0, HeatGlow.Heat);
                if (struck < 0 && random.NextDouble() < 0.005)
                {
                    (struck, reduced) = (0, random.Next(2) == 0);
                }
                var (flash, black) = (0.0, 0.0);
                if (struck >= 0)
                {
                    (flash, black) = (FlashSchedule.Opacity(struck, reduced), FlashSchedule.DeathFade(struck, HvGame.Rules.Game.DeathSeconds));
                    struck += Frame;
                    if (struck > HvGame.Rules.Game.DeathSeconds)
                    {
                        (struck, jumps) = (-1, true); // the respawn
                    }
                }
                if (jumps)
                {
                    comfort.Blink();
                }
                var cover = comfort.Tick(Frame, away, true, black, flash, glow);
                Assert.That(cover.Dark, Is.GreaterThanOrEqualTo(jumps ? 1 : black));
                foreach (var (scene, light) in bright)
                {
                    light.Add((1 - cover.Dark) * (scene * (1 - cover.Flash) + cover.Flash));
                }
                var (m, e) = Seen(cover);
                middle.Add(m);
                edge.Add(e);
            }
            Assert.That(Pulses(middle), Is.LessThanOrEqualTo(3), "in the middle");
            Assert.That(Pulses(edge), Is.LessThanOrEqualTo(3), "at the edge");
            foreach (var (scene, light) in bright)
            {
                Assert.That(Flashes(light), Is.LessThanOrEqualTo(3), $"as bright as it is, over a scene of {scene}");
            }
        }

        [Test]
        public void AFlashDoesNotTakeTheLastPulse()
        {
            var comfort = new XrComfort();
            for (var i = 0; i < 2 * 25; i++) // two jumps, 0.35 s each
            {
                if (i % 25 == 0)
                {
                    comfort.Blink();
                }
                comfort.Tick(Frame, 0, true);
            }
            for (var i = 0; i < 11; i++)
            {
                Assert.That(comfort.Tick(Frame, 0, true, 0, 1).Flash, Is.EqualTo(0), "it would stand still in the whole view");
            }
            comfort.Blink();
            Assert.That(comfort.Tick(Frame, 0, true).Dark, Is.EqualTo(1));
        }

        [Test]
        public void AFlashThatHasBegunReachesItsPeak()
        {
            var comfort = new XrComfort();
            comfort.Blink();
            for (var i = 0; i < 25; i++)
            {
                comfort.Tick(Frame, 0, true);
            }
            var most = 0.0;
            for (var t = 0.0; t < FlashSchedule.FlashSeconds; t += Frame)
            {
                most = Math.Max(most, comfort.Tick(Frame, 0, true, 0, FlashSchedule.Opacity(t, reduced: true)).Flash);
            }
            Assert.That(most, Is.GreaterThan(FlashSchedule.ReducedPeak - 0.05), "it counts as the second pulse while it still rises");
        }

        [TestCase(true, 1)]
        [TestCase(false, 2)]
        public void ATeleportIntoALiveZoneShowsItsFlash(bool reduced, int least)
        {
            var (comfort, shown, was) = (new XrComfort(), 0, 0.0);
            comfort.Blink();
            for (var t = 0.0; t < 1.2; t += Frame)
            {
                var seen = comfort.Tick(Frame, 0, true, 0, FlashSchedule.Opacity(t, reduced)).Flash;
                shown += seen > 0.2 && was <= 0.2 ? 1 : 0;
                was = seen;
            }
            Assert.That(shown, Is.InRange(1, least));
        }

        /// <summary>
        /// The brightness in the middle of the view around a teleport into a live zone, frame by frame: jumps at <paramref name="jumps"/>
        /// (seconds, the last one is the strike), the flash over the view, and the arc's light and bolts in the scene (weights of AllLightsTests).
        /// </summary>
        private static List<double> Strike(double[] jumps, bool reduced, double scene, bool follows = true)
        {
            var (comfort, light) = (new XrComfort(), new List<double>());
            var (next, end, shown) = (0, jumps[^1] + HvGame.Rules.Game.DeathSeconds + 0.6, (Light: 0.0, Bolts: 0.0));
            for (var t = 0.0; t < end; t += Frame)
            {
                var elapsed = t < jumps[^1] ? -1 : t - jumps[^1];
                if (next < jumps.Length && t >= jumps[next] || elapsed >= HvGame.Rules.Game.DeathSeconds && elapsed < HvGame.Rules.Game.DeathSeconds + Frame)
                {
                    next++;
                    comfort.Blink(); // the last one is the respawn
                }
                var alpha = reduced ? 1 : Palette.FlashStrobeAlpha;
                var dying = elapsed >= 0 && elapsed < HvGame.Rules.Game.DeathSeconds;
                var cover = comfort.Tick(Frame, 0, true, dying ? FlashSchedule.DeathFade(elapsed, HvGame.Rules.Game.DeathSeconds) : 0,
                    XrComfort.FlashShare * alpha * (dying ? FlashSchedule.Opacity(elapsed, reduced) : 0), still: dying);
                // The scene's lights may be one frame behind the view's cover (order of the nodes).
                var seen = Math.Min(1, scene + 0.5 * shown.Light + 0.2 * shown.Bolts);
                light.Add((1 - cover.Dark) * (seen * (1 - cover.Flash) + cover.Flash));
                shown = follows ? XrArc.At(dying ? elapsed : -1, reduced, cover.Flash / (XrComfort.FlashShare * alpha))
                    : (dying ? ElectrocutionLook.ArcLevel(elapsed, reduced) : 0, dying ? ElectrocutionLook.BoltLevel(elapsed, reduced) : 0);
            }
            return light;
        }

        /// <summary>The most flashes in a second, whether one begins by getting darker or brighter.</summary>
        private static int Flashes(List<double> light) => Math.Max(Pulses(light), Pulses(light.Select(l => 1 - l).ToList()));

        [Test]
        public void JumpsIntoALiveZoneNeverFlashMoreThanThreeTimesASecond([Values] bool reduced, [Values(0.05, 0.15, 0.27, 0.35, 0.6, 0.8)] double scene, [Values] bool oneMore)
        {
            for (var first = 0.1; first < 1.3; first += 0.03)
            {
                for (var second = 0.1; second < 1.3; second += 0.03)
                {
                    var jumps = new[] { 0.5, 0.5 + first, 0.5 + first + second };
                    Assert.That(Flashes(Strike(oneMore ? jumps.Prepend(0.2).ToArray() : jumps, reduced, scene)), Is.LessThanOrEqualTo(3), $"jumps {first:0.00} s and {second:0.00} s apart");
                }
            }
        }

        [Test]
        public void AStrikeAfterOneJumpOrNoneShowsItsFlash([Values] bool reduced, [Values(0, 1)] int before)
        {
            var (comfort, most) = (new XrComfort(), 0.0);
            for (var i = 0; i < before; i++)
            {
                comfort.Blink();
                for (var t = 0.0; t < 0.5; t += Frame)
                {
                    comfort.Tick(Frame, 0, true);
                }
            }
            comfort.Blink(); // the jump into the zone
            for (var t = 0.0; t < 0.8; t += Frame)
            {
                most = Math.Max(most, comfort.Tick(Frame, 0, true, 0, XrComfort.FlashShare * FlashSchedule.Opacity(t, reduced), still: true).Flash);
            }
            Assert.That(most, Is.EqualTo(XrComfort.FlashShare * (reduced ? FlashSchedule.ReducedPeak : 1)).Within(0.02));
        }

        [Test]
        public void TheArcOfTheDesktopWouldFlashAFourthTimeAfterTwoQuickJumps()
        {
            var most = 0;
            for (var gap = 0.2; gap < 0.6; gap += 0.02)
            {
                most = Math.Max(most, Flashes(Strike(new[] { 0.5, 0.5 + gap, 0.5 + 2 * gap }, reduced: false, 0.35, follows: false)));
            }
            Assert.That(most, Is.GreaterThan(3), "the test sees what T-486 corrects");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WithNothingHeldBackTheArcsLightIsTheDesktops(bool reduced)
        {
            var comfort = new XrComfort();
            for (var t = 0.0; t < 1; t += Frame)
            {
                var flash = comfort.Tick(Frame, 0, true, 0, XrComfort.FlashShare * FlashSchedule.Opacity(t, reduced), still: true).Flash;
                var (light, bolts) = XrArc.At(t, reduced, flash / XrComfort.FlashShare);
                Assert.That(light, Is.EqualTo(ElectrocutionLook.ArcLevel(t, reduced)).Within(1e-9), $"{t:0.000} s");
                var desktop = ElectrocutionLook.BoltLevel(t, reduced);
                Assert.That(bolts, reduced && t > 0 ? Is.EqualTo(desktop).Within(1e-9) : Is.InRange(0, desktop), $"{t:0.000} s");
                Assert.That(t is 0 or >= ElectrocutionLook.ArcSeconds || bolts > 0, Is.True, "always seen while it burns");
            }
            Assert.That(XrArc.At(-1, reduced, 1), Is.EqualTo((0.0, 0.0)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AnElectrocutionIsAGentleFlashThatNeverCoversTheView(bool reduced)
        {
            var (comfort, shown, most) = (new XrComfort(), new List<double>(), 0.0);
            for (var t = 0.0; t < FlashSchedule.FlashSeconds; t += Frame)
            {
                var flash = comfort.Tick(Frame, 0, true, 0, XrComfort.FlashShare * FlashSchedule.Opacity(t, reduced)).Flash;
                most = Math.Max(most, flash);
                shown.Add(1 - flash);
            }
            Assert.That(most, Is.InRange(0.3, reduced ? 0.35 : 0.6), "seen, and the station stays visible behind it");
            Assert.That(Pulses(shown), Is.LessThanOrEqualTo(reduced ? 1 : 2));
        }

        [Test]
        public void OnlyHighGivesUpTheFoveationForLiveShadows()
        {
            var levels = Enum.GetValues<QualityLevel>();
            Assert.That(levels.Where(XrHeadset.LiveShadows), Is.EqualTo(new[] { QualityLevel.High }));
            Assert.That(levels.Where(XrHeadset.GroundShadow), Is.EqualTo(new[] { QualityLevel.Medium }), "never both");
            Assert.That(XrHeadset.LiveShadows(XrHeadset.Quality), Is.False, "the level of a player who has not chosen");
        }

        [Test]
        public void ThePictureIsAtMostAsLargeAsTheQuest3sDisplay()
        {
            var (recommended, display) = ((1680, 1760), (2064, 2208)); // for each eye: Meta, "Render scale"
            foreach (var level in Enum.GetValues<QualityLevel>())
            {
                var scale = XrHeadset.PictureScale(level);
                Assert.That(scale, Is.GreaterThanOrEqualTo(1));
                Assert.That(recommended.Item1 * scale, Is.LessThanOrEqualTo(display.Item1));
                Assert.That(recommended.Item2 * scale, Is.LessThanOrEqualTo(display.Item2));
            }
            Assert.That(XrHeadset.PictureScale(QualityLevel.Low), Is.LessThan(XrHeadset.PictureScale(XrHeadset.Quality)), "low is the way out if it judders");
        }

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
            var settings = new UserSettings(new XrSettings(store));
            Assert.That(settings.ReduceFlash, Is.True);
            Assert.That(settings.Quality, Is.EqualTo(QualityLevel.Medium));
            Assert.That((settings.View, settings.RemoteMouse), Is.EqualTo((ViewMode.First, false)));
            settings.ReduceFlash = false; // the player's own choice stays
            settings.Quality = QualityLevel.Low;
            settings.View = ViewMode.Third;
            Assert.That((settings.ReduceFlash, settings.Quality, settings.View), Is.EqualTo((false, QualityLevel.Low, ViewMode.First)));
            Assert.That(new UserSettings(new MemorySettingsStore()).ReduceFlash, Is.False, "the desktop's default is as before");
        }

        [Test]
        public void TheComfortSettingsAreStored()
        {
            var store = new MemorySettingsStore();
            XrSettings Again() => new(store);
            Assert.That((Again().SnapDegrees, Again().Vignette), Is.EqualTo((30, true)));
            Assert.That(Again().NextAngle(), Is.EqualTo(45));
            Again().Vignette = false;
            Assert.That((Again().SnapDegrees, Again().Vignette), Is.EqualTo((45, false)));
            Assert.That(Again().NextAngle(), Is.EqualTo(30));
            store.Set(XrSettings.SnapKey, "720");
            Assert.That(Again().SnapDegrees, Is.EqualTo(30), "an angle that is none of the choices");
            Assert.That(XrSettings.Keys, Is.SupersetOf(UserSettings.Keys).And.Contains(XrSettings.SnapKey).And.Contains(XrSettings.VignetteKey).And.Contains(XrSettings.VibrationKey));
            Assert.That(Again().Vibration, Is.True, "on until the player turns it off");
            Again().Vibration = false;
            Assert.That(Again().Vibration, Is.False);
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
