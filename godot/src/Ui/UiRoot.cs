#nullable enable

using System;
using Godot;
using HvGame.Audio;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.World;
using HvGame.Xr;

namespace HvGame.Ui
{
    /// <summary>
    /// The UI of a run (T-299, T-300): every panel of version 3 over the world, drawn from <see cref="UiFlow"/> and
    /// the rules, plus the electrocution overlays and the <see cref="AudioDirector"/>. The world integrates through a
    /// small interface: <see cref="Attach"/> with the run's <see cref="Game"/>, <see cref="LastUpdate"/> and
    /// <see cref="Listener"/> for the HUD and the ambient sound, <see cref="BlocksPlay"/> to pass dt = 0 to
    /// <c>Game.Update</c> and ignore play keys while a dialog is open, <see cref="OpenScada"/> when E hits the kiosk's
    /// screen, <see cref="Command"/> for the UI keys the world's <c>GameActions</c> raises from the one InputMap layer
    /// (Esc, I, T, M; E and 1-4 while a dialog is open; T-338), and <see cref="RunRequested"/> for a restart or a typed
    /// seed. It reads no keys itself; buttons take Enter when focused.
    /// The root fills its parent Control (the screen today, a SubViewport on a VR quad later).
    /// </summary>
    public partial class UiRoot : Control
    {
        private static readonly Dialog[] Dialogs =
        {
            Dialog.Start, Dialog.Inventory, Dialog.Question, Dialog.Scada, Dialog.Summary, Dialog.Report, Dialog.Pause,
        };

        private readonly HudPanel _hud = new HudPanel();
        private readonly ViewfinderPanel _viewfinder = new ViewfinderPanel();
        private readonly MessageLine _message = new MessageLine();
        private readonly TaskSidebar _tasks = new TaskSidebar();
        private readonly StartScreen _start = new StartScreen();
        private readonly InventoryPanel _inventory = new InventoryPanel();
        private readonly QuestionPanel _question = new QuestionPanel();
        private readonly ScadaPanel _scada = new ScadaPanel();
        private readonly SummaryPanel _summary = new SummaryPanel();
        private readonly ReportPanel _report = new ReportPanel();
        private readonly PausePanel _pause = new PausePanel();
        private readonly AimHelp _aim = new AimHelp();
        private readonly FlashOverlay _flash = new FlashOverlay();
        private readonly ColorRect _backdrop = new ColorRect
        {
            Name = "Backdrop", Color = UiTheme.Token("panel", UiTheme.Backdrop), MouseFilter = MouseFilterEnum.Ignore,
        };
        private readonly ElectrocutionOverlay _overlay = new ElectrocutionOverlay();
        private ViolationFlash _violation = new ViolationFlash();
        private HeatGlow _heat = new HeatGlow();
        private readonly AlarmBlink _blink = new AlarmBlink();
        private Dialog? _shown;
        private string _questionKey = "";

        /// <summary>The UI, filling its parent.</summary>
        public UiRoot()
        {
            Name = "UiRoot";
            Theme = UiTheme.Create();
            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            _backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
            foreach (var layer in UiLayers.Order) // back to front: the flash and black fade lie under every panel
            {
                AddChild(LayerOf(layer));
            }
            AddChild(Audio);
            _start.StartPressed += () => Flow?.Start();
            _start.SeedEntered += seed => RunRequested?.Invoke(seed);
            _start.OptionChanged += OnOption;
            _start.OrderChosen += free =>
            {
                Settings.FreeOrder = free;
                if (Flow is { } flow)
                {
                    RunRequested?.Invoke(_start.TypedSeed ?? flow.Seed); // the rules take the order at the start of a run
                }
            };
            _start.ReleaseChosen += name =>
            {
                Settings.ChooseRelease(name);
                if (Flow is { } flow)
                {
                    RunRequested?.Invoke(_start.TypedSeed ?? flow.Seed); // the same seed draws other cases
                }
            };
            _start.WeatherChosen += id =>
            {
                Settings.WeatherAsked = id;
                if (Flow is { } flow)
                {
                    RunRequested?.Invoke(_start.TypedSeed ?? flow.Seed); // the same stations in another weather
                }
            };
            _start.MoodChosen += id => MoodChosen?.Invoke(id);
            _pause.OptionChanged += OnOption;
            _inventory.Picked += id =>
            {
                Flow?.PickItem(id);
                Audio.Play("click");
                _shown = null; // show the changed cards
            };
            _inventory.Closed += () => Flow?.ToggleInventory();
            _question.Answered += i => Flow?.AnswerQuestion(i);
            _question.Continued += () => Flow?.ContinueQuestion();
            _scada.Closed += () => Flow?.ToggleScada();
            _summary.Continued += () => Flow?.ContinueSummary();
            _report.Restart += () => Flow?.Restart();
            _report.NewRoute += () => Flow?.NewRoute();
            _report.Quit += () => Flow?.Quit();
            _start.Quit += () => Flow?.Quit();
            _pause.Resume += () => Flow?.Escape();
            _pause.Asked += confirm => Flow?.AskPause(confirm);
            _pause.Confirmed += () => Flow?.ConfirmPause();
            _pause.Cancelled += () => Flow?.CancelPause();
        }

