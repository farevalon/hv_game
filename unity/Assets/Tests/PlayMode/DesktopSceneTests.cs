using System.Collections;
using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// The desktop player's screens (T-411, T-412), with <see cref="DesktopApp.IsDesktopOverride"/>: the default run is
    /// drawn, the start screen has Quit, and the run starts on the scene data (T-416) with every station, can be walked, paused and
    /// quit.
    /// </summary>
    public class DesktopSceneTests
    {
        private ViewMode _view;

        [SetUp]
        public void PlayAsDesktop()
        {
            DesktopApp.IsDesktopOverride = true;
            _view = DesktopSettings.Current.View; // the run stores the view a test chooses, and later tests would get it
        }

        [TearDown]
        public void Reset()
        {
            DesktopSettings.Current.View = _view;
            DesktopApp.IsDesktopOverride = null;
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator LoadBoot(string query)
        {
            Boot.QueryOverride = query;
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ADrawnRunStartsWithEveryStationAndQuits()
        {
            yield return LoadBoot("?seed=42");
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.AreEqual(5, result.Cases.Count, "drawn, not the slice");
            Assert.IsEmpty(result.Unbuilt);
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsTrue(screen.StartEnabled);
            Assert.IsTrue(screen.QuitShown);
            Assert.AreEqual("", screen.UnbuiltText);

            Assert.AreEqual(DisplayStyle.None, screen.Root.Q("start-screen").resolvedStyle.display, "version 2's screen is covered");
            Assert.IsTrue(screen.Root.Q<Button>("desktop-start-button").enabledSelf);
            Assert.IsNull(screen.Root.Q("start-unbuilt"), "every station is built");

            yield return StartRun(screen);
            var runner = GameRunner.Current;
            Assert.IsNotNull(runner.Scene);
            Assert.IsNull(runner.Site, "nothing of version 2's greybox");
            Assert.IsEmpty(runner.Stations);
            Assert.AreEqual(6, runner.Plan.Scene.Stations.Count);

            // The rules see the pool's axes, the scene is Unity's: ahead goes to the first station, and z is turned round.
            var player = runner.Player;
            var approach = runner.Game.Stations[0].Approach;
            float Away() => new Vector2((float)approach.X - player.FeetX, (float)approach.Z - player.FeetZ).magnitude;
            Assert.AreEqual(runner.Plan.Spawn.X, player.FeetX, 1e-4f);
            Assert.AreEqual(runner.Plan.Spawn.Z, player.FeetZ, 1e-4f);
            Assert.AreEqual(-player.FeetZ, player.transform.position.z, 1e-4f);
            var before = Away();
            for (var i = 0; i < 20; i++)
            {
                player.Step(Vector2.up, false, 0.05f);
            }
            Assert.Less(Away(), before - 0.5f, "forward is toward the station");
            yield return null;
            Assert.IsFalse(runner.Game.Dying);

            // On a ladder: the feet at its stand and up, looking but not walking, and down again (rules' event climb).
            var stand = (X: player.FeetX, Z: player.FeetZ);
            player.Climb(stand.X, stand.Z, 1.5f);
            player.Step(Vector2.up, false, 0.05f);
            Assert.AreEqual(stand.X, player.FeetX, 1e-4f);
            Assert.AreEqual(stand.Z, player.FeetZ, 1e-4f);
            yield return null;
            Assert.AreEqual(1.5f + PlayerMotion.EyeHeight, EyeInFirstPerson(runner), 0.01f);
            player.Climb(stand.X, stand.Z, 0f);
            Assert.IsFalse(player.Climbing);

            var ui = Ui(runner);
            ui.Key(UiKey.Pause);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog);
            yield return null;
            var effects = Object.FindAnyObjectByType<SceneEffects>();
            Assert.IsNotNull(effects);
            Assert.Greater(effects.Seconds, 0, "they run in play");
            var held = effects.Seconds;
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(held, effects.Seconds, "a pause holds fire and smoke");
            yield return null;
            var pause = ui.PanelOf(Dialog.Pause);
            Assert.AreEqual(HowToPlay.DesktopControls.Count, pause.Q("controls").Query<VisualElement>(className: "dt-control").ToList().Count);
            Assert.IsNotNull(pause.Q("zone-legend"));
            Assert.IsNotNull(pause.Q("pause-route"));
            ui.Flow.AskPause(PauseConfirm.Quit);
            yield return null;
            Assert.IsNotNull(pause.Q<Button>("pause-confirm-yes"));
            ui.Key(UiKey.Pause);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog, "Esc answers the question first");
            Assert.AreEqual(PauseConfirm.None, ui.Flow.PauseConfirm);
            LogAssert.Expect(LogType.Log, DesktopApp.QuitLine);
            ui.Flow.Quit(); // the Editor ignores Application.Quit
            Assert.IsNull(ui.ReloadQuery, "Quit loads no scene");
        }

        [UnityTest]
        public IEnumerator AKeyThatClosesADialogNeverActsInTheWorld()
        {
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var ui = Ui(runner);
            Assert.IsFalse(runner.Panels.AnyOpen);
            ui.Flow.ToggleScada();
            yield return null;
            Assert.IsTrue(ui.Open);
            Assert.IsNotNull(ui.PanelOf(Dialog.Scada).Q("scada-diagram"));
            CollectionAssert.AreEqual(new[] { "Interact" }, ui.PlayerActionsWhileOpen);
            yield return null;
            ui.Key(UiKey.Interact);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog);
            Assert.IsTrue(ui.Open, "play goes on in the next frame only");
            ui.Key(UiKey.Pause);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog, "one key press does one thing");
            yield return null;
            yield return null;
            Assert.IsFalse(ui.Open);
        }

        [UnityTest]
        public IEnumerator TheTaskPanelTheStatusAndTheGuideFollowTheRun()
        {
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var ui = Ui(GameRunner.Current);
            ui.Flow.SetGuide(true);
            var on = ui.Flow.TaskPanelOn;
            ui.Key(UiKey.TaskPanel);
            yield return null;
            Assert.AreEqual(!on, ui.Flow.TaskPanelOn);
            Assert.AreEqual(on ? DisplayStyle.None : DisplayStyle.Flex, ui.Tasks.resolvedStyle.display);
            ui.Key(UiKey.TaskPanel);
            yield return null;
            Assert.IsNotEmpty(ui.Message.Text);
            Assert.AreEqual(6, ui.Signs.Spots.Count);
            Assert.IsTrue(ui.Signs.Beacon.activeSelf, "the disc at station 1");
            Assert.IsFalse(ui.Signs.Cone.activeSelf, "the target only at the station");
            Assert.IsNull(ui.Signs.Beacon.GetComponent<Collider>());
        }

        /// <summary>C06's picture appears with its step, the kiosk shows the diagram, and nothing of it is in the way.</summary>
        [UnityTest]
        public IEnumerator ThePanelsPicturesAreInTheScene()
        {
            var seed = SeedWith("C06");
            yield return LoadBoot($"?seed={seed}&release=");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var ui = Ui(runner);
            var world = (SceneWorld)ui.World;
            Assert.IsNotNull(world.ScadaScreen);
            if (KioskScreen.Draws(SystemInfo.graphicsDeviceType))
            {
                Assert.AreSame(ui.Kiosk.Texture, world.ScadaScreen.sharedMaterial.GetTexture("_EmissionMap"));
                Assert.Greater(ui.Kiosk.Diagram.Drawn, 0);
            }
            else // -nographics: Unity would repaint the picture all the same and throw in every frame, which fails this test
            {
                Assert.IsNull(ui.Kiosk.Texture);
                Assert.IsFalse(world.ScadaScreen.enabled, "no picture, no renderer without a material");
            }
            Assert.IsEmpty(world.ScadaScreen.transform.root.GetComponentsInChildren<Collider>().Where(c => c.name.EndsWith("picture")));
            Assert.IsFalse(world.LampLight.activeSelf, "no alarm yet");
            Assert.IsFalse(world.Thermogram.activeSelf, "the window is closed");
            var index = runner.Game.Cases.ToList().FindIndex(c => c.Id == "C06");
            runner.Plan.Scene.ApplyEffect(index, "ir_window");
            yield return null;
            yield return null;
            Assert.IsTrue(world.Thermogram.activeSelf);
            // The numbers stand over the stations in Unity's axes: z is turned round.
            var approach = runner.Game.Stations[0].Approach;
            Assert.Less(Vector2.Distance(new Vector2(ui.Signs.Spots[0].x, ui.Signs.Spots[0].z), new Vector2((float)approach.X, -(float)approach.Z)), 4f);
        }

        private static int SeedWith(string id)
        {
            var pool = HvGame.Rules.PoolLoader.Load(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.streamingAssetsPath, Boot.CasesFile)));
            return Enumerable.Range(1, 200).First(s => HvGame.Rules.Selection.SelectRun(pool, s, null).Item1.Any(c => c.Id == id));
        }

        [UnityTest]
        public IEnumerator ATypedSeedAndAReleaseStartBootAgain()
        {
            yield return LoadBoot("?seed=42");
            var start = Object.FindAnyObjectByType<StartScreen>().Root.Q<DesktopStart>();
            start.Seed.value = "forty-two";
            Submit(start.Q<Button>("start-seed-play"));
            Assert.AreEqual(StartModel.SeedError, start.Problem);
            Assert.IsNull(start.ReloadQuery);
            start.Seed.value = "35";
            Submit(start.Q<Button>("start-seed-play"));
            Assert.AreEqual("?seed=35", start.ReloadQuery);
        }

        private static void Submit(VisualElement button)
        {
            using (var press = NavigationSubmitEvent.GetPooled())
            {
                press.target = button;
                button.SendEvent(press);
            }
        }

        private static DesktopUi Ui(GameRunner runner) => runner.Panels.Panels.OfType<DesktopUi>().FirstOrDefault();

        private static IEnumerator StartRun(StartScreen screen)
        {
            screen.PressStart();
            var waited = 0f;
            while ((GameRunner.Current == null || Ui(GameRunner.Current)?.Flow == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene did not start");
            Assert.IsNotNull(Ui(GameRunner.Current), "the desktop panels are registered");
            yield return null;
            yield return null;
        }

        private static float EyeInFirstPerson(GameRunner runner)
        {
            runner.View.SetView(ViewMode.First);
            runner.View.Place();
            return runner.Player.Eye.transform.position.y;
        }

        [UnityTest]
        public IEnumerator TheWebScreensHaveNoQuit()
        {
            DesktopApp.IsDesktopOverride = null;
            yield return LoadBoot("?seed=7");
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsFalse(screen.QuitShown);
            Assert.AreEqual("", screen.UnbuiltText);
        }
    }
}
