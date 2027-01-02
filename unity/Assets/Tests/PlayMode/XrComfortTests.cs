using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Box = HvGame.Rules.Box;
using Object = UnityEngine.Object;
using StormStrike = HvGame.SceneData.StormStrike;

namespace HvGame.Tests
{
    /// <summary>
    /// The rules of comfort in docs/desktop-guidelines.md ("Only in VR") over the whole headset app (T-553), as version 3's <c>XrRuntimeTests</c>: nothing but the player moves
    /// the view, at most three pulses a second, accidents are felt and dark when the view jumps, the head's height never counts, and the hands wear and hold what the worker does.
    /// </summary>
    public class XrComfortTests : XrPlay
    {
        private const int Rate = 72;

        private readonly struct Seen
        {
            public Seen(Vector3 eye, Vector3 way, bool dying, XrCover cover, bool arc)
            {
                (Eye, Way, Dying, Cover, Arc) = (eye, way, dying, cover, arc);
            }

            public Vector3 Eye { get; }

            public Vector3 Way { get; }

            public bool Dying { get; }

            public XrCover Cover { get; }

            public bool Arc { get; }

            public bool MovedFrom(Seen last) => Vector3.Distance(Eye, last.Eye) > 0.001f || Vector3.Angle(Way, last.Way) > 0.1f;
        }

        private readonly List<Seen> _seen = new List<Seen>();

        private new IEnumerator Play(string weather = "normal")
        {
            _seen.Clear();
            yield return base.Play(weather);
            Time.captureDeltaTime = 1f / Rate; // as in the headset, however slow the machine is
            yield return Frames(3);
        }

        // Keeps what each frame showed. The cover comes at the end of a frame, so it is read in the next.
        private IEnumerator Watch(int frames, Func<bool> done = null)
        {
            for (var i = 0; i < frames && done?.Invoke() != true; i++)
            {
                var (eye, way, dying) = (Rig.Eye.transform.position, Rig.Eye.transform.forward, TheRules.Dying);
                yield return null;
                _seen.Add(new Seen(eye, way, dying, Rig.Shade.Cover, Runner.Scene.Effects.Fall.Arc));
            }
        }

        private static void Strike()
        {
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24", Box = new Box(new Vec3(-0.1, 0, -0.1), new Vec3(0.1, 3, 0.1)),
            };
            TheRules.Electrocute(part, TheRules.Pool.Voltages["hv24"], Player.FeetX, Player.FeetZ);
        }

        [UnityTest]
        public IEnumerator AnElectrocutionIsFeltAndNeverMovesTheView() => Accident(false);

        [UnityTest]
        public IEnumerator BurningClothesAreFeltAndNeverMoveTheView() => Accident(true);

        private IEnumerator Accident(bool burns)
        {
            yield return Play(); // seed 42 has the cabinet on fire
            if (burns)
            {
                var index = TheRules.Stations.ToList().FindIndex(s => s.Fire != null);
                var (from, box) = (TheRules.Stations[index].Approach, TheRules.Stations[index].Fire.Box);
                var (x, z) = ((box.Min.X + box.Max.X) / 2, (box.Min.Z + box.Max.Z) / 2);
                var t = 0.0;
                (double X, double Z) At() => (from.X + (x - from.X) * t, from.Z + (z - from.Z) * t);
                while (t < 1 && TheRules.NearestFire(At().X, At().Z).Value.Distance > 0.5 * TheRules.Pool.Fire.BurnM)
                {
                    t += 0.005;
                }
                Player.Teleport((float)At().X, (float)At().Z, Player.Yaw);
            }
            else
            {
                var (x, z) = (Player.FeetX, Player.FeetZ); // the run begins on the place to which the accident leads back
                var aside = Enumerable.Range(0, 12).Select(i => (X: x + 1.5 * Math.Cos(i * Math.PI / 6), Z: z + 1.5 * Math.Sin(i * Math.PI / 6)))
                    .First(at => Player.Mover.IsFree(at.X, at.Z) && !Lethal(at.X, at.Z));
                Player.Teleport((float)aside.X, (float)aside.Z, Player.Yaw);
                yield return Frames(3);
                Strike();
            }
            yield return Until(() => TheRules.Dying, "no accident");
            Assert.AreEqual(burns, TheRules.Burning);
            yield return Frames(3);
            Devices.Pulses.Clear();
            var body = Feet();
            _seen.Clear();
            yield return Watch(20);
            if (burns)
            {
                var flames = Object.FindObjectsByType<MeshRenderer>().Where(r => r.enabled && r.name.StartsWith("Flame ") && r.transform.parent.name == "Fall").ToList();
                Assert.IsNotEmpty(flames);
                foreach (var at in flames.Select(f => f.transform.position))
                {
                    Assert.Less(Vector2.Distance(body, new Vector2(at.x, -at.z)), 0.6f, "the flames stand around the body");
                }
            }
            yield return Watch(6 * Rate, () => !TheRules.Dying);
            Assert.IsFalse(TheRules.Dying, "the accident ends");
            yield return Watch(Rate);

            for (var i = 1; i < _seen.Count; i++)
            {
                if (_seen[i].MovedFrom(_seen[i - 1]))
                {
                    Assert.IsFalse(_seen[i].Dying, $"the view moves during the accident, in frame {i}");
                    Assert.Greater(_seen[i].Cover.Dark, 0.9, $"the view jumps in frame {i} and is seen");
                }
            }
            Assert.Greater(Vector2.Distance(body, Feet()), 0.5f, "the player is back at the station");
            Assert.Less(Vector2.Distance(Feet(), UnderTheHead()), 0.02f);
            Assert.AreEqual(!burns, _seen.Any(s => s.Dying && s.Arc), "the arc in the scene");
            Assert.Less(_seen[_seen.Count - 1].Cover.Dark, 0.05, "the view comes back");

            var (left, right) = (Devices.Pulses.Where(p => p.Left).ToList(), Devices.Pulses.Where(p => !p.Left).ToList());
            Assert.Greater(right.Count, 3, "it is felt");
            CollectionAssert.AreEqual(right.Select(p => p.Strength), left.Select(p => p.Strength), "in both hands");
            Assert.Less(right[right.Count - 1].Strength, 0.25, "it fades");
        }

