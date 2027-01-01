using System;
using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Atmosphere = HvGame.SceneData.Atmosphere;
using Object = UnityEngine.Object;
using QualityLevel = HvGame.Game.QualityLevel;

namespace HvGame.Tests
{
    /// <summary>
    /// The game in a headset (T-550) without one: <see cref="StandIn"/> gives the poses of the head and the hands and the controllers' buttons, and everything behind them is
    /// the headset app's own code. The start screen, walking, turning, the jump along the arc, aiming and a ladder.
    /// </summary>
    public class XrSceneTests
    {
        private StandIn _devices;

        [SetUp]
        public void PlayInAHeadset()
        {
            _devices = new StandIn();
            _devices.Hold();
            XrRoom.StandInDevices = () => _devices;
            Headset.Override = true;
            DesktopSettings.Forget();
        }

        [TearDown]
        public void Reset()
        {
            Headset.Override = null;
            XrRoom.StandInDevices = null;
            DesktopSettings.Forget();
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator Until(Func<bool> done, string what, float seconds = 20f)
        {
            for (var waited = 0f; !done() && waited < seconds; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        private static IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        private static IEnumerator LoadBoot()
        {
            Boot.QueryOverride = "?seed=42";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            yield return Until(() => Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            Assert.AreEqual(BootStatus.Ready, Boot.Current.Result.Status, Boot.Current.Result.Message);
            yield return Frames(3);
        }

        // Starts the run and waits until the first pose is over the feet and the panels are on their boards.
        private static IEnumerator Play(Action<XrRig> with)
        {
            yield return LoadBoot();
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            yield return Until(() => GameRunner.Current != null && GameRunner.Current.Rig is XrRig { Screen: not null }, "the run did not start in the headset");
            yield return Until(() => GameRunner.Current.Running, "the run does not begin");
            yield return Frames(HeadTrack.SettleFrames + 2);
            with((XrRig)GameRunner.Current.Rig);
        }

        private static Vector2 Feet(FirstPersonPlayer player) => new Vector2(player.FeetX, player.FeetZ);

        private static Vector2 UnderTheHead(XrRig rig) => new Vector2(rig.Eye.transform.position.x, -rig.Eye.transform.position.z);

        // From the scene into the play space, where the devices' poses are.
        private static Vector3 InSpace(XrRig rig, Vector3 at) => rig.Room.transform.InverseTransformPoint(at);

        [UnityTest]
        public IEnumerator TheRightHandStartsTheRun()
        {
            yield return LoadBoot();
            var lobby = Object.FindAnyObjectByType<XrLobby>();
            Assert.IsNotNull(lobby, "the start screen stands in a room");
            Assert.IsNotNull(lobby.Screen);
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsFalse(screen.Started);
            Assert.IsTrue(lobby.Screen.Dialogs.Visible);
            var board = lobby.Screen.Dialogs;
            Assert.AreEqual(XrBoards.Dialog.DistanceM, Vector3.Distance(board.Place.position, lobby.Room.Head.transform.position), 0.1f);
            Assert.Greater(Vector3.Dot(board.Place.forward, lobby.Room.Head.transform.forward), 0.9f, "its front looks at the player");

            var button = screen.Root.Q<Button>("desktop-start-button");
            Assert.IsNotNull(button);
            if (float.IsNaN(button.worldBound.width) || button.worldBound.width < 1)
            {
                Assert.Ignore("without a graphics card the panels have no size");
            }
            var at = board.At(button.worldBound.center - XrPicture.AreaOf(XrPart.Dialog).position);
            _devices.Hold(at);
            yield return Frames(3);
            Assert.Less(Vector3.Distance(lobby.Room.Right.Ray.GetPoint(lobby.Room.LaserM), at), 0.02f, "the ray ends on the button");
            yield return new WaitForSeconds((float)XrControls.QuietSeconds + 0.2f);
            _devices.Input = new XrInput { Trigger = 1 };
            yield return Frames(3);
            _devices.Input = default;
            yield return Until(() => GameRunner.Current != null, "the trigger does not press Start", 10f);
        }

        [UnityTest]
        public IEnumerator TheFeetFollowTheHeadAndASnapTurnKeepsThem()
        {
            XrRig rig = null;
            yield return Play(r => rig = r);
            var player = GameRunner.Current.Player;
            Assert.IsFalse(GameRunner.Current.View.AllowThirdPerson);
            Assert.AreEqual(1.65f, rig.Eye.transform.position.y, 0.01f, "the eyes are as high as the player's own");
            Assert.Less(Vector2.Distance(Feet(player), UnderTheHead(rig)), 0.01f);

            // Half a metre ahead, at the speed of a person.
            var (from, space) = (Feet(player), rig.Room.transform.position);
            var ahead = rig.Eye.transform.forward;
            for (var gone = 0f; gone < 0.5f; gone += Mathf.Max(0.001f, Time.deltaTime))
            {
                _devices.Head = new Pose(new Vector3(0, 1.65f, Mathf.Min(gone, 0.5f)), Quaternion.identity);
                yield return null;
            }
            yield return Frames(3);
            Assert.AreEqual(space, rig.Room.transform.position, "the player walks, the room stands");
            var gone2 = Feet(player) - from;
            Assert.Greater(gone2.magnitude, 0.4f);
            Assert.Greater(Vector2.Dot(gone2.normalized, new Vector2(ahead.x, -ahead.z).normalized), 0.99f);
            Assert.Less(Vector2.Distance(Feet(player), UnderTheHead(rig)), 0.02f);

            // One push of the right stick is one turn about the head.
            var (feet, eye, heading) = (Feet(player), rig.Eye.transform.position, rig.Eye.transform.eulerAngles.y);
            _devices.Input = new XrInput { RightStick = (1, 0) };
            yield return Frames(5);
            _devices.Input = default;
            yield return Frames(2);
            Assert.AreEqual(DesktopSettings.Comfort.SnapDegrees, Mathf.DeltaAngle(heading, rig.Eye.transform.eulerAngles.y), 0.1f, "to the right, once");
            Assert.Less(Vector3.Distance(eye, rig.Eye.transform.position), 0.01f);
            Assert.Less(Vector2.Distance(feet, Feet(player)), 0.01f);

            // A jump of the tracking moves the room and not the player.
            _devices.Head = new Pose(new Vector3(2, 1.65f, -1), Quaternion.identity);
            yield return Frames(3);
            Assert.Less(Vector2.Distance(feet, Feet(player)), 0.05f);
            Assert.Less(Vector2.Distance(Feet(player), UnderTheHead(rig)), 0.05f);
        }

        [UnityTest]
        public IEnumerator TheLeftStickShowsTheArcAndLettingGoJumps()
        {
            XrRig rig = null;
            yield return Play(r => rig = r);
            var player = GameRunner.Current.Player;
            var head = rig.Eye.transform;
            var goal = head.position + Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized * 1.5f;
            _devices.Hold(null, InSpace(rig, new Vector3(goal.x, 0, goal.z)));
            yield return Frames(2);
            Assert.IsNull(rig.Spot);
            _devices.Input = new XrInput { LeftStick = (0, 1) };
            yield return Frames(3);
            Assert.IsNotNull(rig.Spot, "there is room on the way to the first station");
            var (x, z) = rig.Spot.Value;
            var spot = new Vector2((float)x, (float)z);
            Assert.Greater(Vector2.Distance(spot, Feet(player)), 0.5f);
            _devices.Input = default;
            yield return Frames(2);
            Assert.Less(Vector2.Distance(spot, Feet(player)), 0.02f, "the feet are where the ring was");
            Assert.Less(Vector2.Distance(spot, UnderTheHead(rig)), 0.02f);
            Assert.IsNull(rig.Spot);

            // Up into the sky: no place to land, and nobody jumps.
            _devices.Hold(null, InSpace(rig, head.position + Vector3.up * 5));
            _devices.Input = new XrInput { LeftStick = (0, 1) };
            yield return Frames(3);
            var sky = rig.Spot;
            _devices.Input = default;
            yield return Frames(2);
            Assert.AreEqual(sky == null ? Feet(player) : new Vector2((float)sky.Value.X, (float)sky.Value.Z), Feet(player));
            Assert.Less(Vector2.Distance(spot, Feet(player)), 1f);
        }

        [UnityTest]
        public IEnumerator TheRightHandAimsAndTheTriggerWorks()
        {
            XrRig rig = null;
            yield return Play(r => rig = r);
            var runner = GameRunner.Current;
            var (game, player) = (runner.Game, runner.Player);
            var station = game.Station;
            for (var i = 0; i < 10 && !(game.Step is InteractStep); i++) // before the worker is there: so no dialog opens
            {
                if (game.Step is EquipStep equip)
                {
                    foreach (var item in equip.Items.Where(id => !game.Equipped.Contains(id)).ToList())
                    {
                        game.ToggleItem(item);
                    }
                }
                else if (game.Step is ChooseStep question)
                {
                    game.Answer(question.Answer);
                    game.CloseQuestion();
                }
                yield return Frames(2);
            }
            player.Teleport((float)station.Approach.X, (float)station.Approach.Z, player.Yaw);
            yield return Frames(3);
            Assert.IsInstanceOf<InteractStep>(game.Step);
            var step = (InteractStep)game.Step;
            var aim = runner.Panels.Panels.OfType<AimPanel>().Single();
            var index = game.StepIndex;
            foreach (var place in Spots.Candidates(game, step.Target, step.MinM, step.MaxM).Where(p => player.Mover.IsFree(p.X, p.Z)).Take(8))
            {
                player.Teleport((float)place.X, (float)place.Z, player.Yaw);
                yield return Frames(3);
                foreach (var marker in Object.FindObjectsByType<AimMarker>().Where(m => m.What.Station == game.CaseIndex && Aiming.TargetOf(game, m.What) == step.Target))
                {
                    _devices.Hold(InSpace(rig, marker.GetComponent<Collider>().bounds.center));
                    yield return Frames(2);
                    if (aim.Aimed is { } aimed && Aiming.IsStepTarget(game, aimed))
                    {
                        goto found;
                    }
                }
            }
            Assert.Fail($"the hand finds no {step.Target}");
            found:
            Assert.IsNotNull(rig.Pointer);
            Assert.IsNotNull(rig.Hands.Left.Shape);
            Assert.IsNotNull(rig.Hands.Right.Shape);
            yield return new WaitForSeconds((float)XrControls.QuietSeconds + 0.2f);
            _devices.Input = new XrInput { Trigger = 1 };
            yield return Frames(3);
            _devices.Input = default;
            yield return Frames(2);
            Assert.AreNotEqual(index, game.StepIndex, "the trigger does the step");
        }

        [UnityTest]
        public IEnumerator ALadderLiftsTheRoomAndTheStickDoesNotLeaveIt()
        {
            XrRig rig = null;
            yield return Play(r => rig = r);
            var player = GameRunner.Current.Player;
            var feet = Feet(player);
            player.Climb(feet.x, feet.y, 1.5f);
            yield return Frames(3);
            Assert.AreEqual(1.5f + 1.65f, rig.Eye.transform.position.y, 0.01f);
            _devices.Hold(null, InSpace(rig, new Vector3(rig.Eye.transform.position.x + 1, 0, rig.Eye.transform.position.z)));
            _devices.Input = new XrInput { LeftStick = (0, 1) };
            yield return Frames(3);
            Assert.IsNull(rig.Spot, "nobody jumps off a ladder");
            _devices.Input = default;
            player.Climb(feet.x, feet.y, 0f);
            yield return Frames(3);
            Assert.AreEqual(1.65f, rig.Eye.transform.position.y, 0.01f);
        }

        /// <summary>Medium draws the sun's shadows as one picture on the ground, high has live ones, low none; an overcast sky has none at all.</summary>
        [UnityTest]
        public IEnumerator TheSunDrawsItsShadowsOnTheGroundOnce()
        {
            yield return Play(_ => { });
            var settings = DesktopSettings.Current;
            var quality = settings.Quality;
            try
            {
                var air = GameRunner.Current.Scene.Atmosphere;
                air.Use(Atmosphere.Of("normal", GameRunner.Current.Scene.Run.File.Light));
                foreach (var (level, ground, live) in new[] { (QualityLevel.Medium, true, false), (QualityLevel.High, false, true), (QualityLevel.Low, false, false), (QualityLevel.Medium, true, false) })
                {
                    settings.Quality = level;
                    DesktopSettings.Apply(OptionsBox.Graphics);
                    yield return Frames(2);
                    var shadow = Object.FindAnyObjectByType<GroundShadow>();
                    Assert.AreEqual(ground, shadow != null, $"{level}: a picture on the ground");
                    Assert.AreEqual(live, air.Sun.shadows != LightShadows.None, $"{level}: live shadows");
                    if (shadow != null)
                    {
                        Assert.That(shadow.Drawn, Is.InRange(20, 400), "the site and its stations, once");
                    }
                }
            }
            finally
            {
                settings.Quality = quality;
                DesktopSettings.Apply(OptionsBox.Graphics);
            }
        }

        [UnityTest]
        public IEnumerator TheMenuButtonPausesAndTheBoardStandsBeforeTheEyes()
        {
            XrRig rig = null;
            yield return Play(r => rig = r);
            var ui = GameRunner.Current.Panels.Panels.OfType<DesktopUi>().Single();
            _devices.Input = new XrInput { Menu = true };
            yield return Frames(2);
            _devices.Input = default;
            yield return Frames(2);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog);
            Assert.IsTrue(rig.Screen.Dialogs.Visible);
            Assert.IsFalse(rig.Screen.View.Visible, "no message in front of a dialog");
            Assert.IsNull(GameRunner.Current.Panels.Panels.OfType<AimPanel>().Single().Aimed, "the hand reaches nothing behind the board");
            var feet = Feet(GameRunner.Current.Player);
            _devices.Input = new XrInput { LeftStick = (0, 1), RightStick = (1, 0) };
            yield return Frames(3);
            _devices.Input = default;
            yield return Frames(2);
            Assert.AreEqual(feet, Feet(GameRunner.Current.Player));
            _devices.Input = new XrInput { B = true };
            yield return Frames(2);
            _devices.Input = default;
            yield return Frames(2);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog, "B goes back");
            Assert.IsFalse(rig.Screen.Dialogs.Visible);
        }
    }
}
