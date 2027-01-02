using System;
using System.Collections;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HvGame.Tests
{
    /// <summary>
    /// The way from the headset's devices to the game (T-550): <see cref="VirtualHeadset"/> adds them to the Input System, and the game's own <see cref="XrDevices"/> reads
    /// them. The other tests give the poses behind it. Here the devices are there and tracked before the game asks, as in every scene after the first.
    /// </summary>
    public class XrDevicesTests
    {
        private StandIn _says;
        private VirtualHeadset _headset;
        private InputSettings.BackgroundBehavior _background;
        private bool _front;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

        [SetUp]
        public void PutOnAHeadset()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _front = true;
            _says = new StandIn();
            _says.Hold();
            _headset = new VirtualHeadset();
            XrRoom.StandInDevices = () => new XrDevices(() => _front); // a test run has no window with the focus
            Headset.Override = true;
            DesktopSettings.Forget();
        }

        [TearDown]
        public void Reset()
        {
            _headset.Dispose();
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            Headset.Override = null;
            XrRoom.StandInDevices = null;
            DesktopSettings.Forget();
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        // The devices say it, and the game has read it.
        private IEnumerator Say(int frames = 4)
        {
            _headset.Say(_says);
            for (var i = 0; i < frames; i++)
            {
                yield return null;
            }
        }

        private static IEnumerator Until(Func<bool> done, string what)
        {
            for (var waited = 0f; !done() && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        private static void Same(Pose wanted, Pose? read, string what)
        {
            Assert.IsNotNull(read, what);
            Assert.Less((wanted.position - read.Value.position).magnitude, 1e-4f, what);
            Assert.Less(Quaternion.Angle(wanted.rotation, read.Value.rotation), 0.1f, what);
        }

        [UnityTest]
        public IEnumerator WhatWasTrackedBeforeIsReadAtOnce()
        {
            yield return Say();
            using var late = new InputAction("late", InputActionType.PassThrough, "<XRController>{RightHand}/isTracked");
            late.Enable();
            using var devices = new XrDevices(() => _front);
            Assert.IsTrue(devices.Worn);
            Same(_says.Head.Value, devices.Head, "head");
            Same(_says.Left.Value.Grip, devices.Left?.Grip, "left fist");
            Same(_says.Right.Value.Grip, devices.Right?.Grip, "right fist");
            Same(_says.Right.Value.Aim, devices.Right?.Aim, "where the right hand points");
            Assert.IsFalse(devices.Read().LeftLost);
            yield return null;
            yield return null;
            Debug.Log($"[Test] the value of a pass-through action made later: {late.ReadValue<float>()}"); // 0 is why XrDevices reads the controls
            Assert.IsNotNull(devices.Right);
        }

        [UnityTest]
        public IEnumerator EveryButtonAndStickArrivesAtItsPlace()
        {
            yield return Say();
            using var devices = new XrDevices(() => _front);
            Assert.AreEqual(default(XrInput), devices.Read(), "nothing is pressed");
            foreach (var wanted in new[]
            {
                new XrInput { LeftStick = (0.25, 0.75) }, new XrInput { RightStick = (-1, 0.5) }, new XrInput { Trigger = 1 }, new XrInput { Grip = 1 }, new XrInput { A = true },
                new XrInput { B = true }, new XrInput { X = true }, new XrInput { Y = true }, new XrInput { Menu = true }, new XrInput { LeftClick = true }, new XrInput { RightClick = true },
            })
            {
                _says.Input = wanted;
                yield return Say();
                Assert.AreEqual(wanted, devices.Read());
            }
            _says.Input = default;
            yield return Say();
            Assert.AreEqual(default(XrInput), devices.Read());
        }

        [UnityTest]
        public IEnumerator AHandIsLostAndFoundAndTheHeadsetTakenOffAndPutOn()
        {
            yield return Say();
            using var devices = new XrDevices(() => _front);
            var (left, right) = (_says.Left, _says.Right);
            (_says.Left, _says.Right) = (null, null);
            yield return Say();
            Assert.IsNull(devices.Left);
            Assert.IsNull(devices.Right);
            Assert.IsTrue(devices.Read().LeftLost);
            (_says.Left, _says.Right) = (left, right);
            yield return Say();
            Assert.IsNotNull(devices.Left);
            Assert.IsNotNull(devices.Right);

            Assert.IsTrue(devices.Worn);
            _says.Worn = false;
            yield return Say();
            Assert.IsFalse(devices.Worn, "taken off, with the focus still there");
            _says.Worn = true;
            yield return Say();
            Assert.IsTrue(devices.Worn);
            _front = false;
            Assert.IsFalse(devices.Worn, "the headset's own menu is open");
        }

        [UnityTest]
        public IEnumerator WithoutAFloorTheEyesAreAtAUsualHeight()
        {
            (_says.Head, _says.Left, _says.Right) = (new Pose(new Vector3(0.1f, 0.02f, 0), Quaternion.identity), null, null); // the heights count from the head at the start
            _says.Hold();
            yield return Say();
            using var devices = new XrDevices(() => _front);
            Assert.IsTrue(devices.FloorKnown);
            devices.Floor(false);
            Assert.IsFalse(devices.FloorKnown);
            var up = Vector3.up * XrDevices.UsualEyesM;
            Same(new Pose(_says.Head.Value.position + up, Quaternion.identity), devices.Head, "head");
            Same(new Pose(_says.Right.Value.Aim.position + up, _says.Right.Value.Aim.rotation), devices.Right?.Aim, "the hands with it");
            Assert.IsFalse(devices.TakeRecentred());
            devices.Floor(true);
            Same(_says.Head.Value, devices.Head, "the headset has found the floor");
            Assert.IsTrue(devices.TakeRecentred(), "the play space has moved: the feet stay");
        }

        [UnityTest]
        public IEnumerator WhatIsHeldWhenASceneBeginsCountsOnlyAfterItWasLetGo()
        {
            _says.Input = new XrInput { Trigger = 1, B = true, LeftStick = (0, 1) };
            yield return Say();
            using var devices = new XrDevices(() => _front);
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(default(XrInput), devices.Read());
                yield return null;
            }
            _says.Input = default;
            yield return Say();
            Assert.AreEqual(default(XrInput), devices.Read());
            _says.Input = new XrInput { Trigger = 1, B = true, LeftStick = (0, 1) };
            yield return Say();
            Assert.AreEqual(_says.Input, devices.Read());
        }

        /// <summary>Controllers that sleep give no ray: the start board says what to do until both are there.</summary>
        [UnityTest]
        public IEnumerator TheStartBoardAsksForSleepingControllers()
        {
            var (left, right) = (_says.Left, _says.Right);
            (_says.Left, _says.Right) = (null, null);
            yield return Say();
            Boot.QueryOverride = "?seed=42";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            yield return Until(() => Boot.Current != null && Boot.Current.Done && Object.FindAnyObjectByType<XrLobby>() != null, "Boot did not finish within 20 s");
            yield return Say();
            var hint = Object.FindAnyObjectByType<StartScreen>().Root.Q<Label>("start-no-hands");
            Assert.AreEqual(HeadsetText.NoHands, hint.text);
            bool Seen() => hint.resolvedStyle.display != DisplayStyle.None && hint.worldBound.height > 0;
            Assert.IsTrue(Seen(), "none is there");
            _says.Left = left;
            yield return Say();
            Assert.IsTrue(Seen(), "only the left one");
            _says.Right = right;
            yield return Say();
            Assert.IsFalse(Seen(), "both");
            _says.Left = null;
            yield return Say();
            Assert.IsTrue(Seen(), "the left one sleeps again");
        }

        /// <summary>From the start screen into the run with the controllers tracked all the time and the trigger still held: both scenes have hands, a ray and a pause.</summary>
        [UnityTest]
        public IEnumerator TheHandsComeAlongIntoTheRun()
        {
            yield return Say();
            Boot.QueryOverride = "?seed=42";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            yield return Until(() => Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return Until(() => Object.FindAnyObjectByType<XrLobby>() is { Room: { Right: { Tracked: true }, Left: { Tracked: true } } }, "no hands on the start screen");

            _says.Input = new XrInput { Trigger = 1 };
            yield return Say();
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            yield return Until(() => GameRunner.Current != null && GameRunner.Current.Rig is XrRig { Screen: { } }, "the run did not start");
            var rig = (XrRig)GameRunner.Current.Rig;
            yield return Say();
            Assert.IsTrue(rig.Room.Tracked, "the head");
            Assert.IsTrue(rig.Room.Left.Tracked, "the left hand");
            Assert.IsTrue(rig.Room.Right.Tracked, "the right hand");
            Assert.IsTrue(rig.Room.Right.Aim.gameObject.activeInHierarchy, "its ray");
            Same(_says.Right.Value.Aim, new Pose(rig.Room.Right.Aim.localPosition, rig.Room.Right.Aim.localRotation), "where it points");
            Assert.IsTrue(GameRunner.Current.Running, "the held trigger opened nothing");

            _says.Input = default;
            _says.Worn = false;
            yield return Say(10);
            Assert.IsFalse(GameRunner.Current.Running, "the headset was taken off: the run waits");
        }
    }
}