        /// <summary>The run's UI state (null before <see cref="Attach"/>).</summary>
        public UiFlow? Flow { get; private set; }

        /// <summary>The sound.</summary>
        public AudioDirector Audio { get; } = new AudioDirector { Name = "AudioDirector" };

        /// <summary>The stored choices.</summary>
        public UserSettings Settings { get; private set; } = new UserSettings(new MemorySettingsStore());

        /// <summary>The world's last <c>Game.Update</c> result (distance meter), or null.</summary>
        public Func<UpdateResult?>? LastUpdate { get; set; }

        /// <summary>The listener: feet x/z and the view's right vector x/z (ambient volume and pan, the task hint), or null.</summary>
        public Func<(double X, double Z, double RightX, double RightZ)?>? Listener { get; set; }

        /// <summary>The heights of the worker's ankles, for his steps (T-459); null without a drawn worker.</summary>
        public Func<(double Left, double Right)?>? Ankles { get; set; }

        /// <summary>What the thermographic camera in hand shows (<see cref="ViewfinderModel.Of"/>), or null without it.</summary>
        public Func<ViewfinderView?>? Viewfinder { get; set; }

        /// <summary>Called in every frame in which a dialog, an accident or the end of the run hides the camera's picture.</summary>
        public Action? ViewfinderHidden { get; set; }

        /// <summary>The camera's picture of the whole site (T-444) and whether falling rain hides it, or null without a world.</summary>
        public Func<(Texture2D Picture, bool Veiled)?>? HeatPicture { get; set; }

        /// <summary>What the player aims at (the rules' hit, or null), whether it is the SCADA screen, and the feet x/z.</summary>
        public Func<(Hit? Hit, bool Screen, double X, double Z)?>? Aim { get; set; }

        /// <summary>The view was chosen in the options: the world's camera follows.</summary>
        public Action<ViewMode>? ViewChosen { get; set; }

        /// <summary>The graphics quality was chosen in the options (the world shows it at once).</summary>
        public Action<QualityLevel>? QualityChosen { get; set; }

        /// <summary>The 3D resolution or the quality was chosen in the options and is stored (<c>GameDisplay</c>, T-394).</summary>
        public Action? DisplayChosen { get; set; }

        /// <summary>Full screen or a window was chosen and is stored (T-394).</summary>
        public Action<bool>? FullScreenChosen { get; set; }

        /// <summary>The option for the remote desktop mouse changed (T-377).</summary>
        public Action<bool>? RemoteMouseChosen { get; set; }

        /// <summary>Play pauses when the window loses the focus (off for scripted runs, whose window may never have it).</summary>
        public bool PauseOnFocusLoss { get; set; } = true;

        private ulong _focusFrom;

        /// <summary>A focus loss in the next <paramref name="seconds"/> does not pause: the game itself switches its window.</summary>
        public void IgnoreFocusLoss(double seconds) => _focusFrom = Time.GetTicksMsec() + (ulong)(1000 * seconds);

