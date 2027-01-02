using System;
using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Tests
{
    /// <summary>
    /// A run in a headset (T-550) without one: <see cref="StandIn"/> gives the poses of the head and the hands and the controllers' buttons, and everything behind them is
    /// the headset app's own code.
    /// </summary>
    public abstract class XrPlay
    {
        /// <summary>What the test holds and wears.</summary>
        protected StandIn Devices { get; private set; }

        protected XrRig Rig { get; private set; }

        private protected DesktopUi Ui { get; private set; }

        protected static GameRunner Runner => GameRunner.Current;

        protected static RulesGame TheRules => Runner.Game;

        protected static FirstPersonPlayer Player => Runner.Player;

        private (bool Flash, bool Vibration) _stored;

        [SetUp]
        public void PlayInAHeadset()
        {
            Devices = new StandIn();
            Devices.Hold();
            XrRoom.StandInDevices = () => Devices;
            Headset.Override = true;
            DesktopSettings.Forget();
            _stored = (DesktopSettings.Current.ReduceFlash, DesktopSettings.Comfort.Vibration);
        }

        [TearDown]
        public void Reset()
        {
            (DesktopSettings.Current.ReduceFlash, DesktopSettings.Comfort.Vibration) = _stored;
            Time.captureDeltaTime = 0;
            Time.timeScale = 1;
            Headset.Override = null;
            XrRoom.StandInDevices = null;
            DesktopSettings.Forget();
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        protected static IEnumerator Until(Func<bool> done, string what, float seconds = 20f)
        {
            for (var begun = Time.realtimeSinceStartup; !done() && Time.realtimeSinceStartup - begun < seconds;)
            {
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        protected static IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++)
            {
                yield return null;
            }
        }

        protected static IEnumerator LoadBoot(string weather = "normal")
        {
            Boot.QueryOverride = $"?seed=42&weather={weather}";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            yield return Until(() => Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            Assert.AreEqual(BootStatus.Ready, Boot.Current.Result.Status, Boot.Current.Result.Message);
            yield return Frames(3);
        }

        // Starts the run and waits until the first pose is over the feet and the panels are on their boards.
        protected IEnumerator Play(string weather = "normal")
        {
            yield return LoadBoot(weather);
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            yield return Until(() => Runner != null && Runner.Rig is XrRig { Screen: not null }, "the run did not start in the headset");
            yield return Until(() => Runner.Running, "the run does not begin");
            yield return Frames(HeadTrack.SettleFrames + 2);
            Rig = (XrRig)Runner.Rig;
            yield return Until(() => Rig.Opened && Rig.Shade.Cover.Dark < 0.001, "the first black of the scene is over"); // as long as threads paint the sky, 3 s at most
            Ui = Runner.Panels.Panels.OfType<DesktopUi>().Single();
        }

        /// <summary>Holds the buttons for three frames. A click comes at the end of a frame, and the one after it still counts as open.</summary>
        protected IEnumerator Push(XrInput input)
        {
            Devices.Input = input;
            yield return Frames(3);
            Devices.Input = default;
            yield return Frames(6);
        }

        /// <summary>The time in which a new board takes no pull.</summary>
        protected static WaitForSeconds Quiet() => new WaitForSeconds((float)XrControls.QuietSeconds + 0.2f);

        protected static Vector2 Feet() => new Vector2(Player.FeetX, Player.FeetZ);

        protected Vector2 UnderTheHead() => new Vector2(Rig.Eye.transform.position.x, -Rig.Eye.transform.position.z);

        // From the scene into the play space, where the devices' poses are.
        protected Vector3 InSpace(Vector3 at) => Rig.Room.transform.InverseTransformPoint(at);

        /// <summary>The right hand points at the middle of <paramref name="element"/> on a board.</summary>
        private protected void PointAt(XrBoard board, XrPart part, VisualElement element)
        {
            Assert.IsNotNull(element);
            if (float.IsNaN(element.worldBound.width) || element.worldBound.width < 1)
            {
                Assert.Ignore("without a graphics card the panels have no size");
            }
            var area = XrPicture.AreaOf(part);
            Assert.IsTrue(area.Contains(element.worldBound.center), $"{element.name} is on the board: {element.worldBound}");
            Devices.Hold(InSpace(board.At(element.worldBound.center - area.position)));
        }
    }
}