        [UnityTest]
        public IEnumerator WithoutVibrationNothingIsFeltNorMadeUpFor()
        {
            yield return Play();
            yield return Frames(Rate);
            Devices.Pulses.Clear();
            DesktopSettings.Comfort.Vibration = false;
            TheRules.ToggleItem("hv_detector"); // the first tool goes into the hand, else a click
            yield return Frames(5);
            DesktopSettings.Comfort.Vibration = true;
            yield return Frames(5);
            Assert.IsEmpty(Devices.Pulses);
            TheRules.ToggleItem("hv_detector"); // laid down
            yield return Frames(5);
            Assert.AreEqual(1, Devices.Pulses.Count);
            Assert.IsFalse(Devices.Pulses[0].Left, "the hand that holds tools");
        }

        [UnityTest]
        public IEnumerator ATurnHasDarkEdgesAndAJumpAndALadderAShortNight()
        {
            yield return Play();
            yield return Watch(Rate / 2);
            foreach (var (what, act) in new (string, Action)[]
            {
                ("turn", () => Devices.Input = new XrInput { RightStick = (1, 0) }),
                ("jump", () => Player.Teleport(Player.FeetX, Player.FeetZ - 0.5f, Player.Yaw)),
                ("up a ladder", () => Player.Climb(Player.FeetX, Player.FeetZ, 1.5f)),
                ("down again", () => Player.Climb(Player.FeetX, Player.FeetZ, 0)),
            })
            {
                _seen.Clear();
                yield return Watch(2);
                act();
                yield return Watch(Rate);
                Devices.Input = default;
                var moves = Enumerable.Range(1, _seen.Count - 1).Where(i => _seen[i].MovedFrom(_seen[i - 1])).ToList();
                Assert.AreEqual(1, moves.Count, $"{what}: one step, not a ride");
                var cover = _seen[moves[0]].Cover;
                Assert.IsTrue(what == "turn" ? cover.ClearDeg < 90 : cover.Dark > 0.9, $"{what}: {cover.ClearDeg} degrees clear, {cover.Dark} dark");
                Assert.Less(_seen[_seen.Count - 1].Cover.Dark, 0.01, "clear again");
                Assert.AreEqual(XrComfort.OpenDeg, _seen[_seen.Count - 1].Cover.ClearDeg, 1);
            }
        }

        /// <summary>
        /// The first pictures of a scene are black (T-570): from the first frame until the head has a pose and the finished scene was drawn for some frames; without a pose it opens
        /// too. Each new run builds the scene anew.
        /// </summary>
        [UnityTest]
        public IEnumerator ASceneBeginsInTheDarkAndAlwaysOpens([Values] bool posed)
        {
            for (var run = 0; run < 2; run++)
            {
                yield return LoadBoot();
                var lobby = Object.FindAnyObjectByType<XrLobby>();
                yield return Until(() => lobby.Opened, "the start board's scene opens");
                Assert.IsTrue(lobby.Screen.Dialogs.Visible);
                Time.captureDeltaTime = 1f / Rate;
                Devices.Head = posed ? Devices.Head : null;
                Object.FindAnyObjectByType<StartScreen>().PressStart();
                yield return Until(() => Runner != null && Runner.Rig is XrRig, "the run did not start in the headset", 120);
                var (rig, black) = ((XrRig)Runner.Rig, 0);
                for (; !rig.Opened && black < 2 * XrOpening.MostSeconds * Rate; black++)
                {
                    Assert.AreEqual(1, rig.Shade.Cover.Dark, $"run {run}, frame {black}");
                    Assert.IsTrue(rig.Shade.Covers);
                    yield return null;
                }
                Assert.IsTrue(rig.Opened);
                var most = (int)((XrOpening.MostSeconds - 0.2) * Rate); // in the game's time: the threads that paint the sky may take longer than these frames
                Assert.That(black, Is.InRange(posed ? XrOpening.Frames - 1 : most, (int)((XrOpening.MostSeconds + 0.2) * Rate)));
                Assert.IsTrue(Runner.Scene.Painted || black >= most, $"run {run}: it opened after {black} frames without its sky");
                yield return Frames(Rate); // the fade
                Assert.Less(rig.Shade.Cover.Dark, 0.001);
                Time.captureDeltaTime = 0;
                Devices.Head = new Pose(new Vector3(0, 1.65f, 0), Quaternion.identity);
            }
        }