        /// <summary>A dialog is open: the world passes dt = 0 to <c>Game.Update</c> and ignores movement and play keys.</summary>
        public bool BlocksPlay => Flow?.BlocksPlay ?? true;

        /// <summary>A mood was chosen on the start screen (T-470): one of <see cref="MoodChoice.Ids"/>.</summary>
        public event Action<string>? MoodChosen;

        /// <summary>The worker's mood in this run (T-470), or null before <see cref="SetMood"/>.</summary>
        public HvGame.Player.MoodRun? Mood { get; private set; }

        /// <summary>The worker of the run on screen has <paramref name="mood"/> (null: none); after <see cref="Attach"/>.</summary>
        public void SetMood(WorkerMood? mood)
        {
            Mood?.Dispose();
            Mood = Flow is { } flow ? new HvGame.Player.MoodRun(flow.Game, mood, new Random()) : null;
            if (Mood is { } run)
            {
                Audio.Prepare(run.Voice);
            }
        }

        /// <summary>A new run: the same seed (restart, or a typed seed) or null for a new random one.</summary>
        public event Action<long?>? RunRequested;

        /// <summary>The player quits the game (<c>Main</c> ends the process).</summary>
        public event Action? QuitRequested;

        /// <summary>The panel of <paramref name="dialog"/> (for the UI smoke): visible only while that dialog is open.</summary>
        public Control PanelOf(Dialog dialog) => dialog switch
        {
            Dialog.Start => _start,
            Dialog.Inventory => _inventory,
            Dialog.Question => _question,
            Dialog.Scada => _scada,
            Dialog.Summary => _summary,
            Dialog.Report => _report,
            Dialog.Pause => _pause,
            _ => _hud,
        };

        /// <summary>The Control of <paramref name="layer"/>.</summary>
        public Control LayerOf(UiLayer layer) => layer switch
        {
            UiLayer.ElectrocutionOverlay => _flash,
            UiLayer.Aim => _aim,
            UiLayer.TaskPanel => _tasks,
            UiLayer.Hud => _hud,
            UiLayer.Viewfinder => _viewfinder,
            UiLayer.MessageLine => _message,
            UiLayer.Backdrop => _backdrop,
            _ => PanelOfLayer(layer),
        };

        private Control PanelOfLayer(UiLayer layer)
        {
            foreach (var d in Dialogs)
            {
                if (UiLayers.Of(d) == layer)
                {
                    return PanelOf(d);
                }
            }
            throw new ArgumentOutOfRangeException(nameof(layer), layer, null);
        }

        /// <summary>The message line.</summary>
        public MessageLine Message => _message;

        /// <summary>Counts the new warnings of the status panel (<see cref="HudPanel.News"/>).</summary>
        public int HudNews => _hud.News;

        /// <summary>The crosshair and prompt.</summary>
        public AimHelp AimHelp => _aim;

        /// <summary>The task panel.</summary>
        public TaskSidebar Tasks => _tasks;

        /// <summary>The thermographic camera's picture.</summary>
        public ViewfinderPanel Finder => _viewfinder;

        /// <summary>The flash and death fade.</summary>
        public FlashOverlay Flash => _flash;

        /// <summary>Start the UI for a run of <paramref name="game"/> (the start screen opens).</summary>
        public void Attach(Game game, long seed, string? release, UserSettings settings)
        {
            Flow?.Dispose();
            Settings = settings;
            Flow = new UiFlow(game, seed, release, settings);
            Flow.RunRequested += s => RunRequested?.Invoke(s);
            Flow.QuitRequested += () => QuitRequested?.Invoke();
            Audio.Attach(game, settings);
            SetMood(null);
            _overlay.Reset();
            _heat = new HeatGlow();
            Storm = StormShow.Of(game);
            _stormShown = null;
            var violation = _violation = new ViolationFlash();
            game.On("alarm", _ => violation.Trigger(Settings.ReduceFlash, game.Dying));
            _overlay.Reduced = settings.ReduceFlash;
            _shown = null;
            _scada.Reset();
            Refresh(0);
        }

