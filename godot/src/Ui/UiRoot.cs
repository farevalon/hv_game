#nullable enable

using System;
using Godot;
using HvGame.Audio;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// The UI of a run (T-299, T-300): every panel of version 3 over the world, drawn from <see cref="UiFlow"/> and
    /// the rules, plus the electrocution overlays and the <see cref="AudioDirector"/>. The world integrates through a
    /// small interface: <see cref="Attach"/> with the run's <see cref="Game"/>, <see cref="LastUpdate"/> and
    /// <see cref="Listener"/> for the HUD and the ambient sound, <see cref="BlocksPlay"/> to pass dt = 0 to
    /// <c>Game.Update</c> and ignore play keys while a dialog is open, <see cref="OpenScada"/> when E hits the kiosk's
    /// screen, and <see cref="RunRequested"/> for a restart or a typed seed.
    /// UI keys handled here: I, Esc, M, T, 1-4 (answers), E (closes SCADA); buttons take Enter when focused.
    /// The root fills its parent Control (the screen today, a SubViewport on a VR quad later).
    /// </summary>
    public partial class UiRoot : Control
    {
        private static readonly Dialog[] Dialogs =
        {
            Dialog.Start, Dialog.Inventory, Dialog.Question, Dialog.Scada, Dialog.Summary, Dialog.Report, Dialog.Pause,
        };

        private readonly HudPanel _hud = new HudPanel();
        private readonly MessageLine _message = new MessageLine();
        private readonly TaskSidebar _tasks = new TaskSidebar();
        private readonly StartScreen _start = new StartScreen();
        private readonly InventoryPanel _inventory = new InventoryPanel();
        private readonly QuestionPanel _question = new QuestionPanel();
        private readonly ScadaPanel _scada = new ScadaPanel();
        private readonly SummaryPanel _summary = new SummaryPanel();
        private readonly ReportPanel _report = new ReportPanel();
        private readonly PausePanel _pause = new PausePanel();
        private readonly FlashOverlay _flash = new FlashOverlay();
        private readonly ElectrocutionOverlay _overlay = new ElectrocutionOverlay();
        private Dialog? _shown;
        private string _questionKey = "";
        private double _time;

        /// <summary>The UI, filling its parent.</summary>
        public UiRoot()
        {
            Name = "UiRoot";
            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            foreach (var layer in UiLayers.Order) // back to front: the flash and black fade lie under every panel
            {
                AddChild(LayerOf(layer));
            }
            AddChild(Audio);
            _start.StartPressed += () => Flow?.Start();
            _start.SeedEntered += seed => RunRequested?.Invoke(seed);
            _start.OptionChanged += OnOption;
            _inventory.Picked += id =>
            {
                Flow?.PickItem(id);
                Audio.Play("click");
                _shown = null; // redraw the cards
            };
            _inventory.Closed += () => Flow?.ToggleInventory();
            _question.Answered += i => Flow?.AnswerQuestion(i);
            _question.Continued += () => Flow?.ContinueQuestion();
            _scada.Closed += () => Flow?.ToggleScada();
            _summary.Continued += () => Flow?.ContinueSummary();
            _report.Restart += () => Flow?.Restart();
            _report.NewRoute += () => Flow?.NewRoute();
            _pause.Resume += () => Flow?.Escape();
            _pause.Restart += () => Flow?.Restart();
            _pause.NewRoute += () => Flow?.NewRoute();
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

        /// <summary>A dialog is open: the world passes dt = 0 to <c>Game.Update</c> and ignores movement and play keys.</summary>
        public bool BlocksPlay => Flow?.BlocksPlay ?? true;

        /// <summary>A new run: the same seed (restart, or a typed seed) or null for a new random one.</summary>
        public event Action<long?>? RunRequested;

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
            UiLayer.TaskPanel => _tasks,
            UiLayer.Hud => _hud,
            UiLayer.MessageLine => _message,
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

        /// <summary>The task panel.</summary>
        public TaskSidebar Tasks => _tasks;

        /// <summary>The flash and death fade.</summary>
        public FlashOverlay Flash => _flash;

        /// <summary>Start the UI for a run of <paramref name="game"/> (the start screen opens).</summary>
        public void Attach(Game game, long seed, string? release, UserSettings settings)
        {
            Flow?.Dispose();
            Settings = settings;
            Flow = new UiFlow(game, seed, release, settings);
            Flow.RunRequested += s => RunRequested?.Invoke(s);
            Audio.Attach(game, settings);
            _overlay.Reset();
            _overlay.Reduced = settings.ReduceFlash;
            _shown = null;
            _scada.Reset();
            Refresh(0);
        }

        /// <summary>E on the kiosk's SCADA screen: open the full view.</summary>
        public void OpenScada() => Flow?.ToggleScada();

        public override void _Process(double delta) => Refresh(delta);

        /// <summary>Advance the UI by <paramref name="delta"/> seconds and redraw what changed.</summary>
        public void Refresh(double delta)
        {
            var flow = Flow;
            if (flow == null)
            {
                return;
            }
            _time += delta;
            flow.Tick(delta);
            var game = flow.Game;
            // "Reduce flashing" is read when a sequence starts, so a change mid-flash never switches style.
            if (!game.Dying)
            {
                _overlay.Reduced = Settings.ReduceFlash;
            }
            // main.js animateDeath: the death sequence does not run behind an overlay, except after a game over, where
            // the overlay runs on its own clock (the world passes dt = 0 to Game.Update once the run is finished).
            var frame = _overlay.Tick(flow.BlocksPlay && !game.Finished ? 0 : delta, game.Dying, game.DeathTime, game.GameOver);
            _flash.Show(frame);
            if (frame.Thud)
            {
                Audio.Play("thud");
            }
            var listener = Listener?.Invoke();
            if (listener is { } l)
            {
                Audio.UpdateListener(l.X, l.Z, l.RightX, l.RightZ, delta);
            }
            _message.Show(flow.Messages.Current);
            var inPlay = flow.Dialog != Dialog.Start;
            _hud.Visible = inPlay && flow.Dialog != Dialog.Report; // main.js hides the HUD with the report
            _tasks.Visible = inPlay && flow.TaskPanelOn && !game.Finished; // and the task panel on finished
            if (inPlay)
            {
                _hud.Show(HudModel.Of(game, LastUpdate?.Invoke(), HudFormat.RunLabel(flow.Seed, flow.Release)));
                if (_tasks.Visible)
                {
                    var position = listener is { } p ? new FloorPoint(p.X, p.Z) : null;
                    _tasks.Show(flow.TaskPanelNow(position));
                }
            }
            ShowDialog(flow);
        }

        private void ShowDialog(UiFlow flow)
        {
            var dialog = flow.Dialog;
            if (dialog == Dialog.Scada && _shown == Dialog.Scada)
            {
                _scada.Show(flow.ScadaNow, Math.Floor(_time * 4) % 2 == 0); // active alarms blink at most twice a second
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
                    _start.Show(flow.StartNow, Settings);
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
                    _pause.Show(flow.PauseNow);
                    break;
                case Dialog.Scada:
                    _scada.Reset();
                    _scada.Show(flow.ScadaNow, true);
                    break;
            }
        }

        public override void _UnhandledInput(InputEvent @event)
        {
            if (Flow == null || @event is not InputEventKey { Pressed: true, Echo: false } key)
            {
                return;
            }
            if (HandleKey(key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode))
            {
                GetViewport().SetInputAsHandled();
            }
        }

        /// <summary>The UI keys of main.js; true when the key was used.</summary>
        public bool HandleKey(Key key)
        {
            var flow = Flow;
            if (flow == null)
            {
                return false;
            }
            if (flow.Dialog == Dialog.Question && key >= Key.Key1 && key <= Key.Key4)
            {
                flow.AnswerKey((int)(key - Key.Key1) + 1);
                return true;
            }
            switch (key)
            {
                case Key.Escape:
                    flow.Escape();
                    return true;
                case Key.M when flow.Dialog != Dialog.Start:
                    Audio.SetMuted(!Audio.Muted);
                    flow.Say(Audio.Muted ? "Sound off (M)." : "Sound on (M).");
                    return true;
                case Key.T when flow.Dialog != Dialog.Start:
                    flow.ToggleTaskPanel();
                    flow.Say(flow.TaskPanelOn ? "Task panel on (T)." : "Task panel off (T).");
                    return true;
                case Key.I when !flow.Game.Dying && (flow.Dialog == Dialog.None || flow.Dialog == Dialog.Inventory):
                    flow.ToggleInventory();
                    return true;
                case Key.E when flow.Dialog == Dialog.Scada:
                    flow.ToggleScada();
                    return true;
                default:
                    return false;
            }
        }

        private void OnOption(string key, bool on)
        {
            switch (key)
            {
                case "sound":
                    Audio.SetMuted(!on);
                    break;
                case "guide":
                    Flow?.SetGuide(on);
                    break;
                case "reduce-flash":
                    Settings.ReduceFlash = on;
                    break;
            }
        }

        public override void _ExitTree() => Flow?.Dispose();
    }
}
