#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace HvGame.Game
{
    /// <summary>
    /// The scripted play-through of the desktop player (T-419): <c>--playthrough=&lt;folder&gt;</c> plays the run of <c>--seed=</c> and
    /// <c>--release=</c> to its report as <see cref="PlaythroughBot"/> decides, saves pictures into the folder (not with <c>-nographics</c>)
    /// and quits with 0 after a passed and complete run, else with 1 and a line <c>[Play] FAILED</c>. <c>scripts/unity.py playthrough</c> checks
    /// the log. The input goes the player's way: events of a keyboard and a mouse of its own reach the actions asset and the panels, and the
    /// game's own aim ray must find each target. Every frame is 1/60 s of game time however long it takes, so a slow computer plays the
    /// same run. It is silent, never takes the pointer and stores no setting.
    /// </summary>
    [DefaultExecutionOrder(-200)] // before the game's own scripts: they see in this frame what the bot has done
    public sealed partial class DesktopPlaythrough : MonoBehaviour
    {
        /// <summary>The console line of a run played through.</summary>
        public const string PassedLine = "[Play] passed";

        /// <summary>Start of the console line of a failure.</summary>
        public const string FailedPrefix = "[Play] FAILED: ";

        /// <summary>Size of every picture, pixels: version 3's, so that the two can be laid side by side.</summary>
        public const int Width = 1280, Height = 720;

        /// <summary>The whole run at most, seconds of real time.</summary>
        public const float LimitSeconds = 240f;

        /// <summary>The same with a window, which GitHub draws on the processor: 4 frames a second at 1920 x 1080 (T-557).</summary>
        public const float WindowLimitSeconds = 900f;

        private const float FramesPerSecond = 60f;

        private string _folder = "";
        private TaskCompletionSource<bool> _frame = new TaskCompletionSource<bool>();
        private bool _done;
        private Driver? _driver;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var folder = DesktopApp.IsDesktop ? ScriptedRun.ValueOf(Environment.GetCommandLineArgs(), ScriptedRun.PlaythroughOption) : null;
            if (folder == null)
            {
                return;
            }
            var go = new GameObject("DesktopPlaythrough");
            DontDestroyOnLoad(go);
            go.AddComponent<DesktopPlaythrough>()._folder = Path.GetFullPath(folder.Length > 0 ? folder : "playthrough");
        }

        private void Start()
        {
            CursorLock.Scripted = true;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // there may be no window at all
            Time.captureDeltaTime = 1 / FramesPerSecond;
            AudioListener.volume = 0;
            _ = Run();
        }

        private async Task Run()
        {
            var driver = HeadsetRun.Devices is { } headset ? new HeadsetDriver(this, headset) : new Driver(this);
            _driver = driver;
            try
            {
                Debug.Log(CameraPicture.CanDraw ? $"[Play] pictures: {_folder}" : "[Play] no pictures (no graphics card)");
                await driver.OpenListsAtStart();
                var report = await new PlaythroughBot().Play(driver);
                Debug.Log($"[Play] click fallbacks: {driver.ClickFallbacks}");
                if (!PlaythroughBot.IsComplete(report, driver.Flow!.Game.Cases.Count))
                {
                    throw new PlaythroughFailed("the run reached its report but was not passed and complete");
                }
                Finish(null);
            }
            catch (Exception error) // the boundary of the play-through: whatever it is becomes a FAILED line and the exit code 1
            {
                try
                {
                    await driver.Shot("zz-failed");
                }
                finally
                {
                    Finish(error is PlaythroughFailed ? error.Message : error.ToString());
                }
            }
        }

        private void Update()
        {
            var limit = HeadsetRun.Devices != null ? HeadsetLimitSeconds : Application.isBatchMode ? LimitSeconds : WindowLimitSeconds;
            if (Time.realtimeSinceStartup > limit)
            {
                Finish($"no report within {limit:0} s");
            }
            _driver?.Tick();
            var frame = _frame;
            _frame = new TaskCompletionSource<bool>();
            frame.SetResult(true); // goes on with the bot, here and now
        }

        private void Finish(string? problem)
        {
            if (_done)
            {
                return;
            }
            _done = true;
            if (problem == null)
            {
                Debug.Log(PassedLine);
            }
            else
            {
                Debug.LogError(FailedPrefix + problem);
            }
            DesktopApp.Quit(problem == null ? 0 : 1);
        }

        /// <summary>The bot's hands and eyes in the running player.</summary>
        private class Driver : IPlayDriver
        {
            private readonly DesktopPlaythrough _owner;
            private readonly Keyboard _keyboard = InputSystem.AddDevice<Keyboard>("Playthrough keyboard");
            private readonly Mouse _mouse = InputSystem.AddDevice<Mouse>("Playthrough mouse");
            private readonly HashSet<Key> _down = new HashSet<Key>();
            private StartScreen? _start;
            private bool _paused; // the pause screen's lists were opened

            public Driver(DesktopPlaythrough owner) => _owner = owner;

            /// <summary>Clicks that did not reach their button.</summary>
            public int ClickFallbacks { get; private set; }

            public string? StartScreen
            {
                get
                {
                    var result = Boot.Current != null && Boot.Current.Done ? Boot.Current.Result : null;
                    if (result != null && result.Status != BootStatus.Ready)
                    {
                        throw new PlaythroughFailed(result.Message);
                    }
                    if (_start == null)
                    {
                        _start = FindAnyObjectByType<StartScreen>();
                    }
                    return result != null && _start != null && _start.Root != null && _start.StartEnabled
                        ? $"seed {result.Options!.Seed}, {result.Options.SourceName}: {string.Join(" ", Boot.Current!.CaseIds)}"
                        : null;
                }
            }

            public UiFlow? Flow => Ui?.Flow;

            public FloorPoint Feet => new FloorPoint(Player.FeetX, Player.FeetZ);

            public ViewMode View => Runner.View!.View;

            public virtual bool InHeadset => false;

            /// <summary>Called at the start of every frame, before the bot goes on.</summary>
            public virtual void Tick()
            {
            }

            public virtual double? Stride => Runner.Worker != null ? Runner.Worker.Stride : null;

            public double FrameSeconds => 1 / FramesPerSecond;

            protected static GameRunner Runner => GameRunner.Current != null ? GameRunner.Current : throw new PlaythroughFailed("the run is not there");

            protected static FirstPersonPlayer Player => Runner.Player != null ? Runner.Player : throw new PlaythroughFailed("the run has no player");

            protected static DesktopUi? Ui => GameRunner.Current != null ? GameRunner.Current.Panels.Panels.OfType<DesktopUi>().FirstOrDefault() : null;

            protected static AimPanel Crosshair => Runner.Panels.Panels.OfType<AimPanel>().First();

            public bool IsFree(double x, double z) => Player.Mover!.IsFree(x, z);

            public void Place(double x, double z)
            {
                if (Player.Climbing)
                {
                    throw new PlaythroughFailed("the player is on a ladder and cannot be put elsewhere");
                }
                Player.Teleport((float)x, (float)z, Player.Yaw, Player.Pitch);
            }

            public virtual void Look(double yaw, double pitch)
            {
                var player = Player;
                if (!player.InputEnabled)
                {
                    throw new PlaythroughFailed($"the player cannot turn the view (open: {Flow?.Dialog})");
                }
                // As movements of the mouse. The scene's heading may run the other way round than the pool's.
                var turn = Mathf.DeltaAngle(player.Axes.Heading(player.Yaw) * Mathf.Rad2Deg, player.Axes.Heading((float)yaw) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                var nod = Mathf.Clamp((float)pitch, -PlayerMotion.MaxPitch, PlayerMotion.MaxPitch) - player.Pitch;
                player.Turn(new Vector2(turn, -nod) / PlayerMotion.MouseRadiansPerPixel, true, 0);
            }

            public async Task Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    await _owner._frame.Task;
                }
            }

            public virtual async Task Press(PlayKey key)
            {
                Hold(key, true);
                await Frames(2);
                Hold(key, false);
                await Frames(3);
            }

            public virtual void Hold(PlayKey key, bool down)
            {
                var name = KeyOf(key);
                if (down)
                {
                    _down.Add(name);
                }
                else
                {
                    _down.Remove(name);
                }
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(_down.ToArray()));
            }

            private static Key KeyOf(PlayKey key) => key switch
            {
                PlayKey.Forward => Key.W,
                PlayKey.View => Key.V,
                PlayKey.Interact => Key.E,
                PlayKey.UseTool => Key.X,
                PlayKey.Inventory => Key.I,
                _ => Key.Digit1 + (key - PlayKey.Digit1),
            };

            public async Task Click(PlayButton button, string? item = null)
            {
                await Frames(3); // a dialog has its layout one frame after it opened
                var (root, name) = button switch
                {
                    PlayButton.Start => (_start!.Root, "desktop-start-button"),
                    PlayButton.ContinueQuestion => (Ui?.PanelOf(Dialog.Question), "question-continue"),
                    PlayButton.ContinueSummary => (Ui?.PanelOf(Dialog.Summary), "summary-continue"),
                    _ => (Ui?.PanelOf(Dialog.Inventory), "item-" + item),
                };
                var target = root?.Q<Button>(name);
                if (target == null || !target.enabledInHierarchy)
                {
                    throw new PlaythroughFailed($"no button {name} to click (open: {Flow?.Dialog})");
                }
                if (target.GetFirstAncestorOfType<ScrollView>() is { } scroll)
                {
                    scroll.ScrollTo(target); // as a player with the wheel
                    await Frames(3);
                }
                await ClickOn(target);
            }

            /// <summary>Clicks <paramref name="target"/>, and presses it directly if that changes nothing.</summary>
            protected async Task ClickOn(Button target)
            {
                var (before, name) = (State(), target.name);
                var all = target.panel.visualTree.worldBound;
                var at = target.worldBound.center;
                var laidOut = all.width >= 1 && all.height >= 1; // without a graphics card the panels have no size
                if (laidOut)
                {
                    await Point(at, all);
                }
                await Frames(3);
                if (State() != before)
                {
                    return;
                }
                ClickFallbacks++;
                Debug.Log($"[Play] click fallback: {name}: " + (laidOut
                    ? FormattableString.Invariant($"no effect at ({at.x:0}, {at.y:0}) of {all.width:0}x{all.height:0} (there: {target.panel.Pick(at)?.name ?? "nothing"})")
                    : "the panels have no size") + "; pressed the button directly");
                using (var press = NavigationSubmitEvent.GetPooled())
                {
                    press.target = target;
                    target.SendEvent(press);
                }
                await Frames(5);
            }

            /// <summary>A click of the pointer at <paramref name="at"/> of the panels, which are as large as <paramref name="all"/>.</summary>
            protected virtual async Task Point(Vector2 at, Rect all)
            {
                var screen = new Vector2(at.x / all.width * Screen.width, (1 - at.y / all.height) * Screen.height);
                foreach (var down in new[] { false, true, false })
                {
                    InputSystem.QueueStateEvent(_mouse, new MouseState { position = screen }.WithButton(MouseButton.Left, down));
                    await Frames(2);
                }
            }

            // What a click changes.
            private string State() => Flow is { } flow
                ? $"{flow.Dialog}|{flow.Question?.Answered}|{string.Join(",", flow.Game.Equipped)}"
                : $"{_start != null && _start.Started}";

            public Task<bool> Aim(string target)
            {
                var game = Runner.Game!;
                if (target == HvGame.Rules.Game.ShelterTarget)
                {
                    return LookAtOne(m => m.What.Kind == AimKind.Shelter, () => game.ActionFor(Crosshair.AimedHit, Player.FeetX, Player.FeetZ).Kind == "shelter");
                }
                return LookAtOne(m => m.What.Station == game.CaseIndex && Aiming.TargetOf(game, m.What) == target,
                    () => game.ActionFor(Crosshair.AimedHit, Player.FeetX, Player.FeetZ).Kind == "step");
            }

            public Task<bool> AimAtScreen() => LookAtOne(m => m.What.Kind == AimKind.Screen, () => Crosshair.Aimed?.Kind == AimKind.Screen);

            /// <summary>Turns to one of the bodies that <paramref name="of"/> accepts until <paramref name="found"/>.</summary>
            protected virtual async Task<bool> LookAtOne(Func<AimMarker, bool> of, Func<bool> found)
            {
                foreach (var body in Bodies(of))
                {
                    var way = body.bounds.center - Player.Eye.transform.position;
                    var (x, z) = Player.Axes.Ground(way.x, way.z);
                    Look(PlayerMotion.YawTowards(x, z), Mathf.Atan2(-way.y, new Vector2(way.x, way.z).magnitude));
                    await Frames(2);
                    if (found())
                    {
                        return true;
                    }
                }
                return false;
            }

            /// <summary>What can be aimed at, of the kind that <paramref name="of"/> accepts.</summary>
            protected static List<Collider> Bodies(Func<AimMarker, bool> of) =>
                FindObjectsByType<AimMarker>().Where(of).Select(m => m.GetComponent<Collider>()).Where(c => c != null && c.enabled).ToList();

            public virtual async Task Shot(string name)
            {
                if (!CameraPicture.CanDraw)
                {
                    return;
                }
                var camera = GameRunner.Current != null && GameRunner.Current.Player != null ? GameRunner.Current.Player.Eye : FindAnyObjectByType<Camera>();
                var picture = CameraPicture.New(Width, Height);
                string? problem = null;
                try
                {
                    using (new PanelsInPicture(Panel(), picture))
                    {
                        await Frames(4); // the layout of this size
                        if (camera != null && !CameraPicture.Draw(camera, picture))
                        {
                            problem = "the renderer cannot draw into a picture";
                        }
                        var heat = GameRunner.Current != null && GameRunner.Current.Scene != null ? GameRunner.Current.Scene.Heat : null;
                        if (heat != null && !heat.DrawPanelNow()) // before the panels, which show it
                        {
                            problem = "the renderer cannot draw the thermographic camera's picture";
                        }
                        await Frames(1);
                        problem ??= CameraPicture.Save(picture, Path.Combine(_owner._folder, $"{name}.png"));
                    }
                }
                finally
                {
                    CameraPicture.Free(picture);
                }
                Debug.Log($"[Play] picture {name}.png{(problem != null ? $": {problem}" : "")}");
                await Frames(3); // the window's layout again, before the next click
                if (OpensLists && !_paused && name == "03-station") // the bot stands still at the first station
                {
                    await OpenListsOfThePause();
                }
            }

            // In a window the panels have that window's scale, at which a list must come to rest too (T-560). Not in version 3's bot, so not in ours.
            private bool OpensLists => !InHeadset && !Application.isBatchMode;

            /// <summary>In a window: opens the lists of the start screen, one after the other.</summary>
            public async Task OpenListsAtStart()
            {
                if (OpensLists)
                {
                    while (StartScreen == null) // the time limit of the whole run ends it
                    {
                        await Frames(1);
                    }
                    await OpenLists(_start!.Root, "start");
                }
            }

            private async Task OpenListsOfThePause()
            {
                _paused = true;
                await Escape();
                if (Flow?.Dialog != Dialog.Pause)
                {
                    throw new PlaythroughFailed($"Esc did not open the pause screen (open: {Flow?.Dialog})");
                }
                await OpenLists(Ui!.PanelOf(Dialog.Pause)!, "pause");
                await Escape();
                if (Flow?.Dialog != Dialog.None)
                {
                    throw new PlaythroughFailed($"Esc did not close the pause screen (open: {Flow?.Dialog})");
                }
            }

            // Each list with its field as far up and as far down as the screen scrolls, so that it opens below and above it.
            private async Task OpenLists(VisualElement root, string where)
            {
                await Frames(5);
                foreach (var field in root.Query<DropList>().ToList().Where(l => l.worldBound.height > 1))
                {
                    var scroll = field.GetFirstAncestorOfType<ScrollView>();
                    var y = scroll.contentContainer.WorldToLocal(field.worldBound).yMin;
                    var (view, last) = (scroll.contentViewport.layout.height, -1f);
                    foreach (var to in new[] { y, y + field.layout.height - view })
                    {
                        scroll.scrollOffset = new Vector2(0, to); // as a player with the wheel
                        await Frames(3);
                        if (scroll.scrollOffset.y == last)
                        {
                            continue; // all of it is in view
                        }
                        last = scroll.scrollOffset.y;
                        await Point(field.worldBound.center, field.panel.visualTree.worldBound);
                        await Frames(5);
                        var list = root.panel.visualTree.Q(field.name + "-list");
                        if (!field.IsOpen || list == null)
                        {
                            throw new PlaythroughFailed($"a click did not open the list {field.name} on the {where} screen");
                        }
                        var place = list.worldBound.yMin >= field.worldBound.yMax ? "below" : list.worldBound.yMax <= field.worldBound.yMin ? "above" : "over";
                        Debug.Log($"[Play] list {field.name} on the {where} screen: {place} its field");
                        await Escape();
                        if (field.IsOpen)
                        {
                            throw new PlaythroughFailed($"Esc did not close the list {field.name} on the {where} screen");
                        }
                    }
                }
            }

            private async Task Escape()
            {
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
                await Frames(2);
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                await Frames(5);
            }

            private PanelRenderer? Panel() =>
                GameRunner.Current != null ? GameRunner.Current.GetComponent<PanelRenderer>() : _start != null ? _start.GetComponent<PanelRenderer>() : null;

            public void Log(string line) => Debug.Log(line);
        }
    }
}