        /// <summary>
        /// The bright half of the alarm blink (<see cref="AlarmBlink"/>), for the kiosk's lamp and screen in the scene too: it depends
        /// on the violation flash, so there is one clock, advanced here (T-428).
        /// </summary>
        public bool AlarmBright { get; private set; } = true;

        /// <summary>
        /// The active thunderstorm's look and sound (T-449), or null in a run without one. It is advanced here, next to all else that
        /// flashes: while any of that shows, the lightning waits.
        /// </summary>
        public StormShow? Storm { get; private set; }

        /// <summary>No lightning may begin now, as the headset's view has pulsed enough (T-563); null on the desktop, where no jump or turn darkens the view.</summary>
        public Func<bool>? SkyWaits { get; set; }

        /// <summary>True while the kiosk's lamp blinks: only then a violation flash waits for it.</summary>
        public Func<bool>? AlarmRuns { get; set; }

        /// <summary>The headset's choices, or null on the desktop.</summary>
        public XrSettings? Comfort { get; private set; }

        /// <summary>From here on the panels name the buttons of the headset's controllers and offer its options (T-306).</summary>
        public void UseHeadset(XrSettings comfort)
        {
            Comfort = comfort;
            Wording.InHeadset = true;
            _tasks.Reword();
            _scada.Reword();
            _scada.Enlarge(XrBoards.ScadaText);
        }

        /// <summary>The headset sees both controllers, or not: the start board says so.</summary>
        public void ShowHands(bool both) => _start.ShowHands(both);

        private string? _stormShown;

        /// <summary>
        /// For CI's pictures, the benchmark and tests: shows the storm of <paramref name="phase"/> as it is after <paramref name="seconds"/> and then
        /// up to the moment <paramref name="until"/> is true. Only the look: the rules stay where they are.
        /// </summary>
        public void ShowStorm(string phase, double seconds, Func<StormShow, bool>? until = null)
        {
            if (Storm is not { } storm)
            {
                return;
            }
            _stormShown = phase;
            const double step = 0.05;
            for (var t = 0.0; t < seconds || until != null && t < seconds + 200 && !until(storm); t += step)
            {
                storm.Tick(step, phase, Settings.ReduceFlash, false);
            }
        }

        /// <summary>E on the kiosk's SCADA screen: open the full view.</summary>
        public void OpenScada() => Flow?.ToggleScada();

        public override void _Process(double delta) => Refresh(delta);

        public override void _Notification(int what)
        {
            if (what == NotificationApplicationFocusOut && PauseOnFocusLoss && Time.GetTicksMsec() >= _focusFrom)
            {
                Flow?.FocusLost();
            }
        }

