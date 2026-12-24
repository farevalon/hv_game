using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-192 in the Game scene: aimed at the kiosk's SCADA screen, E (the aim panel's Interact call) opens the
    /// full-screen SCADA view, which stops play and shows the model's rows and alarms; Esc on a virtual keyboard (the UI
    /// map's Cancel) closes it without opening the pause screen, and E opens and closes it again. During E04 the view
    /// lists the emergency's alarm. Batchmode has no pointer lock: the test sets <see cref="FirstPersonPlayer.Active"/>.
    /// </summary>
    public class ScadaSceneTests
    {
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

        [SetUp]
        public void AddKeyboard()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void ResetOverrides()
        {
            if (_keyboard != null)
            {
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartSlice()
        {
            Boot.QueryOverride = "?seed=7";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            waited = 0f;
            while ((GameRunner.Current == null || Panel<ScadaPanel>(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            Assert.IsNotNull(Panel<ScadaPanel>(GameRunner.Current), "the SCADA panel is registered and attached");
        }

        private static T Panel<T>(GameRunner runner) where T : class, IGamePanel =>
            runner.Panels.Panels.OfType<T>().FirstOrDefault();

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        /// <summary>Stands 0.9 m in front of the kiosk's SCADA screen (on the approach's side) and aims at its centre.</summary>
        private static void AimAtScreen(GameRunner runner, AimPanel aim)
        {
            var game = runner.Game;
            var kiosk = runner.Stations[game.EmergencyIndex];
            var screen = kiosk.Objects.First(o => o.Part.Kind == StationPartKind.Screen).Object;
            var centre = screen.GetComponent<Collider>().bounds.center;
            var approach = game.Stations[game.EmergencyIndex].Approach;
            var normal = screen.transform.forward;
            normal.y = 0f;
            normal.Normalize();
            var toApproach = new Vector3((float)approach.X - centre.x, 0f, (float)approach.Z - centre.z);
            if (Vector3.Dot(normal, toApproach) < 0f)
            {
                normal = -normal;
            }
            var feet = centre + normal * 0.9f;
            var player = runner.Player;
            player.Teleport(feet.x, feet.z, PlayerMotion.YawTowards(centre.x - feet.x, centre.z - feet.z));
            runner.View?.SetView(ViewMode.First); // the eye at the feet, not 3 m behind them (T-265)
            var eye = player.Eye.transform.position;
            aim.RayOverride = new Ray(eye, centre - eye);
            aim.Refresh();
        }

        [UnityTest]
        public IEnumerator EAtTheKioskScreenOpensScadaAndEscClosesIt()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var aim = Panel<AimPanel>(runner);
            var scada = Panel<ScadaPanel>(runner);
            var pause = runner.Panels.Panels.FirstOrDefault(p => p.GetType().Name == "PausePanel");
            runner.Player.Active = true;
            yield return null;

            AimAtScreen(runner, aim);
            Assert.AreEqual(AimKind.Screen, aim.Aimed?.Kind, $"aimed: {aim.Aimed}");
            Assert.AreEqual(Aiming.ScreenPrompt, aim.Prompt);
            Assert.IsNull(aim.PressInteract(), "E on the screen is no rules action");
            Assert.IsTrue(scada.Open, "E opened the SCADA view");
            Assert.AreEqual(DisplayStyle.Flex, scada.Root.style.display.value);
            Assert.IsTrue(runner.Panels.AnyOpen);
            Assert.IsFalse(runner.Running, "the clocks pause while it is open");
            var model = Scada.Model(game);
            CollectionAssert.AreEqual(ScadaView.Of(model).Rows.Select(r => r.Text).ToList(), scada.Screen.RowTexts.ToList());
            Assert.AreEqual(model.Devices.Count, scada.Screen.RowTexts.Count, "one row per device");
            var clock = game.RouteTime;
            yield return null;
            yield return null;
            Assert.AreEqual(clock, game.RouteTime, "the route clock stands still");

            yield return Press(Key.Escape);
            yield return null;
            Assert.IsFalse(scada.Open, "Esc closed it");
            Assert.AreEqual(DisplayStyle.None, scada.Root.style.display.value);
            Assert.IsTrue(pause == null || !pause.Open, "the same Esc does not open the pause screen");
            Assert.IsFalse(runner.Panels.AnyOpen);

            // E opens it again and E closes it (the Interact action, on the virtual keyboard).
            AimAtScreen(runner, aim);
            aim.PressInteract();
            Assert.IsTrue(scada.Open);
            yield return null;
            yield return Press(Key.E);
            yield return null;
            Assert.IsFalse(scada.Open, "E closed it");
            aim.RayOverride = null;
        }

        [UnityTest]
        public IEnumerator DuringE04TheViewListsItsAlarm()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var scada = Panel<ScadaPanel>(runner);
            runner.Player.Active = true;
            yield return null;
            game.NextCase(); // C01 skipped: the summary panel's call (T-96)
            Assert.AreEqual(game.EmergencyIndex, game.CaseIndex);
            yield return null;
            Assert.IsTrue(scada.Show(), "opens during the emergency");
            yield return null;
            var alarm = ((Emergency)game.Kase).Alarm;
            CollectionAssert.Contains(scada.Screen.AlarmTexts.ToList(), alarm, "E04's alarm is listed");
            StringAssert.StartsWith("EMERGENCY · ", scada.Screen.StatusText);
            scada.Close();
            Assert.IsFalse(scada.Open);
        }
    }
}