        /// <summary>The bright board of the message stands at its new place in the first frame after a step of the view: gliding after it, it would be one change of the light more (T-566).</summary>
        [UnityTest]
        public IEnumerator TheMessageStandsAtItsNewPlaceAtOnce()
        {
            yield return Play();
            var (x, z) = (Player.FeetX, Player.FeetZ);
            Vector3 Stands() // without the place that it has found beside the hands (T-572)
            {
                var (board, place) = (Rig.Screen.View.Place, Ui.Boards.Place.Goal);
                return Rig.Eye.transform.InverseTransformPoint(board.position - (board.right * (float)place.X - board.up * (float)place.Y) * (float)XrBoards.View.UnitM);
            }
            foreach (var (what, act) in new (string, Action)[]
            {
                ("turn", () => Devices.Input = new XrInput { RightStick = (1, 0) }),
                ("jump", () => Player.Teleport(x, z - 0.5f, Player.Yaw)),
                ("turned around", () => Player.Teleport(x, z, Player.Yaw + 2)),
            })
            {
                Ui.Flow.Say("A message before the eyes.");
                yield return Frames(Rate / 2);
                Assert.IsTrue(Rig.Screen.View.Visible);
                var (eye, before) = (Rig.Eye.transform, Rig.Eye.transform.localToWorldMatrix);
                act();
                for (var i = 0; i < 5 && eye.localToWorldMatrix == before; i++)
                {
                    yield return null;
                }
                yield return null; // the boards come at the end of a frame
                var at = Stands();
                yield return Frames(20);
                Assert.Less(Vector3.Distance(at, Stands()), 0.05f, $"{what}: the board glides");
                Devices.Input = default;
                yield return Frames(3);
            }
        }

        /// <summary>The worst that a player can do: turning and jumping without a stop, an electrocution in the middle of it, and the strong flashes chosen.</summary>
        [UnityTest]
        public IEnumerator TheViewPulsesAtMostThreeTimesASecond()
        {
            yield return Play();
            DesktopSettings.Current.ReduceFlash = false;
            Assert.IsFalse(ElectrocutionPanel.ReduceFlash);
            var (x, z) = (Player.FeetX, Player.FeetZ);
            for (var i = 0; i < 10 * Rate; i++)
            {
                Devices.Input = i % 8 < 4 ? new XrInput { RightStick = (i % 16 < 8 ? 1 : -1, 0) } : default;
                if (i == 4 * Rate)
                {
                    Strike();
                }
                if (i % 20 == 0 && !TheRules.Dying)
                {
                    Player.Teleport(x, z - (i % 40 == 0 ? 0.5f : 0), Player.Yaw);
                }
                yield return Watch(1);
            }
            Assert.IsTrue(_seen.Any(s => s.Cover.Flash > 0.2), "the electrocution flashes");
            Assert.IsTrue(_seen.Any(s => s.Cover.ClearDeg < 60), "turning narrows the view");
            var most = 0;
            foreach (var scene in new[] { 0.05, 0.2, 0.5, 1 })
            {
                foreach (var degrees in new[] { 0, 30, 40, 50, 60 })
                {
                    var dips = MostDips(_seen.Select(s => XrComfort.Light(s.Cover, scene, degrees * Math.PI / 180)).ToList());
                    Assert.LessOrEqual(dips, XrComfort.MostPulses, $"pulses in a second, {degrees} degrees from the middle, before a scene of brightness {scene}");
                    most = Math.Max(most, dips);
                }
            }
            Assert.GreaterOrEqual(most, 2, "so much happens that the limit matters");
        }

        // Falls by a tenth, each after a rise by as much, in the worst second (WCAG 2.3.1).
        private static int MostDips(IReadOnlyList<double> light)
        {
            var at = new List<int>();
            var (turn, falling) = (light[0], false);
            for (var i = 0; i < light.Count; i++)
            {
                if (falling ? light[i] - turn >= 0.1 : turn - light[i] >= 0.1)
                {
                    falling = !falling;
                    if (falling)
                    {
                        at.Add(i);
                    }
                    turn = light[i];
                }
                turn = falling ? Math.Min(turn, light[i]) : Math.Max(turn, light[i]);
            }
            return at.Count == 0 ? 0 : at.Max(from => at.Count(i => i >= from && i < from + Rate));
        }

