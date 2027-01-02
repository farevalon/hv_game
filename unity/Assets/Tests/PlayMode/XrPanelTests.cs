using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HvGame.Tests
{
    /// <summary>
    /// The one UI of the desktop game on boards in the room (T-552), with the stand-in headset of <see cref="XrSceneTests"/>: every dialog is opened, read and closed with the
    /// controllers, no text names a key, no letters are too small, and the signs of the route stand in the room.
    /// </summary>
    public class XrPanelTests
    {
        private const float SmallestUnits = 14; // about one degree on every board (XrBoards)

        // What only a desktop has: its words, and its keys as a cap, in brackets, before a colon or after "press". The controllers have A, B, X and Y.
        private static readonly Regex Desktop = new Regex(@"\b(?:Esc|F11|Shift|[Mm]ouse|[Ww]heel|[Cc]lick\w*|[Kk]eyboard|full screen|top right|1-[49])\b"
            + @"|^[CEIMQTV]$|\([CEIMQTV]\)|(?<!\w)[CEIMQTV]:|\b[Pp]ress [CEIMQTV]\b|\b[CEIMQTV] or [A-Z]\b");

        private StandIn _devices;
        private XrRig _rig;
        private DesktopUi _ui;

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
            Time.captureDeltaTime = 0;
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
            Boot.QueryOverride = "?seed=42&weather=normal";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            yield return Until(() => Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            Assert.AreEqual(BootStatus.Ready, Boot.Current.Result.Status, Boot.Current.Result.Message);
            yield return Frames(3);
        }

        private IEnumerator Play()
        {
            yield return LoadBoot();
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            yield return Until(() => GameRunner.Current != null && GameRunner.Current.Rig is XrRig { Screen: not null }, "the run did not start in the headset");
            yield return Until(() => GameRunner.Current.Running, "the run does not begin");
            yield return Frames(HeadTrack.SettleFrames + 2);
            _rig = (XrRig)GameRunner.Current.Rig;
            yield return Until(() => _rig.Opened && _rig.Shade.Cover.Dark < 0.001, "the first black of the scene is over");
            _ui = GameRunner.Current.Panels.Panels.OfType<DesktopUi>().Single();
        }

        private static WaitForSeconds Quiet() => new WaitForSeconds((float)XrControls.QuietSeconds + 0.2f);

        private IEnumerator Push(XrInput input)
        {
            _devices.Input = input;
            yield return Frames(3);
            _devices.Input = default;
            yield return Frames(6); // a click comes at the end of a frame, and the frame after it still counts as open, so that it never acts in the world
        }

        // Points the right hand at the middle of an element on the dialogs' board.
        private void PointAt(XrBoard board, VisualElement element, Transform space)
        {
            Assert.IsNotNull(element);
            Assert.IsTrue(Seen(element), $"{element.name} is not shown");
            if (float.IsNaN(element.worldBound.width) || element.worldBound.width < 1)
            {
                Assert.Ignore("without a graphics card the panels have no size");
            }
            var area = XrPicture.AreaOf(XrPart.Dialog);
            Assert.IsTrue(area.Contains(element.worldBound.center), $"{element.name} is on the board: {element.worldBound}");
            var at = board.At(element.worldBound.center - area.position);
            _devices.Hold(space.InverseTransformPoint(at));
        }

        private IEnumerator Choose(string name)
        {
            PointAt(_rig.Screen.Dialogs, _ui.PanelOf(_ui.Flow.Dialog).Q(name), _rig.Room.transform);
            yield return Quiet();
            yield return Push(new XrInput { Trigger = 1 });
        }

        private static bool Seen(VisualElement element)
        {
            for (var e = element; e != null; e = e.parent)
            {
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden)
                {
                    return false;
                }
            }
            return true;
        }

        private static List<TextElement> TextsOf(VisualElement root) => root.Query<TextElement>().ToList().Where(t => !string.IsNullOrEmpty(t.text) && Seen(t)).ToList();

        private static void NoKeys(VisualElement root, string where)
        {
            foreach (var text in TextsOf(root))
            {
                Assert.IsFalse(Desktop.IsMatch(text.text), $"{where}: \"{text.text}\" speaks of a desktop");
            }
        }

        private static void Readable(VisualElement root, string where, float least = SmallestUnits)
        {
            var texts = TextsOf(root);
            Assert.Greater(texts.Count, 2, where);
            NoKeys(root, where);
            foreach (var text in texts)
            {
                Assert.GreaterOrEqual(text.resolvedStyle.fontSize, least - 0.01f, $"{where}: \"{text.text}\"");
            }
        }

        private void IsOpen(Dialog dialog)
        {
            Assert.AreEqual(dialog, _ui.Flow.Dialog);
            var open = ((Dialog[])Enum.GetValues(typeof(Dialog))).Where(d => d != Dialog.None && _ui.PanelOf(d) is { } p && Seen(p)).ToArray();
            Assert.AreEqual(dialog == Dialog.None ? Array.Empty<Dialog>() : new[] { dialog }, open, "one dialog at a time");
            var screen = _rig.Screen;
            Assert.AreEqual(dialog != Dialog.None, screen.Dialogs.Visible);
            if (dialog == Dialog.None)
            {
                NoKeys(_ui.Root, "in play");
                return;
            }
            Assert.IsFalse(screen.View.Visible, "no message in front of a dialog");
            var eye = _rig.Eye.transform;
            var way = screen.Dialogs.Place.position - eye.position;
            Assert.AreEqual(XrBoards.Dialog.DistanceM, way.magnitude, 0.1f);
            Assert.Greater(Vector3.Dot(Vector3.ProjectOnPlane(way, Vector3.up).normalized, Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized), 0.95f, "in front of the player");
            Readable(_ui.PanelOf(dialog), dialog.ToString());
        }

        private static void CompleteUntil(HvGame.Rules.Game game, Func<bool> there)
        {
            for (var i = 0; i < 60 && !there(); i++)
            {
                game.CompleteStep();
            }
            Assert.IsTrue(there());
        }

        [UnityTest]
        public IEnumerator EveryDialogIsOpenedReadAndClosedWithTheControllers()
        {
            yield return Play();
            var (flow, game) = (_ui.Flow, GameRunner.Current.Game);
            IsOpen(Dialog.None);
            Readable(XrPicture.HostOf(_ui.Root, XrPart.Hand), "the left hand's board");

            yield return Push(new XrInput { X = true });
            IsOpen(Dialog.Inventory);
            var item = _ui.PanelOf(Dialog.Inventory).Query<Button>().ToList().First(b => b.name.StartsWith("item-"));
            var id = item.name.Substring("item-".Length);
            yield return Choose(item.name);
            Assert.IsTrue(game.Equipped.Contains(id) || game.ToolSlots.Contains(id), $"{id} is taken");
            yield return Push(new XrInput { B = true });
            IsOpen(Dialog.None);
            yield return Push(new XrInput { X = true });
            yield return Choose("inventory-close");
            IsOpen(Dialog.None);

            yield return Push(new XrInput { Menu = true });
            IsOpen(Dialog.Pause);
            yield return Choose("pause-restart");
            Assert.AreEqual(PauseConfirm.Restart, flow.PauseConfirm, "asks first");
            yield return Choose("pause-confirm-no");
            Assert.AreEqual(PauseConfirm.None, flow.PauseConfirm);
            yield return Choose("pause-resume");
            IsOpen(Dialog.None);

            flow.ToggleScada();
            yield return Frames(4);
            IsOpen(Dialog.Scada);
            var diagram = _ui.PanelOf(Dialog.Scada).Q("scada-diagram");
            if (TextsOf(diagram).Count > 0)
            {
                Readable(diagram, "the SCADA picture", XrBoards.ScadaText);
            }
            yield return Choose("scada-close");
            IsOpen(Dialog.None);

            // The station's question, then its summary.
            CompleteUntil(game, () => game.Step is ChooseStep);
            var step = (ChooseStep)game.Step;
            var at = game.Station.Approach;
            GameRunner.Current.Player.Teleport((float)at.X, (float)at.Z, 0);
            yield return Frames(3);
            game.Interact(at.X, at.Z);
            yield return Frames(3);
            IsOpen(Dialog.Question);
            yield return Choose($"answer-{step.Answer + 1}");
            Assert.IsTrue(flow.Question.Answered);
            IsOpen(Dialog.Question);
            yield return Choose("question-continue");
            IsOpen(Dialog.None);

            CompleteUntil(game, () => game.Paused);
            yield return Until(() => flow.Dialog == Dialog.Summary, "the summary", 5);
            yield return Frames(3);
            IsOpen(Dialog.Summary);
            if (flow.Summary.Last.Length > 0)
            {
                Assert.IsTrue(Seen(_ui.PanelOf(Dialog.Summary).Q("summary-last")), "what the last step said is on the summary");
            }
            yield return Choose("summary-continue");
            IsOpen(Dialog.None);

            while (!game.Finished)
            {
                for (var i = 0; i < 60 && !game.Paused; i++) // step by step: the boards name what to press for each of them
                {
                    game.CompleteStep();
                    yield return Frames(2);
                    NoKeys(_ui.Root, $"{game.Kase?.Id} step {game.StepIndex}");
                }
                yield return Until(() => flow.Dialog == Dialog.Summary, "the summary", 5);
                flow.ContinueSummary();
                yield return Frames(2);
                NoKeys(_ui.Root, $"{game.Kase?.Id}");
            }
            yield return Until(() => flow.Dialog == Dialog.Report, "the report", 10);
            yield return Frames(3);
            IsOpen(Dialog.Report);
            Assert.IsFalse(Seen(_ui.PanelOf(Dialog.Report).Q("report-copy")), "nowhere to paste it in a headset");
            yield return Choose("report-restart");
            yield return Until(() => GameRunner.Current == null || GameRunner.Current.Game != game, "the report starts the run again", 10);
        }

        /// <summary>T-546: a pull that comes at once after a board has changed does nothing.</summary>
        [UnityTest]
        public IEnumerator APullInTheFirstHalfSecondChoosesNothing()
        {
            yield return Play();
            Time.captureDeltaTime = 0.02f; // on GitHub's computers a few slow frames are already half a second
            yield return Push(new XrInput { Menu = true });
            IsOpen(Dialog.Pause);
            PointAt(_rig.Screen.Dialogs, _ui.PanelOf(Dialog.Pause).Q("pause-resume"), _rig.Room.transform);
            yield return Frames(1);
            _devices.Input = new XrInput { Trigger = 1 };
            for (var t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                yield return null;
            }
            _devices.Input = default;
            yield return Frames(3);
            IsOpen(Dialog.Pause);
            yield return Choose("pause-resume");
            IsOpen(Dialog.None);
        }

        [TestCase("I or Esc to close")]
        [TestCase("Close (I)")]
        [TestCase("Q: next")]
        [TestCase("IN HAND 1 · Q: next tool")]
        [TestCase("E")]
        [TestCase("press E or C")]
        [TestCase("HAND EMPTY (1-9 / wheel / Q)")]
        public void TheTestKnowsTheKeysOfADesktop(string text) => Assert.IsTrue(Desktop.IsMatch(text));

        [TestCase("Close (X)")]
        [TestCase("A: next")]
        [TestCase("Task: 24 kV, L1")]
        [TestCase("X or B to close")]
        public void TheTestLeavesTheControllersButtons(string text) => Assert.IsFalse(Desktop.IsMatch(text));

        [UnityTest]
        public IEnumerator TheSeedIsTypedWithTheHand()
        {
            yield return LoadBoot();
            var lobby = Object.FindAnyObjectByType<XrLobby>();
            var start = Object.FindAnyObjectByType<StartScreen>().Root.Q<DesktopStart>();
            Readable(start, "the start screen");
            foreach (var digit in new[] { "digit-7", "digit-1" })
            {
                var key = start.Q<Button>(digit);
                start.Q<ScrollView>().ScrollTo(key);
                yield return Frames(2);
                PointAt(lobby.Screen.Dialogs, key, lobby.Room.transform);
                yield return Quiet();
                yield return Push(new XrInput { Trigger = 1 });
            }
            Assert.AreEqual("71", start.Seed.value);
        }

        /// <summary>The start board warns about flashing light at all times, and says it when the headset gives no height of the floor.</summary>
        [UnityTest]
        public IEnumerator TheStartBoardWarnsOfFlashingLightAndOfAMissingFloor()
        {
            yield return LoadBoot();
            var start = Object.FindAnyObjectByType<StartScreen>().Root.Q<DesktopStart>();
            var (flashing, floor) = (start.Q<Label>("start-flashing"), start.Q<Label>("start-no-floor"));
            StringAssert.Contains("seizure", flashing.text);
            Assert.IsTrue(Seen(flashing));
            Assert.IsNull(flashing.GetFirstAncestorOfType<ScrollView>(), "it never scrolls away");
            Assert.IsFalse(Seen(floor), "the floor is known");
            _devices.FloorKnown = false;
            yield return Frames(3);
            Assert.IsTrue(Seen(floor));
            NoKeys(start, "the start board");
            Readable(start, "the start board");
            foreach (var line in new[] { flashing, floor })
            {
                Assert.LessOrEqual(line.worldBound.yMax, start.Q("start-scroll").worldBound.yMin + 1, $"{line.name} is not covered");
            }
            _devices.FloorKnown = true;
            yield return Frames(3);
            Assert.IsFalse(Seen(floor), "found again");
        }

        /// <summary>The two lists of the start screen: opened, chosen from and closed with the ray.</summary>
        [UnityTest]
        public IEnumerator TheWeatherAndTheMoodAreChosenWithTheHand()
        {
            yield return LoadBoot();
            var lobby = Object.FindAnyObjectByType<XrLobby>();
            VisualElement Start() => Object.FindAnyObjectByType<StartScreen>().Root;
            IEnumerator Click(VisualElement element)
            {
                element.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(element);
                yield return Frames(3);
                PointAt(lobby.Screen.Dialogs, element, lobby.Room.transform);
                yield return Quiet();
                yield return Push(new XrInput { Trigger = 1 });
            }
            foreach (var (list, choice) in new[] { ("mood", "grumpy"), ("weather", "snow") }) // another weather draws the start screen again
            {
                DropList Field() => Start().Q<DropList>(list);
                yield return Click(Field());
                Assert.IsTrue(Field().IsOpen, $"{list}: the list is open");
                var row = Start().Q($"{list}-{choice}");
                Assert.IsNotNull(row, choice);
                Readable(Start().Q($"{list}-list"), $"the list {list}");
                var words = TextsOf(row).Single(t => t.text.Any(char.IsLetter)).text;
                yield return Click(row);
                yield return Until(() => Field() is { IsOpen: false } field && field.Shown.EndsWith(words), $"{list}: {words} is chosen", 10);
            }
            Assert.AreEqual("grumpy", DesktopSettings.Current.Mood);
            Assert.AreEqual("snow", Boot.Current.Result.Weather.Id);
        }

        /// <summary>The thermographic camera in the hand has its screen above it, facing the eyes, with letters large enough; put away, the board is gone.</summary>
        [UnityTest]
        public IEnumerator TheThermographicCameraHasItsBoard()
        {
            yield return Play();
            var (game, board) = (GameRunner.Current.Game, _rig.Screen.Finder);
            Assert.IsFalse(board.Visible);
            game.ToggleItem("thermal_camera");
            Assert.AreEqual("thermal_camera", game.Held);
            yield return Until(() => board.Visible, "the camera has no board", 5); // it may wait for about a second (T-572)
            yield return Frames(XrBoards.PlayFrames + 3);
            var (eye, hand) = (_rig.Eye.transform.position, _rig.Room.Right.Grip.position);
            Assert.Less(Vector3.Distance(board.Place.position, hand), 0.5f, "at the hand that holds the camera");
            Assert.Greater(Mathf.Abs(Vector3.Dot(board.Place.forward, (board.Place.position - eye).normalized)), 0.9f, "its front to the eyes");
            var panel = _ui.Root.Q("viewfinder");
            var texts = TextsOf(panel);
            Assert.Greater(texts.Count, 0);
            NoKeys(panel, "the camera's board");
            foreach (var text in texts)
            {
                var high = text.resolvedStyle.fontSize * panel.resolvedStyle.scale.value.y * XrBoards.Finder.WidthM / XrBoards.Finder.UnitsX;
                Assert.GreaterOrEqual(Mathf.Rad2Deg * high / XrBoards.Finder.DistanceM, 0.95, $"\"{text.text}\" is too small");
            }
            game.ToggleItem("thermal_camera");
            yield return Until(() => !board.Visible, "the camera is put away", 5);
        }

        /// <summary>T-545: the scroll bar has its room also while it is hidden, so it changes the width of no text and can never go on and off without end.</summary>
        [UnityTest]
        public IEnumerator TheScrollBarChangesNoWidth()
        {
            yield return Play();
            yield return Push(new XrInput { Menu = true });
            var scroll = _ui.PanelOf(Dialog.Pause).Q<ScrollView>("scroll");
            var extra = new VisualElement();
            extra.style.flexShrink = 0;
            scroll.Add(extra);
            var widths = new List<float>();
            foreach (var height in new[] { 0, 3000, 0 })
            {
                extra.style.height = height;
                yield return Frames(3);
                widths.Add(scroll.contentContainer.layout.width);
                if (height > 0)
                {
                    Assert.AreEqual(DisplayStyle.Flex, scroll.verticalScroller.resolvedStyle.display, "the bar is there");
                }
            }
            Assert.AreEqual(widths[0], widths[1], 0.1f);
            Assert.AreEqual(widths[0], widths[2], 0.1f);
        }

        /// <summary>A prompt that is one line without its cap and two beside it.</summary>
        [UnityTest]
        public IEnumerator TheBoxOfThePromptHoldsAllItsLines()
        {
            yield return Play();
            var box = new PromptBox();
            XrPicture.HostOf(_ui.Root, XrPart.View).Add(box);
            box.style.alignSelf = Align.Center;
            foreach (var prompt in new[] { "E: Scan the panel through the IR window", "E: Sign in at the access board of the bay", "X: use", "Go closer to the marked part of the station and aim at it" })
            {
                box.Show(prompt, true);
                yield return Frames(3);
                var words = box.Query<Label>().ToList().Where(l => l.text.Length > 0 && Seen(l)).ToList();
                Assert.Greater(words.Count, 0);
                foreach (var label in words)
                {
                    var needs = label.MeasureTextSize(label.text, label.contentRect.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y;
                    Assert.GreaterOrEqual(label.contentRect.height, needs - 1, $"\"{label.text}\" is cut");
                    Assert.LessOrEqual(label.worldBound.yMax, box.worldBound.yMax + 0.5f, $"\"{label.text}\" runs out of its box");
                }
                Assert.LessOrEqual(box.worldBound.width, 430.5f);
            }
            box.RemoveFromHierarchy();
        }

        [UnityTest]
        public IEnumerator TheSignsOfTheRouteStandInTheRoom()
        {
            yield return Play();
            _ui.Flow.SetGuide(true);
            yield return Frames(3);
            var faces = Object.FindObjectsByType<MeshRenderer>().Where(r => r.name.StartsWith("Guide ")).ToArray();
            Assert.GreaterOrEqual(faces.Length, GameRunner.Current.Game.Stations.Count);
            var shown = faces.Where(f => f.enabled).ToArray();
            Assert.Greater(shown.Length, 0, "Guide me shows no number");
            var eyes = _rig.Eye.transform.position;
            foreach (var face in shown)
            {
                Assert.Greater(Vector3.Dot(face.transform.forward, (face.transform.position - eyes).normalized), 0.999f, "turned to the eyes");
                Assert.IsNotNull(face.sharedMaterial);
            }
            _ui.Flow.SetGuide(false);
            yield return Frames(3);
            Assert.IsFalse(faces.Any(f => f != null && f.enabled));
        }

        [Test]
        public void TheSignsHaveAPlaceOfTheirOwnInThePicture()
        {
            var whole = new Rect(0, 0, XrPicture.Units.x, XrPicture.Units.y);
            var boards = ((XrPart[])Enum.GetValues(typeof(XrPart))).Select(XrPicture.AreaOf).ToList();
            var areas = boards.Concat(Enumerable.Range(0, XrPicture.Signs).Select(XrPicture.SignArea)).ToList();
            for (var i = 0; i < areas.Count; i++)
            {
                Assert.IsTrue(whole.Contains(areas[i].min) && areas[i].xMax <= whole.xMax && areas[i].yMax <= whole.yMax, $"{areas[i]}");
                for (var j = 0; j < i; j++)
                {
                    Assert.IsFalse(areas[i].Overlaps(areas[j]), $"{areas[i]} and {areas[j]}");
                }
            }
        }

        /// <summary>In play the panels are drawn in some frames only; a dialog in every one.</summary>
        [UnityTest]
        public IEnumerator ThePanelsRestBetweenTheirTurns()
        {
            yield return Play();
            yield return new WaitForSeconds(1);
            var drawn = 0;
            for (var i = 0; i < 40; i++)
            {
                yield return null;
                drawn += _rig.Screen.Drawn ? 1 : 0;
            }
            Assert.GreaterOrEqual(drawn, 40 / XrBoards.PlayFrames - 1);
            Assert.Less(drawn, 30);
            yield return Push(new XrInput { Menu = true });
            for (var i = 0; i < 8; i++)
            {
                yield return null;
                Assert.IsTrue(_rig.Screen.Drawn);
            }
        }
    }
}
