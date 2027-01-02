#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The desktop version's panels (T-418), the look and the flow of the Godot version: status, task panel, message line,
    /// prompt, Guide me and every dialog, drawn from <see cref="UiFlow"/> and the rules. One panel for the
    /// <see cref="GamePanelRegistry"/>, so that a single place says whether play stops (<see cref="Open"/>). It stays open for
    /// the rest of the frame in which a dialog closes: the key that closed it never acts in the world.
    /// </summary>
    internal sealed class DesktopUi : IGamePanel, IKeepsPlayerActions
    {
        /// <summary>The hint for the remote desktop mouse, instead of <see cref="AimPanel.LookHintText"/>.</summary>
        public const string RemoteHint = "Hold the left button and move to look around";

        private static readonly string[] None = Array.Empty<string>();
        private static readonly string[] OnlyInteract = { "Interact" };

        private readonly PanelInput _input = new PanelInput();
        private readonly ViolationFlash _violation = new ViolationFlash();
        private readonly AlarmBlink _blink = new AlarmBlink();
        private readonly HeatGlow _heat = new HeatGlow();
        private readonly LookHint _lookHint = new LookHint();
        private GameRunner? _runner;
        private AimPanel? _aim;
        private AudioDirector? _audio;
        private RemoteMouseLook? _remote;
        private DesktopInventory? _inventory;
        private DesktopQuestion? _question;
        private DesktopScada? _scada;
        private DesktopSummary? _summary;
        private DesktopReport? _report;
        private DesktopPause? _pause;
        private WorldSigns? _signs;
        private KioskScreen? _kiosk;
        private ViewfinderPanel? _viewfinder;
        private ViewWash? _wash;
        private IDesktopWorld? _world;
        private Dialog _shown;
        private string _questionKey = "";
        private int _changedFrame = -1;
        private bool _alarm;
        private bool _leaving;
        private ViewfinderView? _seen; // what the thermographic camera looks at now
        private string? _stormShown; // instead of the rules' phase
        private bool _stormHeld;

        /// <summary>The run's panel state (null before <see cref="Attach"/>).</summary>
        public UiFlow? Flow { get; private set; }

        /// <summary>The root of all its elements.</summary>
        public VisualElement? Root { get; private set; }

        /// <summary>The status at the top right.</summary>
        public DesktopHud? Hud { get; private set; }

        /// <summary>The task panel.</summary>
        public TaskSidebar? Tasks { get; private set; }

        /// <summary>The message line.</summary>
        public MessageLine? Message { get; private set; }

        /// <summary>The prompt below the crosshair.</summary>
        public PromptBox? Prompt { get; private set; }

        /// <summary>The Guide-me numbers, the beacon and the cone.</summary>
        public WorldSigns? Signs => _signs;

        /// <summary>What the panels show in the scene.</summary>
        public IDesktopWorld? World => _world;

        /// <summary>The kiosk's screen and lamp.</summary>
        public KioskScreen? Kiosk => _kiosk;

        /// <summary>When a headset's bright boards and boxes may come, go and move (T-572); null at a screen.</summary>
        public SteadyBoards? Boards { get; } = Headset.Is ? new SteadyBoards() : null;

        /// <summary>For <see cref="Boards"/>, from the headset's rig: what <see cref="XrComfort"/> said after the last frame, and whether the hand with the camera is tracked.</summary>
        public (bool Waits, bool Black, bool Fades, bool Hand) Comfort { get; set; } = (false, false, false, true);

        /// <summary>The thermographic camera shows something.</summary>
        public bool FinderShown => _viewfinder != null && _viewfinder.style.display != DisplayStyle.None;

        /// <summary>Another number whenever a headset's board shows something that must not wait for its turn (<see cref="XrPictureTurns"/>).</summary>
        public int News => (Hud?.News ?? 0) + (Message?.News ?? 0) + (Prompt?.News ?? 0) + (_signs?.News ?? 0);

        /// <summary>The thermographic camera's picture of the site is drawn in this frame. At a screen in every frame, in a headset in its turn (<see cref="XrScreen"/>).</summary>
        public void DrawHeat()
        {
            if (_seen is { } seen && _runner != null)
            {
                var looks = _runner.Rig!.Looks;
                _world!.Heat?.Look(looks.At, looks.FovDeg, looks.Aspect, ViewfinderModel.OwnScale(seen));
            }
        }

        /// <summary>What lies over the whole view now, each 0 to 1: the red of a violation, the glow of a fire at the edge, and the dark half hour in the van.</summary>
        public (double Violation, double Glow, double Dark) Wash { get; private set; }

        /// <summary>The query of the run asked for with Restart or New route, once chosen.</summary>
        public string? ReloadQuery { get; private set; }

        /// <summary>The panel of <paramref name="dialog"/>.</summary>
        public DesktopDialog? PanelOf(Dialog dialog) => dialog switch
        {
            Dialog.Inventory => _inventory,
            Dialog.Question => _question,
            Dialog.Scada => _scada,
            Dialog.Summary => _summary,
            Dialog.Report => _report,
            Dialog.Pause => _pause,
            _ => null,
        };

        /// <inheritdoc/>
        public bool Open => Flow != null && (Flow.BlocksPlay || Time.frameCount == _changedFrame);

        /// <inheritdoc/>
        public IReadOnlyCollection<string> PlayerActionsWhileOpen => Flow?.Dialog == Dialog.Scada ? OnlyInteract : None;

        /// <inheritdoc/>
        public void Attach(GameRunner runner, VisualElement container)
        {
            var game = runner.Game;
            if (game == null)
            {
                return; // the scene was opened without a run
            }
            _runner = runner;
            var settings = DesktopSettings.Current;
            var options = runner.Run?.Options;
            Flow = new UiFlow(game, options == null ? "" : HudFormat.RunLabel(options), settings, listen: false);
            Flow.RunRequested += OnRunRequested;
            Flow.QuitRequested += OnQuit;
            runner.Events.Emitted += OnEvent; // the hub also carries the sound's own message
            _audio = runner.GetComponent<AudioDirector>();
            _world = DesktopWorlds.Create(runner);
            if (Headset.Is && container.parent?.Q(GamePanelSlots.Hud) is { } flat)
            {
                Dt.Show(flat, false); // crosshair, prompt and flash of a screen; they stay the sources of what XrRig shows
            }
            Build(container, game, Flow);
            _aim = runner.Panels.Panels.OfType<AimPanel>().FirstOrDefault();
            if (_aim != null)
            {
                _aim.ScadaRequested += OnScada;
                _aim.Crosshair?.AddToClassList("dt-crosshair");
                _aim.LookHintLabel?.AddToClassList("dt-look-hint");
                _aim.Boards = Boards;
                _aim.MarkPaint = runner.Scene != null ? _signs!.MarkPaint : null;
                if (_aim.PromptLabel != null)
                {
                    _aim.PromptLabel.style.visibility = Visibility.Hidden; // PromptBox shows it, with the keys as caps
                }
            }
            _remote = Headset.Is ? null : RemoteMouseLook.AddTo(runner);
            if (runner.View != null)
            {
                runner.View.SetView(settings.View);
                runner.View.Changed += OnView;
            }
            Bind(runner);
            if (!Application.isBatchMode)
            {
                Application.focusChanged += OnFocus;
            }
            var panel = runner.GetComponent<PanelRenderer>();
            var scale = panel != null ? panel.panelSettings : null;
            DesktopScale.Apply(scale);
            _kiosk = new KioskScreen(_world, scale);
            Tick(0);
        }

        private void Build(VisualElement container, HvGame.Rules.Game game, UiFlow flow)
        {
            Root = Dt.Box("dt-layer", "desktop-ui").In(container);
            var flat = Dt.Box("dt-layer", "flat").In(Root); // what lies over the picture of a window; a headset has XrShade instead
            Dt.Show(flat, !Headset.Is);
            _wash = new ViewWash().In(flat);
            _signs = new WorldSigns(game, _world!, Headset.Is ? Root : flat);
            Tasks = new TaskSidebar().In(On(XrPart.Hand));
            Hud = new DesktopHud().In(On(XrPart.Hand));
            _viewfinder = new ViewfinderPanel().In(On(XrPart.Finder));
            Prompt = new PromptBox();
            Prompt.In(Dt.Box("dt-prompt-row").In(On(XrPart.View)));
            Message = new MessageLine().In(On(XrPart.View));
            var dialogs = On(XrPart.Dialog);
            _inventory = new DesktopInventory(OnPicked, flow.ToggleInventory).In(dialogs);
            _question = new DesktopQuestion(flow.AnswerQuestion, flow.ContinueQuestion).In(dialogs);
            _scada = new DesktopScada(flow.ToggleScada).In(dialogs);
            _summary = new DesktopSummary(flow.ContinueSummary).In(dialogs);
            _report = new DesktopReport(flow.Restart, flow.NewRoute, flow.Quit).In(dialogs);
            _pause = new DesktopPause(flow.Escape, flow.AskPause, flow.ConfirmPause, flow.CancelPause, OnOption).In(dialogs);
        }

        // On a screen all parts share the one window, in a headset each stands on its board.
        private VisualElement On(XrPart part) => Headset.Is ? XrPicture.HostOf(Root!, part) : Root!;

        private void Bind(GameRunner runner)
        {
            var actions = runner.Player?.Actions;
            var asset = PanelInput.AssetOf(runner);
            _input.On(actions?.Pause, () => Key(UiKey.Pause));
            _input.On(PanelInput.Ui(asset, "Cancel"), () =>
            {
                if (Flow is { BlocksPlay: true })
                {
                    Key(UiKey.Pause);
                }
            });
            _input.On(actions?.Inventory, () => Key(UiKey.Inventory));
            _input.On(actions?.ToggleTaskPanel, pressed =>
            {
                // In a dialog the gamepad's D-pad chooses a button.
                if (Flow is not { BlocksPlay: true } || pressed.control.device is not Gamepad)
                {
                    Key(UiKey.TaskPanel);
                }
            });
            _input.On(actions?.Interact, () =>
            {
                if (Flow is { BlocksPlay: true }) // in play it is AimPanel's
                {
                    Key(UiKey.Interact);
                }
            });
            for (var i = 1; i <= 4; i++)
            {
                var number = i;
                _input.On(PanelInput.Ui(asset, $"Answer{i}"), () => Key(UiKey.Number, number));
            }
        }

        /// <summary>A key of the panels; ignored in the frame in which a dialog opened or closed (Esc has two actions).</summary>
        public void Key(UiKey key, int number = 0)
        {
            if (Flow == null || _leaving || Time.frameCount == _changedFrame)
            {
                return;
            }
            if (key == UiKey.Pause && DropList.TakesEscape())
            {
                _changedFrame = Time.frameCount;
                return;
            }
            var (dialog, confirm) = (Flow.Dialog, Flow.PauseConfirm);
            Flow.Command(key, number);
            if (Flow.Dialog != dialog || Flow.PauseConfirm != confirm)
            {
                _changedFrame = Time.frameCount;
            }
            Sync();
        }

        /// <summary>The kiosk's alarm lamp is lit at this moment of its blinking.</summary>
        internal bool LampLit => _world?.LampLight is { } lamp && lamp != null && lamp.activeInHierarchy;

        private void OnEvent(GameEvent e)
        {
            Flow?.Handle(e);
            switch (e.Name)
            {
                case GameEventNames.Alarm:
                    _violation.Trigger(DesktopSettings.Current.ReduceFlash, _runner?.Game?.Dying ?? false);
                    break;
                case GameEventNames.Emergency:
                    _alarm = true;
                    break;
                case GameEventNames.Outage:
                case GameEventNames.Finished:
                    _alarm = false;
                    break;
                case GameEventNames.CaseDone when e.Args[0] is Emergency:
                    _alarm = false;
                    break;
            }
            Sync();
        }

        private void OnScada()
        {
            Flow?.ToggleScada();
            Sync();
        }

        private void OnPicked(string id)
        {
            Flow?.PickItem(id);
            _audio?.Play("click");
            if (Flow != null)
            {
                _inventory?.Show(Flow.Inventory);
            }
        }

        private static void OnView(ViewMode view)
        {
            if (DesktopSettings.Current.View != view)
            {
                DesktopSettings.Current.View = view;
            }
        }

        private void OnFocus(bool focused)
        {
            if (!focused && !_leaving)
            {
                Flow?.FocusLost();
                Sync();
            }
        }

        private void OnOption(string option)
        {
            var settings = DesktopSettings.Current;
            switch (option)
            {
                case OptionsBox.View:
                    _runner?.View?.SetView(settings.View);
                    break;
                case OptionsBox.Sound:
                    _audio?.SetMuted(!settings.Sound);
                    break;
                case OptionsBox.Guide:
                    Flow?.SetGuide(settings.Guide);
                    break;
                default:
                    DesktopSettings.Apply(option);
                    break;
            }
        }

        private void OnRunRequested(long? seed)
        {
            var options = _runner?.Run?.Options;
            if (options != null && !_leaving)
            {
                _leaving = true;
                ReloadQuery = options.QueryFor(seed ?? RunOptions.NewSeed());
                Boot.Reload(ReloadQuery);
            }
        }

        private void OnQuit()
        {
            _leaving = true;
            DesktopApp.Quit();
        }

        /// <inheritdoc/>
        public void Tick(float dt)
        {
            XrPicture.Wake();
            var flow = Flow;
            var runner = _runner;
            if (flow == null || runner == null || runner.Player == null || Root == null || _leaving)
            {
                return;
            }
            Boards?.Begin(dt, Comfort.Waits, Comfort.Black, Comfort.Fades);
            flow.WatchPlay(runner.Player.Active);
            flow.Tick(dt);
            Sync();
            var game = flow.Game;
            var settings = DesktopSettings.Current;
            var player = runner.Player;
            var camera = player.Eye;
            var play = flow.BlocksPlay ? 0 : dt;

            var violation = _violation.Tick(play, settings.ReduceFlash, game.Dying, !_alarm || _blink.Settled);
            var glow = _heat.Tick(play, game.HeatAt != null && !game.Finished,
                game.Burning && game.Dying ? HvGame.Rules.Game.DeathSeconds - game.DeathTime : -1, settings.ReduceFlash);
            Weather(game, flow, dt, StormShow.Waits(violation, glow, game.Dying || game.GameOver, _alarm), settings.ReduceFlash);
            if (_audio != null)
            {
                _audio.Ash(!flow.WeatherHushed, !game.WeatherStopped, dt);
                _audio.Weather(player.FeetX, player.FeetZ, game.WeatherStopped, flow.WeatherHushed, dt, runner.Mood?.Voice.Coming == true);
                runner.Mood?.Speak(player.FeetX, player.FeetZ, flow.BlocksPlay, dt);
                _audio.Steps(player.FeetX, player.FeetZ, game.Elevation, runner.Worker != null ? runner.Worker.Ankles : null, _world!.Storm?.Wet ?? 0,
                    !flow.BlocksPlay && !game.Dying && !game.Finished, dt);
                if (runner.Mood is { } mood)
                {
                    _audio.Speak(mood.Voice);
                }
            }
            Wash = (violation, glow, _world!.Storm?.Dark ?? 0);
            _wash!.Show(Wash.Violation, Wash.Glow, Wash.Dark);

            Dt.Show(Hud!, flow.Dialog != Dialog.Report);
            Hud!.Show(HudModel.Of(game, runner.LastUpdate, flow.RunLabel, accidents: true));
            var tasks = flow.TaskPanelOn && !game.Finished;
            Dt.Show(Tasks!, tasks);
            var guide = flow.GuideMarks;
            Hud.Guide.Show(tasks ? Array.Empty<GuideLabel>() : guide);
            if (tasks)
            {
                Tasks!.Show(flow.TaskPanelNow(new FloorPoint(player.FeetX, player.FeetZ)), flow);
            }
            Message!.Show(flow.MessageShown, dt, Boards);
            ShowPrompt(dt);
            _signs!.Aimed = _aim?.Aimed is { } aimed && Aiming.IsStepTarget(game, aimed);
            _signs!.Tick(game, guide, flow.StormMark, player.FeetX, player.FeetZ, camera, play, flow.Guide, _world!.Storm?.Dark ?? 0);
            var looks = runner.Rig!.Looks;
            var seen = flow.Dialog == Dialog.None && !game.Finished && !game.Dying && Comfort.Hand ? ViewfinderNow(game, looks) : null;
            _seen = Boards == null ? seen : Boards.Show(Boards.Finder, seen != null) ? seen ?? _seen : null; // the last picture while it has to stay
            if (!Headset.Is)
            {
                DrawHeat();
            }
            _viewfinder!.Show(_seen, ViewfinderModel.OnlyDifferences(game), _world!.Heat);

            var bright = _blink.Tick(Time.unscaledTimeAsDouble, play > 0 && _violation.Level > 0, settings.ReduceFlash, game.Dying);
            _world!.Refresh();
            _kiosk!.Tick(game, dt, bright, _alarm);
            if (flow.Dialog == Dialog.Scada)
            {
                _scada!.Show(Scada.Model(game), bright, !game.Started);
            }
            SwitchKeys(player, flow);
        }

        // The storm goes on here, next to all else that flashes: while any of that shows, the lightning waits (T-450). In the van the question is open and the
        // storm moves away; else a dialog stops it like the rest of the play.
        private void Weather(HvGame.Rules.Game game, UiFlow flow, float dt, bool busy, bool reduced)
        {
            if (_world!.Storm is not { } storm || (_stormShown ?? game.StormPhase) is not { } phase)
            {
                return;
            }
            var goes = !_stormHeld && (phase != "near" || !flow.BlocksPlay || _stormShown != null);
            busy |= storm.Light <= 0 && GameRunner.Current?.Rig?.SkyWaits == true; // never one that is lit: it would hold itself
            storm.Tick(goes ? dt : 0, phase, reduced, busy);
            if (_audio != null)
            {
                _audio.Storm(storm, flow.WeatherHushed || phase == "near" && flow.BlocksPlay, dt);
            }
        }

        /// <summary>
        /// For the pictures and the benchmark: shows the storm of <paramref name="phase"/> as it is after <paramref name="seconds"/> and then up to the moment
        /// <paramref name="until"/> is true; with <paramref name="hold"/> it stays there. Only the look: the rules stay where they are.
        /// </summary>
        internal void ShowStorm(string phase, double seconds, bool hold = false, Func<StormShow, bool>? until = null)
        {
            if (_world?.Storm is not { } storm)
            {
                return;
            }
            (_stormShown, _stormHeld) = (phase, hold);
            const double step = 0.05;
            for (var t = 0.0; t < seconds || (until != null && t < seconds + 200 && !until(storm)); t += step)
            {
                storm.Tick(step, phase, DesktopSettings.Current.ReduceFlash, false);
            }
        }

        private void ShowPrompt(float dt)
        {
            Prompt!.Show(_aim?.Prompt ?? "", _aim?.Emphasis ?? false, dt, Boards);
            if (_aim?.LookHintLabel is not { } hint)
            {
                return;
            }
            var remote = CursorLock.Free;
            hint.text = remote ? RemoteHint : AimPanel.LookHintText;
            var show = _lookHint.Tick(CursorLock.Scripted, remote, _remote != null && _remote.Looked, _aim.LookHintShown ? dt : 0);
            hint.style.visibility = show ? Visibility.Visible : Visibility.Hidden;
        }

        private ViewfinderView? ViewfinderNow(HvGame.Rules.Game game, (Transform At, float FovDeg, float Aspect) looks)
        {
            static (double, double, double) Triple(Vector3 v) => (v.x, v.y, v.z);
            var eye = looks.At;
            return ViewfinderModel.Of(game, _world!.Thermal, new ViewfinderCamera(Triple(eye.position), Triple(eye.right), Triple(eye.up),
                Triple(eye.forward), looks.FovDeg, looks.Aspect));
        }

        /// <summary>M belongs to the sound; it is off where T is, while a question or the report has the keys.</summary>
        private void SwitchKeys(FirstPersonPlayer player, UiFlow flow)
        {
            var mute = player.Actions?.ToggleSound;
            if (mute != null && mute.enabled != flow.SwitchKeys)
            {
                if (flow.SwitchKeys)
                {
                    mute.Enable();
                }
                else
                {
                    mute.Disable();
                }
            }
            if (_audio != null)
            {
                _pause?.Options?.ShowSound(!_audio.Muted);
            }
            _pause?.Options?.ShowFullScreen(Screen.fullScreen);
        }

        /// <summary>Shows the flow's dialog and hides the others.</summary>
        private void Sync()
        {
            var flow = Flow;
            if (flow == null || Root == null)
            {
                return;
            }
            var dialog = flow.Dialog;
            if (dialog != _shown)
            {
                _changedFrame = Time.frameCount;
                PanelOf(_shown)?.Hide();
                if (_shown == Dialog.None)
                {
                    FirstPersonPlayer.ReleaseCursor(); // it is taken again when play goes on
                }
                _shown = dialog;
                _questionKey = "";
                Fill(flow);
            }
            if (dialog == Dialog.Question && flow.Question is { } question)
            {
                var key = $"{question.Question}|{question.Answered}";
                if (key != _questionKey)
                {
                    _questionKey = key;
                    _question!.Show(question);
                }
            }
            if (dialog == Dialog.Pause)
            {
                _pause!.ShowConfirm(flow.PauseConfirm);
            }
        }

        private void Fill(UiFlow flow)
        {
            switch (flow.Dialog)
            {
                case Dialog.Inventory:
                    _inventory!.Show(flow.Inventory);
                    break;
                case Dialog.Scada:
                    _scada!.Show(Scada.Model(flow.Game), true, !flow.Game.Started);
                    break;
                case Dialog.Summary when flow.Summary != null:
                    _summary!.Show(flow.Summary);
                    break;
                case Dialog.Report when flow.Report != null:
                    _report!.Show(flow.Report);
                    break;
                case Dialog.Pause:
                    _pause!.Show(flow.PauseNow, DesktopSettings.Current);
                    break;
            }
        }

        /// <inheritdoc/>
        public void Detach()
        {
            _input.Clear();
            Application.focusChanged -= OnFocus;
            if (_runner != null)
            {
                _runner.Events.Emitted -= OnEvent;
                if (_runner.View != null)
                {
                    _runner.View.Changed -= OnView;
                }
                if (_runner.Player != null)
                {
                    _runner.Player.Actions?.ToggleSound.Enable();
                }
            }
            if (_aim != null)
            {
                _aim.ScadaRequested -= OnScada;
                (_aim.MarkPaint, _aim.Boards) = (null, null);
                _aim = null;
            }
            if (_remote != null)
            {
                UnityEngine.Object.Destroy(_remote);
                _remote = null;
            }
            Flow?.Dispose();
            Flow = null;
            _signs?.Dispose();
            _signs = null;
            _kiosk?.Dispose();
            _kiosk = null;
            _world?.Dispose();
            _world = null;
            _viewfinder?.Free();
            _wash?.Free();
            Root?.RemoveFromHierarchy();
            Root = null;
            _runner = null;
        }
    }
}