        /// <summary>Advance the UI by <paramref name="delta"/> seconds and redraw what changed.</summary>
        public void Refresh(double delta)
        {
            var flow = Flow;
            if (flow == null)
            {
                return;
            }
            flow.Tick(delta);
            var game = flow.Game;
            _overlay.Choose(Settings.ReduceFlash, game.Dying); // on: at once; off: from the next sequence
            // main.js animateDeath: the death sequence does not run behind an overlay, except after a game over, where
            // the overlay runs on its own clock (the world passes dt = 0 to Game.Update once the run is finished).
            var frame = _overlay.Tick(flow.BlocksPlay && !game.Finished ? 0 : delta, game.Dying, game.DeathTime, game.GameOver, game.Burning);
            var play = flow.BlocksPlay ? 0 : delta;
            var alarm = AlarmRuns?.Invoke() == true;
            var heat = _heat.Tick(flow.BlocksPlay && !game.Finished ? 0 : delta, game.HeatAt != null && !game.Finished,
                game.Burning ? frame.Elapsed : -1, Settings.ReduceFlash);
            var violated = _violation.Tick(play, Settings.ReduceFlash, game.Dying, !alarm || _blink.Settled);
            if (Storm is { } storm && (_stormShown ?? game.StormPhase) is { } phase)
            {
                // In the van the question is open and the storm moves away; else a dialog stops it like the rest of the play.
                var goes = phase != "near" || !flow.BlocksPlay || _stormShown != null;
                var waits = StormShow.Waits(violated, heat, frame.Elapsed >= 0 || game.Dying, alarm)
                    || storm.Light <= 0 && SkyWaits?.Invoke() == true; // never one that is lit: it would hold itself
                storm.Tick(goes ? delta : 0, phase, Settings.ReduceFlash, waits);
                Audio.Storm(storm, flow.WeatherHushed || phase == "near" && flow.BlocksPlay, delta);
            }
            Audio.Ash(game.Weather?.Id == World.WeatherLook.AshId && !flow.WeatherHushed, !game.WeatherStopped, delta);
            _flash.Show(frame, violated, heat, Storm?.Dark ?? 0);
            AlarmBright = _blink.Tick(Time.GetTicksMsec() / 1000.0, play > 0 && _violation.Level > 0, Settings.ReduceFlash, game.Dying);
            if (frame.Thud)
            {
                Audio.Play("thud");
            }
            var listener = Listener?.Invoke();
            if (listener is { } l && flow.Dialog != Dialog.Start) // main.js: the hum and buzz start with Start
            {
                Audio.UpdateListener(l.X, l.Z, l.RightX, l.RightZ, delta);
            }
            Audio.Weather(listener is { } at ? (at.X, at.Z) : null, game.WeatherStopped, flow.WeatherHushed, delta, Mood?.Voice.Coming == true);
            if (listener is { } feet)
            {
                Mood?.Speak(feet.X, feet.Z, flow.BlocksPlay, delta);
                Audio.Steps(feet.X, feet.Z, game.Elevation, Ankles?.Invoke(), Storm?.Wet ?? 0, !flow.BlocksPlay && !game.Dying && !game.Finished, delta);
            }
            if (Mood is { } mood)
            {
                Audio.Speak(mood.Voice);
            }
            _aim.Show(Aim?.Invoke() is { } a ? AimModel.Of(game, flow.BlocksPlay, a.Hit, a.Screen, a.X, a.Z) : AimModel.Hidden);
            _message.Show(flow.MessageShown);
            var finder = flow.Dialog == Dialog.None && !game.Finished && !game.Dying;
            if (!finder)
            {
                ViewfinderHidden?.Invoke();
            }
            _viewfinder.Show(finder ? Viewfinder?.Invoke() : null, ViewfinderModel.OnlyDifferences(game), HeatPicture?.Invoke()); // main.js:789
            var inPlay = flow.Dialog != Dialog.Start;
            _hud.Visible = inPlay && flow.Dialog != Dialog.Report; // main.js hides the HUD with the report
            _tasks.Visible = inPlay && flow.TaskPanelOn && !game.Finished; // and the task panel on finished
            if (inPlay)
            {
                _hud.Show(HudModel.Of(game, LastUpdate?.Invoke(), HudFormat.RunLabel(flow.Seed, flow.Release)));
                _hud.Guide.Show(_tasks.Visible ? Array.Empty<GuideLabel>() : flow.GuideMarks);
                if (_tasks.Visible)
                {
                    var position = listener is { } p ? new FloorPoint(p.X, p.Z) : null;
                    _tasks.Show(flow.TaskPanelNow(position), flow);
                }
            }
            ShowDialog(flow);
        }