        private static bool Lethal(double x, double z)
        {
            static (double, double, double) Triple(Vec3 v) => (v.X, v.Y, v.Z);
            return TheRules.Background.Any(p =>
                Zones.Classify(Zones.DistanceToBox(x, z, Triple(p.Box.Min), Triple(p.Box.Max)), TheRules.Pool.Voltages[p.Voltage]) == Zone.Live);
        }

        /// <summary>Behind the unfenced transformer one comes too close without a touch. Jumping there is no way around it, and the ring does not say so.</summary>
        [UnityTest]
        public IEnumerator AJumpIntoALiveWorkingZoneIsAnElectrocution()
        {
            yield return Play();
            var spots = new List<(double X, double Z)>();
            for (var x = -4.0; x <= 4; x += 0.05)
            {
                for (var z = -4.0; z <= 4; z += 0.05)
                {
                    if (Lethal(x, z) && Player.Mover.IsFree(x, z))
                    {
                        spots.Add((x, z));
                    }
                }
            }
            Assert.IsNotEmpty(spots, "the transformer can be approached");
            var (sx, sz) = spots.OrderByDescending(s => spots.Count(o => Math.Abs(o.X - s.X) + Math.Abs(o.Z - s.Z) < 0.12)).First(); // the middle of the widest place
            var far = Math.Sqrt(sx * sx + sz * sz);
            Player.Teleport((float)(sx * (1 + 1.5 / far)), (float)(sz * (1 + 1.5 / far)), Player.Yaw); // from the middle of the site past the spot
            yield return Frames(3);
            Assert.IsFalse(Lethal(Player.FeetX, Player.FeetZ));
            Assert.IsFalse(TheRules.Dying);
            var lives = TheRules.Lives;
            Devices.Input = new XrInput { LeftStick = (0, 1) };
            // As a person does it: look where the ring is, and move the hand by what is missing. Pointing at the spot itself is
            // not enough: the arc falls, so it lands 0.1 to 0.2 m short of it from here, and the zone is hardly deeper.
            var to = Vector3.Lerp(new Vector3(Player.FeetX, 0, -Player.FeetZ), new Vector3((float)sx, 0, -(float)sz), 0.5f);
            var (found, seen) = (false, new List<string>());
            for (var i = 0; i < 40 && !found; i++)
            {
                Devices.Hold(null, InSpace(to));
                yield return Frames(2);
                seen.Add(FormattableString.Invariant($"{to.x:0.00}/{-to.z:0.00} -> {(Rig.Spot is { } s ? $"{s.X:0.00}/{s.Z:0.00}" : "-")}"));
                if (Rig.Spot is { } spot)
                {
                    found = Lethal(spot.X, spot.Z);
                    to += 0.6f * new Vector3((float)(sx - spot.X), 0, -(float)(sz - spot.Z));
                }
                else
                {
                    to = Vector3.Lerp(to, new Vector3(Player.FeetX, 0, -Player.FeetZ), 0.1f);
                }
            }
            Assert.IsTrue(found, FormattableString.Invariant($"the ring stands in the live working zone at {sx:0.00}/{sz:0.00} as on any other free ground; seen: {string.Join(", ", seen)}"));
            Devices.Input = default;
            yield return Until(() => TheRules.Dying, "no electrocution after the jump", 5);
            Assert.AreEqual(lives - 1, TheRules.Lives);
        }

        [UnityTest]
        public IEnumerator AfterAGameOverTheReportStandsInTheBlackAndRestarts()
        {
            yield return Play();
            TheRules.Lives = 1;
            Strike();
            Assert.IsTrue(TheRules.GameOver);
            yield return Until(() => Ui.Flow.Dialog == Dialog.Report && Rig.Screen.Dialogs.Visible, "no report");
            yield return Frames(12);
            Assert.IsTrue(Rig.Shade.Covers);
            Assert.AreEqual(1, Rig.Shade.Cover.Dark, 0.001);
            int Order(string name) => Object.FindObjectsByType<MeshRenderer>().Single(r => r.name == name).sharedMaterial.renderQueue;
            Assert.Greater(Order("Board Dialog"), Order("Shade"), "the report is over the black");
            Assert.Greater(Order("Laser"), Order("Board Dialog"), "and the ray over the report");

            var run = Runner;
            yield return new WaitForSeconds((float)UiFlow.GuardSeconds + 0.1f);
            PointAt(Rig.Screen.Dialogs, XrPart.Dialog, Ui.PanelOf(Dialog.Report).Q("report-restart"));
            yield return Quiet();
            yield return Push(new XrInput { Trigger = 1 });
            yield return Until(() => run == null, "the trigger does not press Restart");
            yield return Until(() => Object.FindAnyObjectByType<XrLobby>() != null || (Runner != null && !TheRules.GameOver), "no new run");
        }

