using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using QualityLevel = HvGame.Game.QualityLevel;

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
        private bool _remote;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private Gamepad _gamepad;
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

        [SetUp]
        public void PlayAsDesktop()
        {
            DesktopApp.IsDesktopOverride = true;
            _view = DesktopSettings.Current.View; // the run stores the view a test chooses, and later tests would get it
            _remote = DesktopSettings.Current.RemoteMouse;
            _background = InputSystem.settings.backgroundBehavior;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
#endif
        }

        [TearDown]
        public void Reset()
        {
            DesktopSettings.Current.View = _view;
            DesktopSettings.Current.RemoteMouse = _remote;
            foreach (var device in new InputDevice[] { _keyboard, _mouse, _gamepad }.Where(d => d != null))
            {
                InputSystem.RemoveDevice(device);
            }
            (_keyboard, _mouse, _gamepad) = (null, null, null);
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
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
            Assert.AreEqual($"Version {Application.version}", screen.Root.Q<Label>("start-version").text);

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
            Assert.AreEqual(DesktopPause.ClocksStopped, pause.Q<Label>("pause-clocks-stopped").text);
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
            Assert.AreEqual(DisplayStyle.None, ui.PanelOf(Dialog.Scada).Q("scroll").style.display.value, "the picture fits without scrolling");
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
            Assert.AreEqual("HvGame/Display", ui.Signs.Beacon.GetComponent<Renderer>().sharedMaterial.shader.name, "its colour without light");
            Assert.AreEqual("#56B4E9", $"#{ColorUtility.ToHtmlStringRGB(ui.Signs.MarkPaint.GetColor("_EmissionColor"))}", "the edges around the aimed part");
        }

        /// <summary>
        /// T-508: after a change of the sound device the hum, the buzz, the weather and the siren of an alarm go on, and every sound still has its samples. A game that was silent stays silent.
        /// <c>AudioSettings.Reset</c> starts the sound system again as a change of the device does.
        /// </summary>
        [UnityTest]
        public IEnumerator TheSoundsGoOnAfterAChangeOfTheDevice()
        {
            yield return LoadBoot("?seed=42&weather=heavy_rain");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var sound = runner.GetComponent<AudioDirector>();
            sound.StartAmbient();
            yield return Until(() => sound.WeatherLevels.Any());
            var hum = sound.Ambient.First(a => a.Kind == "transformer").Source;
            Assert.IsTrue(hum.isPlaying);
            float Loudest(AudioClip clip)
            {
                var samples = new float[clip.samples];
                clip.GetData(samples, 0);
                return samples.Max(Mathf.Abs);
            }
            var before = Loudest(hum.clip);
            Assert.Greater(before, 0.01f);
            while (!runner.Game.InEmergency)
            {
                runner.Game.NextCase(); // the alarm
            }
            Assert.IsTrue(sound.SirenOn, "the alarm");
            sound.SetMuted(true);
            AudioSource[] Heard() => runner.GetComponentsInChildren<AudioSource>().Where(s => !s.mute).ToArray();
            Assert.IsEmpty(Heard());

            Assert.IsTrue(AudioSettings.Reset(AudioSettings.GetConfiguration()));
            yield return null;
            yield return null;
            Assert.IsTrue(sound.Ambient.All(a => a.Source.clip != null && a.Source.clip.length > 0), "the clips are there");
            Assert.IsTrue(sound.Ambient.All(a => a.Source.isPlaying), "hum and buzz");
            var at = hum.timeSamples;
            yield return Until(() => hum.timeSamples != at);
            Assert.AreNotEqual(at, hum.timeSamples, "it runs");
            Assert.AreEqual(before, Loudest(hum.clip), 1e-3f, "the hum still has its samples");
            Assert.Greater(Loudest(sound.Clip("warning")), 0.01f);
            Assert.IsNotEmpty(sound.WeatherLevels.ToList());
            Assert.IsTrue(sound.SirenOn, "the alarm goes on");
            var siren = runner.GetComponentsInChildren<AudioSource>().First(s => s.name.Contains("Siren"));
            Assert.Greater(Loudest(siren.clip), 0.01f, "the siren still has its samples");
            Assert.IsEmpty(Heard(), "it was silent and stays so");
            sound.SetMuted(false);
            Assert.IsFalse(siren.mute);
            foreach (var source in runner.GetComponentsInChildren<AudioSource>().Where(s => s.loop && s.volume > 0.001f && !s.name.Contains("Siren")))
            {
                Assert.IsTrue(source.isPlaying, source.name);
            }
        }

        /// <summary>
        /// T-518: at every step of every case the lines of the task panel stay where they are when the player arrives, in every picture, and do not go back after a longer line; a new step's lines have their places
        /// in its first picture. The small window of the tests cuts the middle part, so that it also scrolls.
        /// </summary>
        [UnityTest]
        public IEnumerator NothingInTheTaskPanelMovesOnArrival()
        {
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var ui = Ui(runner);
            var panel = new TaskSidebar();
            ui.Root.Add(panel);
            var pool = runner.Game.Pool;
            var (steps, changed) = (0, 0);
            var unsuitable = pool.Items.First(i => i.Unsafe != null).Id;
            var moved = new List<string>();
            foreach (var kase in pool.Cases.Concat<HvGame.Rules.Case>(pool.Emergencies))
            {
                var station = new HvGame.Rules.StationData { Approach = new HvGame.Rules.FloorPoint(0, 0) };
                var game = new HvGame.Rules.Game(pool, new[] { kase }, new[] { station }, 1, new HvGame.Rules.FloorPoint(0, 0));
                var flow = new UiFlow(game, "", DesktopSettings.Current, listen: false);
                for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                {
                    float[] before = null;
                    var words = "";
                    float[] Places() => new[] { "task-now-card", "task-title", "task-steps", "task-foot" }
                        .SelectMany(name => new[] { panel.Q(name).worldBound.yMin, panel.Q(name).worldBound.yMax }).ToArray();
                    foreach (var away in new[] { 6.0, 6.0, 4.0, 1.0, 0.0, 6.0 })
                    {
                        panel.Show(flow.TaskPanelNow(new HvGame.Rules.FloorPoint(away, 0)), flow);
                        yield return null;
                        var places = Places();
                        Assert.Greater(places[1], places[0] + 20, "laid out");
                        if (before != null && !before.SequenceEqual(places))
                        {
                            moved.Add($"{kase.Id} step {game.StepIndex + 1}, {away} m away: {string.Join(" ", before)} -> {string.Join(" ", places)}");
                        }
                        before = places;
                        var now = string.Join("|", panel.Q("task-help")[0].Query<Label>().ToList().Select(l => l.text));
                        changed += words.Length > 0 && now != words ? 1 : 0;
                        words = now;
                    }
                    game.Equipped.Add(unsuitable); // a longer line may need more room, once
                    panel.Show(flow.TaskPanelNow(new HvGame.Rules.FloorPoint(0, 0)), flow);
                    yield return null;
                    before = Places();
                    game.Equipped.Remove(unsuitable);
                    panel.Show(flow.TaskPanelNow(new HvGame.Rules.FloorPoint(0, 0)), flow);
                    yield return null;
                    if (!before.SequenceEqual(Places()))
                    {
                        moved.Add($"{kase.Id} step {game.StepIndex + 1}, back after an unsuitable item");
                    }
                    steps++;
                }
            }
            Assert.IsEmpty(moved, $"{moved.Count} times: {string.Join("\n", moved.Take(12))}");
            Assert.Greater(steps, 50);
            Assert.Greater(changed, steps, "the line with the keys did change");
        }

        // A batchmode Editor has no focused Game view and no devices: route all input to the game and add them.
        private void AddDevices()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private void Pointer(float x, float y, bool down) =>
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(x, y) }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, down));

        /// <summary>
        /// The mouse for remote desktop from the first frame on: nothing captures the pointer, W walks, the clock runs, and only
        /// dragging turns the view, wherever the pointer jumps to.
        /// </summary>
        [UnityTest]
        public IEnumerator WithTheRemoteMouseTheRunStartsAndThePointerStaysFree()
        {
            AddDevices();
            DesktopSettings.Current.RemoteMouse = true;
            Assert.IsTrue(CursorLock.Free, "before the run is there");
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var player = runner.Player;
            var ui = Ui(runner);
            player.RequestCursorLock(); // as a click on the view
            Assert.IsFalse(CursorLock.Locked);
            var (x, z, clock) = (player.FeetX, player.FeetZ, runner.Game.RouteTime);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            var waited = 0f;
            while (waited < 1f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog);
            Assert.IsTrue(player.Active);
            Assert.Greater(new Vector2(player.FeetX - x, player.FeetZ - z).magnitude, 0.5f, "W walks");
            Assert.Less(runner.Game.RouteTime, clock, "the clock runs");

            var (middleX, middleY) = (Screen.width / 2f, Screen.height / 2f);
            Pointer(middleX, middleY, false);
            yield return Frames(2);
            var yaw = player.Yaw;
            Pointer(middleX + 60, middleY, false);
            yield return Frames(2);
            Assert.AreEqual(yaw, player.Yaw, 1e-5f, "a pointer that jumps turns nothing");
            Pointer(middleX, middleY, true);
            yield return Frames(2);
            Assert.AreEqual(yaw, player.Yaw, 1e-5f, "nor does the press");
            Pointer(middleX + 20, middleY, true);
            yield return Frames(2);
            Assert.AreEqual(20 * PlayerMotion.MouseRadiansPerPixel, Mathf.Abs(player.Yaw - yaw), 1e-4f, "dragging does");
            yaw = player.Yaw;
            Pointer(middleX + 20, middleY, false); // let go, and pressed elsewhere, within one frame
            Pointer(middleX - 60, middleY, true);
            yield return Frames(2);
            Assert.AreEqual(yaw, player.Yaw, 1e-5f, "a new press starts from its own place");
            Pointer(middleX - 60, middleY, false);
            yield return Frames(2);
        }

        /// <summary>Keys and clocks never stand still without a dialog that says so; the option can change on that screen.</summary>
        [UnityTest]
        public IEnumerator WhenPlayStopsByItselfThePauseScreenOpens()
        {
            DesktopSettings.Current.RemoteMouse = false;
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var ui = Ui(runner);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog);
            runner.Player.Active = false; // as when the system takes the pointer lock away
            yield return Frames(2);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog);
            DesktopSettings.Current.RemoteMouse = true;
            Assert.IsTrue(CursorLock.Free, "at once");
            DesktopSettings.Current.RemoteMouse = false;
            Assert.IsFalse(CursorLock.Free);
            runner.Player.ClearActive();
            ui.Key(UiKey.Pause);
            yield return Frames(3);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog, "Resume goes on");
            Assert.IsTrue(runner.Running);
        }

        /// <summary>T-420: the options reach the renderer, at once, and nothing of it stays.</summary>
        [UnityTest]
        public IEnumerator QualityAndResolutionReachTheRenderer()
        {
            var level = QualitySettings.names[QualitySettings.GetQualityLevel()];
            var settings = DesktopSettings.Current;
            var (quality, resolution) = (settings.Quality, settings.Resolution);
            var display = DesktopDisplay.Create(false);
            try
            {
                yield return LoadBoot("?seed=42");
                foreach (var (chosen, name) in new[] { (QualityLevel.Low, "Desktop low"), (QualityLevel.High, "Desktop high"), (QualityLevel.Medium, "Desktop medium") })
                {
                    (settings.Quality, settings.Resolution) = (chosen, PictureResolution.P80);
                    DesktopSettings.Apply(OptionsBox.Graphics);
                    Assert.AreEqual(name, QualitySettings.names[QualitySettings.GetQualityLevel()]);
                    Assert.AreSame(SceneQuality.Of(chosen), SceneQuality.Current);
                    Assert.AreEqual(0.8, display.Scale, 1e-6);
                    var pipeline = QualitySettings.renderPipeline;
                    Assert.IsNotNull(pipeline);
                    Assert.AreEqual(0.8f, (float)pipeline.GetType().GetProperty("renderScale")!.GetValue(pipeline), 1e-4f);
                }
                yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
                yield return Frames(30); // the materials are drawn once, without an error
                settings.Resolution = PictureResolution.Automatic;
                DesktopSettings.Apply(OptionsBox.Graphics);
                yield return Frames(3);
                Assert.That(display.Scale, Is.InRange(0.3, 1.0));
            }
            finally
            {
                (settings.Quality, settings.Resolution) = (quality, resolution);
                Object.DestroyImmediate(display.gameObject);
                SceneQuality.Use(HvGame.Game.GraphicsQuality.Default);
            }
            Assert.AreEqual(level, QualitySettings.names[QualitySettings.GetQualityLevel()]);
            Assert.IsNull(GraphicsChoice.Target);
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
            Assert.AreEqual("?seed=35&order=guided", start.ReloadQuery);
        }

        [UnityTest]
        public IEnumerator TheWeatherIsChosenAndNamedOnTheStartScreen()
        {
            yield return LoadBoot("?seed=7&weather=snow&order=free");
            var start = Object.FindAnyObjectByType<StartScreen>().Root.Q<DesktopStart>();
            var result = Object.FindAnyObjectByType<Boot>().Result;
            Assert.AreEqual("Weather: Snow", start.Q<Label>("start-weather-name").text);
            var list = start.Q<DropList>("weather");
            Assert.AreEqual("Weather: Snow", list.Shown);
            Submit(list);
            Assert.IsTrue(list.IsOpen);
            Assert.AreEqual(1 + result.Pool.Weather.Count, start.Q("weather-list").Query<OptionsBox.Option>().ToList().Count, "random and the pool's kinds");
            Assert.IsTrue(start.Q<OptionsBox.Option>("weather-snow").On);
            yield return null;
            yield return null;
            var (window, box) = (start.worldBound, start.Q("weather-list").worldBound);
            Assert.That((box.yMin >= window.yMin, box.yMax <= window.yMax, box.xMin >= window.xMin, box.xMax <= window.xMax), Is.EqualTo((true, true, true, true)));
            Assert.IsTrue(DropList.TakesEscape());
            Assert.IsFalse(list.IsOpen);
            yield return null;
            Assert.IsFalse(DropList.TakesEscape(), "nothing is open");
            var mood = start.Q<DropList>("mood");
            var before = DesktopSettings.Current.Mood;
            Submit(mood);
            Submit(start.Q("mood-grumpy"));
            Assert.AreEqual("Worker's mood: grumpy", mood.Shown);
            Assert.AreEqual("grumpy", DesktopSettings.Current.Mood);
            Assert.IsNull(start.ReloadQuery, "the mood changes nothing of the run");
            DesktopSettings.ChooseMood(before);
            Submit(list);
            Assert.IsTrue(start.Q<OptionsBox.Option>("order-free").On);
            Submit(start.Q("weather-heavy_rain"));
            Assert.AreEqual("?seed=7&weather=heavy_rain&order=free", start.ReloadQuery);
        }

        /// <summary>T-477: the panels' own letters, not the computer's, which had no ticks and warning signs.</summary>
        [UnityTest]
        public IEnumerator ThePanelsHaveTheirOwnLetters()
        {
            yield return LoadBoot("?seed=7&weather=snow&order=free");
            var start = Object.FindAnyObjectByType<StartScreen>().Root.Q<DesktopStart>();
            yield return null;
            foreach (var (part, file) in new (VisualElement, string)[]
                     {
                         (start.Q<Label>("start-weather-name"), "HvTrainerSans-Bold"), (start.Q("mood").Q<Label>(), "HvTrainerSans-Regular"),
                         (start.StartButton, "HvTrainerSans-OnDarkBold"), (start.Q<Button>("desktop-quit-button"), "HvTrainerSans-Bold"),
                     })
            {
                var font = part.resolvedStyle.unityFontDefinition.font;
                Assert.IsNotNull(font, file);
                Assert.AreEqual(file, font.name);
                Assert.IsTrue("\u2713\u2717\u26A0\u26D4\u2139\u23F1".All(font.HasCharacter), file);
            }
        }

        /// <summary>T-477: no text in view of the panels takes a font of the computer.</summary>
        [UnityTest]
        public IEnumerator EveryTextInPlayHasTheGamesLetters()
        {
            yield return LoadBoot("?seed=42&weather=heavy_rain");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var ui = Ui(GameRunner.Current);
            yield return null;
            yield return null;
            Check(ui.Root, "in play");
            foreach (var key in new[] { UiKey.Inventory, UiKey.Pause })
            {
                ui.Key(key);
                yield return null;
                yield return null;
                Assert.AreNotEqual(Dialog.None, ui.Flow.Dialog, $"{key}");
                Check(ui.Root, $"{key}");
                ui.Key(key);
                yield return null;
            }

            void Check(VisualElement root, string where)
            {
                var texts = root.Query<TextElement>().ToList().Where(t => !string.IsNullOrEmpty(t.text) && Seen(t)).ToList();
                Assert.Greater(texts.Count, 5, where);
                foreach (var text in texts)
                {
                    var font = text.resolvedStyle.unityFontDefinition.font;
                    Assert.IsTrue(font != null && font.name.StartsWith("HvTrainerSans-"), $"{where}: \"{text.text}\" has {(font != null ? font.name : "no font")}");
                }
            }

            static bool Seen(VisualElement element)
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
        }

        /// <summary>The kiosk's screen is a panel of its own; without a graphics card it is not built, so its diagram is hung into the game's panel here.</summary>
        [UnityTest]
        public IEnumerator TheKiosksScreenHasTheGamesLetters()
        {
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var diagram = new ScadaDiagram(); // it draws nothing without a size of its own
            diagram.style.position = Position.Absolute;
            (diagram.style.width, diagram.style.height) = (1024, 640);
            Ui(runner).Root.Add(diagram);
            yield return null;
            diagram.Show(HvGame.Rules.Scada.Model(runner.Game), true, false);
            yield return null;
            yield return null;
            Assert.Greater(diagram.Drawn, 0, "the diagram has no size");
            var texts = diagram.Query<TextElement>().ToList().Where(t => !string.IsNullOrEmpty(t.text)).ToList();
            Assert.Greater(texts.Count, 5);
            foreach (var text in texts)
            {
                var font = text.resolvedStyle.unityFontDefinition.font;
                Assert.IsTrue(font != null && font.name.StartsWith("HvTrainerSans-OnDark"), $"\"{text.text}\"");
            }
            diagram.RemoveFromHierarchy();
        }

        [UnityTest]
        public IEnumerator InFreeChoiceTheYellowLineNeedsGuideMe()
        {
            yield return LoadBoot("?seed=7&weather=snow&order=free");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            Assert.AreEqual("snow", runner.Game.Weather.Id);
            Assert.IsFalse(runner.Game.Started);
            var ui = Ui(runner);
            ui.Flow.SetGuide(false);
            yield return null;
            yield return null;
            Assert.IsFalse(runner.Scene.RouteLine.activeSelf);
            ui.Flow.SetGuide(true);
            yield return null;
            yield return null;
            Assert.IsTrue(runner.Scene.RouteLine.activeSelf);
            ui.Flow.SetGuide(false);
        }

        /// <summary>T-471: rain, wet steps while the worker walks, and silence in a pause. What it sounds like is tested without Unity (SoundTests).</summary>
        [UnityTest]
        public IEnumerator RainAndWetStepsAreHeardAndAPauseIsSilent()
        {
            AddDevices();
            DesktopSettings.Current.RemoteMouse = true; // no pointer lock in batch mode
            yield return LoadBoot("?seed=42&weather=heavy_rain");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var ui = Ui(runner);
            var sound = runner.GetComponent<AudioDirector>();
            runner.View.SetView(ViewMode.Third);
            Assert.IsNotNull(runner.Worker.Ankles, "the drawn feet are known");
            yield return Until(() => sound.WeatherLevels.Any(l => l.Name == WeatherSounds.Rain && l.Volume > 0.05f));
            Assert.IsTrue(sound.WeatherLevels.Any(l => l.Name == WeatherSounds.Rain && l.Volume > 0.05f), "it rains");
            Assert.IsEmpty(sound.Stepped, "nobody has walked");

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            yield return Until(() => sound.Stepped.Count >= 2);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            Assert.GreaterOrEqual(sound.Stepped.Count, 2, "the feet are heard");
            CollectionAssert.AreEqual(new[] { StepSounds.Wet }, sound.Stepped.Distinct());

            ui.Key(UiKey.Pause);
            yield return Until(() => !sound.WeatherLevels.Any());
            Assert.IsFalse(sound.WeatherLevels.Any(), "a pause is silent");
            ui.Key(UiKey.Pause);
            yield return Until(() => sound.WeatherLevels.Any());
            Assert.IsTrue(sound.WeatherLevels.Any(), "and the rain comes back");
        }

        private IEnumerator Press(GamepadButton button)
        {
            InputSystem.QueueStateEvent(_gamepad, new GamepadState(button));
            yield return Frames(2);
            InputSystem.QueueStateEvent(_gamepad, new GamepadState());
            for (var waited = 0f; waited <= 2 * ToolInput.WheelCooldownSeconds; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
        }

        /// <summary>The buttons that once did something else than in the Godot game (T-498); tests/test_unity_gamepad.py compares the whole table.</summary>
        [UnityTest]
        public IEnumerator TheGamepadChangesToolsViewAndTaskPanel()
        {
            AddDevices();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            DesktopSettings.Current.RemoteMouse = true; // no pointer lock in batch mode
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var (ui, game) = (Ui(runner), runner.Game);
            foreach (var tool in new[] { "hv_detector", "lv_tester", "thermal_camera" })
            {
                game.Equipped.Add(tool);
            }
            yield return Press(GamepadButton.RightShoulder);
            var first = game.Held;
            yield return Press(GamepadButton.RightShoulder);
            Assert.AreNotEqual(first, game.Held, "the next tool");
            yield return Press(GamepadButton.LeftShoulder);
            Assert.AreEqual(first, game.Held, "and back");
            var sound = DesktopSettings.Current.Sound;
            var view = runner.View.View;
            yield return Press(GamepadButton.RightStick);
            Assert.AreEqual(view, runner.View.View, "nothing");
            yield return Press(GamepadButton.Select);
            Assert.AreNotEqual(view, runner.View.View, "the view");
            var on = ui.Flow.TaskPanelOn;
            yield return Press(GamepadButton.DpadUp);
            Assert.AreEqual(!on, ui.Flow.TaskPanelOn, "the task panel");
            yield return Press(GamepadButton.Start);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog);
            yield return Press(GamepadButton.DpadUp);
            Assert.AreEqual(!on, ui.Flow.TaskPanelOn, "in a dialog it chooses a button");
            ui.Flow.ToggleTaskPanel(); // the choice is stored
            Assert.AreEqual(sound, DesktopSettings.Current.Sound);
        }

        private static IEnumerator Until(System.Func<bool> there)
        {
            for (var waited = 0f; !there() && waited < 5f; waited += Time.deltaTime)
            {
                yield return null;
            }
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