        private void ShowDialog(UiFlow flow)
        {
            var dialog = flow.Dialog;
            _backdrop.Visible = dialog != Dialog.None;
            if (dialog == Dialog.Scada && _shown == Dialog.Scada)
            {
                _scada.Show(Scada.Model(flow.Game), AlarmBright, !flow.Game.Started);
            }
            if (dialog == Dialog.Pause && _shown == Dialog.Pause)
            {
                _pause.ShowConfirm(flow.PauseConfirm);
            }
            if (dialog == Dialog.Question && flow.Question is { } q)
            {
                var key = $"{q.Question}|{q.Answered}";
                if (key != _questionKey)
                {
                    _questionKey = key;
                    _question.Show(q);
                }
            }
            else
            {
                _questionKey = "";
            }
            if (dialog == _shown)
            {
                return;
            }
            _shown = dialog;
            // Dark over the scene; behind the start screen plain gray, as there is no run to see yet.
            _backdrop.Color = dialog == Dialog.Start ? UiTheme.Ink("raised") : UiTheme.Token("panel", UiTheme.Backdrop);
            foreach (var d in Dialogs)
            {
                if (d != dialog)
                {
                    PanelOf(d).Visible = false;
                }
            }
            switch (dialog)
            {
                case Dialog.Start:
                    _start.Show(flow.StartNow, Settings, Comfort);
                    break;
                case Dialog.Inventory:
                    _inventory.Show(flow.Inventory);
                    break;
                case Dialog.Summary when flow.Summary != null:
                    _summary.Show(flow.Summary);
                    break;
                case Dialog.Report when flow.Report != null:
                    _report.Show(flow.Report);
                    break;
                case Dialog.Pause:
                    _pause.Show(flow.PauseNow, Settings, Comfort);
                    break;
                case Dialog.Scada:
                    _scada.Reset();
                    _scada.Show(Scada.Model(flow.Game), true, !flow.Game.Started);
                    break;
            }
        }

        /// <summary>A UI key (<see cref="UiFlow.Command"/>; M switches the sound here); true when the key was used.</summary>
        public bool Command(UiKey key, int number = 0)
        {
            var flow = Flow;
            if (flow == null)
            {
                return false;
            }
            if (key == UiKey.Mute)
            {
                if (!flow.SwitchKeys)
                {
                    return false; // the start screen has its own sound switch
                }
                Audio.SetMuted(!Audio.Muted);
                _pause.Options?.ShowSound(!Audio.Muted);
                flow.Say(Audio.Muted ? "Sound off (M)." : "Sound on (M).");
                return true;
            }
            return flow.Command(key, number);
        }

        /// <summary>Shows in the open options that F11 or the desktop switched full screen.</summary>
        public void ShowFullScreen(bool on)
        {
            _start.Options?.ShowFullScreen(on);
            _pause.Options?.ShowFullScreen(on);
        }

        private void OnOption(string key, bool on)
        {
            switch (key)
            {
                case "sound":
                    Audio.SetMuted(!on);
                    break;
                case OptionsBox.FirstPerson:
                    Settings.View = on ? ViewMode.First : ViewMode.Third;
                    ViewChosen?.Invoke(Settings.View);
                    break;
                case var quality when quality.StartsWith(OptionsBox.Quality, StringComparison.Ordinal):
                    Settings.Quality = GraphicsQuality.Parse(quality[OptionsBox.Quality.Length..]);
                    DisplayChosen?.Invoke();
                    QualityChosen?.Invoke(Settings.Quality);
                    break;
                case OptionsBox.FullScreen:
                    Settings.FullScreen = on;
                    FullScreenChosen?.Invoke(on);
                    break;
                case var resolution when resolution.StartsWith(OptionsBox.Resolution, StringComparison.Ordinal):
                    Settings.Resolution = Enum.Parse<PictureResolution>(resolution[OptionsBox.Resolution.Length..]);
                    DisplayChosen?.Invoke();
                    break;
                case "guide":
                    Flow?.SetGuide(on);
                    break;
                case OptionsBox.RemoteMouse:
                    Settings.RemoteMouse = on;
                    RemoteMouseChosen?.Invoke(on);
                    break;
                case OptionsBox.DarkEdges when Comfort != null:
                    Comfort.Vignette = on;
                    break;
                case OptionsBox.Vibration when Comfort != null:
                    Comfort.Vibration = on;
                    break;
                case var turn when turn.StartsWith(OptionsBox.Turn, StringComparison.Ordinal) && Comfort != null:
                    Comfort.SnapDegrees = int.Parse(turn[OptionsBox.Turn.Length..], System.Globalization.CultureInfo.InvariantCulture);
                    break;
                case "reduce-flash":
                    Settings.ReduceFlash = on;
                    break;
            }
        }

        public override void _ExitTree() => Flow?.Dispose();
    }
}