        [UnityTest]
        public IEnumerator TakingTheHeadsetOffPausesAndThePlayerGoesOnWhenReady()
        {
            yield return Play();
            Assert.AreEqual(Dialog.None, Ui.Flow.Dialog);
            Devices.Worn = false;
            yield return Frames(3);
            Assert.AreEqual(Dialog.Pause, Ui.Flow.Dialog);
            Assert.IsFalse(Runner.Running);
            Devices.Worn = true;
            yield return Frames(10);
            Assert.AreEqual(Dialog.Pause, Ui.Flow.Dialog, "nothing goes on by itself");
            yield return Push(new XrInput { Menu = true });
            Assert.AreEqual(Dialog.None, Ui.Flow.Dialog);
            Assert.IsTrue(Runner.Running);
        }

        [UnityTest]
        public IEnumerator ANewMiddleOfTheRoomAndJumpsOfTheTrackingLeaveTheFeet()
        {
            yield return Play();
            var (feet, yaw, lives) = (Feet(), Player.Yaw, TheRules.Lives);
            Devices.Recentred = true;
            yield return Frames(2); // the new pose comes later than the message
            Devices.Head = new Pose(new Vector3(0.2f, 1.65f, 0), Quaternion.Euler(0, 70, 0));
            yield return Frames(HeadTrack.SettleFrames + 4);
            Assert.Less(Vector2.Distance(feet, Feet()), 0.01f);
            Assert.Less(Vector2.Distance(Feet(), UnderTheHead()), 0.01f);
            Assert.AreEqual(0, Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, Player.Yaw * Mathf.Rad2Deg), 0.5f, "what was ahead is ahead");

            for (var i = 0; i < 8; i++)
            {
                var way = Quaternion.Euler(0, 45 * i, 0) * Vector3.forward * 1.5f;
                Devices.Head = new Pose(new Vector3(0, 1.65f, 0) + way, Quaternion.identity);
                yield return Frames(4);
                Assert.Less(Vector2.Distance(feet, Feet()), 0.05f, $"jump {i}");
                Assert.Less(Vector2.Distance(Feet(), UnderTheHead()), 0.05f, $"jump {i}");
            }
            Assert.AreEqual(lives, TheRules.Lives);
        }

        [UnityTest]
        public IEnumerator TheHeightOfTheHeadNeverCounts()
        {
            yield return Play();
            var feet = Feet();
            foreach (var height in new[] { 1.1f, 0.4f, 2.6f }) // sitting, lying, on a chair
            {
                Devices.Head = new Pose(new Vector3(0, height, 0), Quaternion.identity);
                Devices.Hold();
                yield return Frames(HeadTrack.SettleFrames + 4);
                Assert.AreEqual(height, Rig.Eye.transform.position.y, 0.01f, "the view is the player's own");
                Assert.AreEqual(0, Player.Elevation);
                Assert.AreEqual(0, TheRules.Elevation);
                Assert.Less(Vector2.Distance(feet, Feet()), 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator AHeadThroughTheFenceSeesDarkAndReachesNothing()
        {
            yield return Play();
            Assert.IsNotNull(Rig.Pointer);
            var (start, outward) = (Devices.Head.Value, Rig.Room.transform.InverseTransformDirection(Vector3.back)); // the gate is at the site's +z, the scene's -z
            var limit = Player.Mover.Limit;
            var steps = (int)Math.Ceiling((limit + 0.8 - Player.FeetZ) / 0.02);
            for (var i = 1; i <= steps; i++) // no faster than a person walks
            {
                Devices.Head = new Pose(start.position + outward * (0.02f * i), start.rotation);
                Devices.Hold();
                yield return null;
            }
            yield return Frames(3);
            Assert.LessOrEqual(Player.FeetZ, limit + 0.001);
            Assert.Greater(Vector2.Distance(Feet(), UnderTheHead()), XrComfort.AwayFullM);
            Assert.AreEqual(XrComfort.AwayDark, Rig.Shade.Cover.Dark, 0.01);
            Assert.IsNull(Rig.Pointer);

            for (var i = steps; i >= 0; i--)
            {
                Devices.Head = new Pose(start.position + outward * (0.02f * i), start.rotation);
                Devices.Hold();
                yield return null;
            }
            yield return Frames(Rate);
            Assert.IsNotNull(Rig.Pointer);
            Assert.Less(Rig.Shade.Cover.Dark, 0.01);
        }

        [UnityTest]
        public IEnumerator TheHandsWearAndHoldWhatTheWorkerDoes()
        {
            yield return Play();
            var (bare, arm) = (Rig.Hands.Right.Shape, Rig.Hands.Right.Arm);
            Assert.IsNull(Rig.Hands.Tool);
            Assert.IsFalse(Rig.Hands.Left.Cuff || Rig.Hands.Right.Cuff);
            TheRules.ToggleItem("hv_detector");
            TheRules.ToggleItem("gloves_class0");
            yield return Frames(3);
            Assert.AreSame(WorkerMeshes.Tool("hv_detector").Mesh, Rig.Hands.Tool);
            Assert.IsNotNull(bare);
            Assert.IsTrue(Rig.Hands.Left.Cuff && Rig.Hands.Right.Cuff, "gloves with a rolled edge");
            Assert.AreSame(arm, Rig.Hands.Right.Arm, "the workwear's sleeves are short");
            TheRules.ToggleItem("arc_suit");
            yield return Frames(3);
            Assert.IsNotNull(Rig.Hands.Left.Arm);
            Assert.AreNotSame(arm, Rig.Hands.Right.Arm, "the suit's sleeve");
        }

        [UnityTest]
        public IEnumerator TheRightHandTakesAToolFromTheLeftHandsBoardWhichMakesWayForTheArc()
        {
            yield return Play();
            foreach (var id in new[] { "hv_detector", "earthing_set", "lv_tester" })
            {
                TheRules.ToggleItem(id);
            }
            yield return Quiet();
            Assert.AreEqual(3, TheRules.ToolSlots.Count);
            for (var slot = 3; slot >= 1; slot--)
            {
                PointAt(Rig.Screen.Hand, XrPart.Hand, Rig.Screen.Belt.Query(className: "dt-belt-slot").ToList()[slot - 1]);
                yield return Frames(3);
                Assert.IsNull(Rig.Pointer, "the hand does not reach through the board");
                yield return Push(new XrInput { Trigger = 1 });
                Assert.AreEqual(TheRules.ToolSlots[slot - 1], TheRules.Held, $"tool {slot}");
            }
            Assert.AreEqual(1, Rig.Screen.Belt.style.opacity.value, 0.01f);
            Devices.Hold(null, InSpace(Rig.Eye.transform.position + Vector3.up * 5)); // into the sky: nobody jumps
            Devices.Input = new XrInput { LeftStick = (0, 1) };
            yield return Frames(Rate);
            Assert.Less(Rig.Screen.Belt.style.opacity.value, 0.5f, "the board makes way");
            Devices.Input = default;
            yield return Frames(Rate);
            Assert.AreEqual(0, Rig.Screen.Belt.style.opacity.value, 0.01f, "it does not go to and fro with every jump (T-572)");
            yield return Frames(Rate);
            Assert.AreEqual(1, Rig.Screen.Belt.style.opacity.value, 0.01f);
        }

        [UnityTest]
        public IEnumerator EveryWeatherIsThereAndLeavesTheView(
            [Values("normal", "haze", "heavy_rain", "thunderstorm", "extreme_heat", "snow", "volcanic_ash")] string weather)
        {
            yield return Play(weather);
            var scene = Runner.Scene;
            Assert.AreEqual(weather, TheRules.Weather.Id);
            Assert.AreEqual(weather is "heavy_rain" or "thunderstorm" or "snow" or "volcanic_ash", scene.Falling != null);
            Assert.AreEqual(weather is "snow" or "volcanic_ash", scene.Film != null);
            Assert.AreEqual(weather == "thunderstorm", scene.Storm != null);
            Assert.IsTrue(Object.FindObjectsByType<MeshRenderer>().All(r => r.name != "Shimmering air" || !r.enabled), "no shimmering air before the eyes");
            Assert.IsNotNull(Runner.Mood);

            TheRules.ToggleItem(ViewfinderModel.Tool);
            Assert.AreEqual(ViewfinderModel.Tool, TheRules.Held);
            Devices.Hold(new Vector3(2, 1, 2)); // the picture looks where the right hand points, not where the head looks
            yield return Until(() => Ui.FinderShown && Rig.Screen.Finder.Visible, "the thermographic camera has no board");
            yield return Frames(12);
            var camera = scene.Heat.GetComponentsInChildren<Camera>(true).Single();
            Assert.Less(Vector3.Distance(Rig.Room.Right.Aim.position, camera.transform.position), 0.05f);
            Assert.Less(Vector3.Angle(Rig.Room.Right.Aim.forward, camera.transform.forward), 1);
            Assert.AreEqual(0, Rig.Eye.cullingMask & (1 << HeatView.Layer), "the eyes do not see its world");

            _seen.Clear();
            yield return Watch(3);
            foreach (var (phase, seconds) in new[] { ("near", 90.0), ("sheltered", 4.0), ("passed", 6.0) })
            {
                Ui.ShowStorm(phase, seconds); // it darkens, rains and passes; without a storm nothing
                yield return Watch(6);
            }
            Assert.IsFalse(_seen.Any(s => s.MovedFrom(_seen[0])), "the weather moves nobody");
        }

        /// <summary>
        /// Every lightning counts as a full pulse of the view (T-565), however bright it is. Here the finished picture tells how bright: the eye looks at the first lightning, which
        /// comes while the sky still darkens, and at the next, which has lines, just before, at the brightest moment and after. What brightens and darkens by a tenth or more is
        /// written to the log; 0.006 steradian of it in a field of 10 degrees are a flash (WCAG 2.3.1), and then the lightning must be one of the pulses.
        /// </summary>
        [UnityTest]
        [Timeout(300000)] // the skies are painted first
        public IEnumerator ALightningCountsAsAFlashAndThePictureTellsHowBrightItIs()
        {
            yield return Play("thunderstorm");
            if (!CameraPicture.CanDraw)
            {
                Assert.Ignore("nothing is drawn without a graphics card");
            }
            Compile(ahead: true);
            var storm = Runner.Scene.Storm.Show;
            yield return Until(() => Runner.Scene.Storm.Ready, "the skies of the storm are painted", 120); // before, it stays the far one's brighter sky
            DesktopSettings.Current.ReduceFlash = false; // with it there is one slow fade without lines; Reset gives it back
            foreach (var strike in new[] { 0, 1 })
            {
                Ui.ShowStorm("near", 0, true, s => s.Strike == strike && s.Light > 0);
                Assert.AreEqual(strike, storm.Strike);
                var place = StormStrike.Of(strike);
                var way = StormStrike.Towards(place.AzimuthDeg, place.UpDeg);
                var look = Rig.Room.transform.InverseTransformDirection(new Vector3((float)way.X, (float)way.Y, -(float)way.Z));
                Devices.Head = new Pose(Devices.Head.Value.position, Quaternion.LookRotation(look));
                yield return Frames(HeadTrack.SettleFrames + 4);
                Time.timeScale = 0; // the rain and the clouds stand still, so that only the lightning differs
                yield return Frames(3);
                var first = Copy(See()); // in the Editor the first picture drawn of a scene may have a wrong light (T-571), and nothing was drawn until now
                Debug.Log(FormattableString.Invariant($"[Comfort] the picture before the measured ones of lightning {strike}: {Unready(first.GetPixels32()):0.00} % in the colours of surfaces that are not ready"));
                Object.Destroy(first);
                var (before, near) = (Light($"lightning-{strike}-before"), storm.Near);
                Assert.AreEqual(0, Brighter(before, Light()).Whole, "the picture was not right yet");
                Ui.ShowStorm("near", 0, true, s => s.Light > 0.98);
                Assert.Greater(storm.Light, 0.98);
                Assert.AreEqual(strike, storm.Strike);
                yield return Frames(3);
                var (bright, counts) = (Light($"lightning-{strike}"), Rig.SkyCounts);
                Ui.ShowStorm("near", 0, true, s => s.Light <= 0);
                Assert.AreEqual(0, storm.Light);
                yield return Frames(3);
                var after = Light();
                yield return Frames(3);
                var still = Brighter(after, Light()).Whole;
                var (area, whole, most) = Brighter(before.Zip(after, (b, a) => Math.Max(b, a)).ToArray(), bright);
                Debug.Log(FormattableString.Invariant(
                    $"[Comfort] lightning {strike} on a sky {near:0.00} dark: {area:0.00000} sr of a field of 10 degrees brighten by a tenth or more (a flash from {Flash} on), {whole:0.00000} sr of the whole view; most {most:0.000}, the view is {before.Average():0.000}, {bright.Average():0.000}, {after.Average():0.000}"));
                Assert.AreEqual(0, still, "something else changes the picture");
                Assert.Greater(most, place.Lines.Count > 0 ? 0.1 : 0.01, "the lightning is in the picture");
                Assert.IsTrue(counts || area < Flash, "as large as a flash and not counted");
                Time.timeScale = 1;
            }
        }

        /// <summary>Two jumps shortly before a lightning leave no room for it beside a third: it waits, and comes when the view has rested.</summary>
        [UnityTest]
        public IEnumerator ALightningWaitsUntilTheViewHasRested()
        {
            yield return Play("thunderstorm");
            DesktopSettings.Current.ReduceFlash = false;
            yield return Frames(2 * Rate);
            var storm = Runner.Scene.Storm.Show;
            var due = TheRules.Weather.Storm.Light.Near[0].FlashS;
            Ui.ShowStorm("near", due - 0.4); // it goes on by itself
            var (x, z) = (Player.FeetX, Player.FeetZ);
            Player.Teleport(x, z - 0.3f, Player.Yaw);
            yield return Frames(16);
            Player.Teleport(x, z, Player.Yaw);
            yield return Frames(3);
            Assert.AreEqual(0, storm.Light);
            Assert.IsTrue(Rig.SkyWaits);
            var (waited, room) = (0, false);
            while (storm.Light <= 0 && waited < 5 * Rate)
            {
                room = !Rig.SkyWaits;
                yield return null;
                waited++;
            }
            Assert.Greater(storm.Light, 0, "it comes");
            Assert.IsTrue(room, "only when there is room");
            Assert.Greater(waited, Rate / 2, "it was due long before");
            yield return Frames(2);
            Assert.IsTrue(Rig.SkyCounts);
        }

        // WCAG 2.3.1: a quarter of any field of 10 degrees, in steradians. The pictures of the lightning: pixels, half their view's tangent, and the side of a block of pixels.
        private const double Flash = 0.006, Half = 1;
        private const int Size = 1536, Block = 16;

        // The relative luminance (0 to 1) of every pixel of what one eye sees now, without the board of the messages.
        private float[] Light(string name = null)
        {
            var copy = Copy(See());
            var colours = copy.GetPixels32();
            var unready = Unready(colours);
            var linear = Enumerable.Range(0, 256).Select(v => Mathf.GammaToLinearSpace(v / 255f)).ToArray();
            var light = Array.ConvertAll(colours, c => 0.2126f * linear[c.r] + 0.7152f * linear[c.g] + 0.0722f * linear[c.b]);
            Keep(copy, name);
            Assert.Less(unready, PictureLook.UnreadyMost, $"{name}: surfaces were not ready when the picture was drawn");
            Assert.Greater(light.Average(), 0.04f, $"{name}: the picture is nearly black"); // the storm's own are at 0.09
            return light;
        }

        private static double Unready(Color32[] colours) => PictureLook.Unready(Size, Size, (x, y) => (colours[y * Size + x].r, colours[y * Size + x].g, colours[y * Size + x].b));

        private static Texture2D Copy(RenderTexture picture)
        {
            var copy = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            CameraPicture.Copy(picture, copy, 0);
            CameraPicture.Free(picture);
            return copy;
        }

        private RenderTexture See()
        {
            Rig.Screen.View.Show(false);
            var (head, picture) = (Rig.Eye, CameraPicture.New(Size, Size));
            var angle = head.fieldOfView;
            (head.fieldOfView, head.aspect) = (90, 1);
            Assert.IsTrue(CameraPicture.Draw(head, picture), "the renderer cannot draw into a picture");
            head.fieldOfView = angle;
            head.ResetAspect();
            return picture;
        }

        // In the Editor a shader that is not compiled yet is drawn in a plain colour, which would be measured instead of the scene (T-570). The built app has all its shaders.
        private static void Compile(bool ahead)
        {
#if UNITY_EDITOR
            UnityEditor.ShaderUtil.allowAsyncCompilation = !ahead;
#endif
        }

        /// <summary>The other tests compile as before.</summary>
        [TearDown]
        public void CompileAsBefore() => Compile(ahead: false);

        // Beside the results of the test run on GitHub, to look at.
        private static void Keep(Texture2D picture, string name)
        {
            var folder = Path.Combine(Application.dataPath, "..", "..", "unity-test-results");
            if (name != null && Directory.Exists(folder))
            {
                Assert.IsNull(CameraPicture.Save(picture, Path.Combine(folder, name + ".png")));
                return; // it is destroyed there
            }
            Object.Destroy(picture);
        }

        // How much of the worst field of 10 degrees and of the whole view is brighter by a tenth or more, in steradians, and the most that a pixel brightens.
        private static (double Field, double Whole, double Most) Brighter(float[] dark, float[] bright)
        {
            const double pixel = 2 * Half / Size;
            var (areas, most) = (new Dictionary<int, double>(), 0.0);
            for (var i = 0; i < dark.Length; i++)
            {
                var more = bright[i] - dark[i];
                most = Math.Max(most, more);
                if (more < 0.1f)
                {
                    continue;
                }
                var (x, y) = ((i % Size + 0.5) * pixel - Half, (i / Size + 0.5) * pixel - Half);
                var block = i / Size / Block * (Size / Block) + i % Size / Block;
                areas[block] = areas.GetValueOrDefault(block) + pixel * pixel / Math.Pow(1 + x * x + y * y, 1.5);
            }
            var blocks = areas.Select(a => (Way: new Vector3(Middle(a.Key % (Size / Block)), Middle(a.Key / (Size / Block)), 1).normalized, Area: a.Value)).ToList();
            var near = Mathf.Cos(6.2f * Mathf.Deg2Rad); // 5 degrees and the size of the blocks: rather too much than too little
            var field = blocks.Count == 0 ? 0 : blocks.Max(at => blocks.Where(b => Vector3.Dot(at.Way, b.Way) >= near).Sum(b => b.Area));
            return (field, blocks.Sum(b => b.Area), most);
            static float Middle(int block) => (float)((block + 0.5) * Block * pixel - Half);
        }

        [UnityTest]
        public IEnumerator TheLogTellsTheSpeedOfARun()
        {
            yield return Play();
            Time.captureDeltaTime = 0;
            LogAssert.Expect(LogType.Log, new Regex(@"^\[Speed\] .*pictures a second.*draw calls"));
            var log = new GameObject("Speed").AddComponent<XrSpeedLog>();
            yield return new WaitForSecondsRealtime((float)PlayStats.SkipS + 1.5f);
            Object.Destroy(log.gameObject);
            yield return Frames(2);
        }
    }
}
