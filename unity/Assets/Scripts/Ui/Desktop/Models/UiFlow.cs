#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>A key of the panels.</summary>
    public enum UiKey
    {
        /// <summary>Esc: pause and help, or close the inventory, the SCADA view or the pause screen.</summary>
        Pause,

        /// <summary>I: the inventory.</summary>
        Inventory,

        /// <summary>T: the task panel on or off.</summary>
        TaskPanel,

        /// <summary>E while a dialog is open (closes the SCADA view).</summary>
        Interact,

        /// <summary>1-4 while a dialog is open: the number (answers a question).</summary>
        Number,
    }

    /// <summary>The panels of the desktop version; at most one dialog is open at a time.</summary>
    public enum Dialog
    {
        /// <summary>No dialog: play.</summary>
        None,

        /// <summary>Inventory (I).</summary>
        Inventory,

        /// <summary>A question of a <c>choose</c> step.</summary>
        Question,

        /// <summary>The kiosk's SCADA screen full view (E on the screen; Esc or E closes).</summary>
        Scada,

        /// <summary>The case summary after <c>caseDone</c>.</summary>
        Summary,

        /// <summary>The final report after <c>finished</c>.</summary>
        Report,

        /// <summary>Pause and help (Esc).</summary>
        Pause,
    }

    /// <summary>
    /// The UI's state for one run (T-299): which dialog is open, the message line, the open question, the summary and
    /// report, the task panel and Guide-me switches, from the rules' events (<c>Game.Emitted</c>) and the player's keys,
    /// as main.js and ui.js do. All game changes go through the rules (<c>ToggleItem</c>, <c>Answer</c>,
    /// <c>CloseQuestion</c>, <c>NextCase</c>); nothing here decides a rule. Pure: the Unity
    /// <c>DesktopUi</c> draws it and forwards keys, and tests drive it with a real <see cref="RulesGame"/>.
    /// </summary>
    public sealed class UiFlow : IDisposable
    {
        /// <summary>ui.js: the summary shows 0.9 s after <c>caseDone</c> (the success message first).</summary>
        public const double SummaryDelaySeconds = 0.9;

        /// <summary>main.js: after a route time-out the report shows 2.5 s after <c>finished</c> (the message first).</summary>
        public const double TimeUpReportDelaySeconds = 2.5;

        /// <summary>
        /// main.js: after the last electrocution the report shows <c>DEATH_SECONDS</c> + 0.3 s after <c>finished</c>,
        /// so the sequence plays and fades to black first (the length from the rules, never a copy).
        /// </summary>
        public static double GameOverReportDelaySeconds => RulesGame.DeathSeconds + 0.3;

        /// <summary>
        /// How long the buttons that end the run are ignored after they appear (report, confirmation): longer than a
        /// double-click (500 ms), whose second click would otherwise hit a button nobody has seen.
        /// </summary>
        public const double GuardSeconds = 0.6;

        private readonly RulesGame _game;
        private double _guard;
        private bool _wasActive = true;
        private readonly UserSettings _settings;
        private ChooseStep? _question;
        private string _heading = "Question";
        private int? _picked;
        private AnswerResult? _answer;
        private (Case Kase, CaseResult Result)? _pendingSummary;
        private double _summaryDelay;
        private HvGame.Rules.Report? _pendingReport;
        private double _reportDelay;

        /// <summary>The flow of <paramref name="game"/>, in play (the start screen is a scene of its own); <paramref name="runLabel"/> names the run.</summary>
        public UiFlow(RulesGame game, string runLabel, UserSettings settings, bool listen = true)
        {
            _game = game ?? throw new ArgumentNullException(nameof(game));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            RunLabel = runLabel ?? throw new ArgumentNullException(nameof(runLabel));
            TaskPanelOn = settings.TaskPanel;
            Guide = settings.Guide;
            if (listen)
            {
                _game.Emitted += Handle;
            }
            Say(game.FreeOrder
                ? "Choose your first station: go there, aim at it and press E. Watch the distance meter (top right)."
                : "Follow the yellow line to station 1. Watch the distance meter (top right).", "info", 6); // main.js ui.start
        }

        /// <summary>The run's rules.</summary>
        public RulesGame Game => _game;

        /// <summary>"seed 42, release v2.0".</summary>
        public string RunLabel { get; }

        /// <summary>The open dialog.</summary>
        public Dialog Dialog { get; private set; }

        /// <summary>The message line (the only place a rules <c>say</c> shows).</summary>
        public MessageLog Messages { get; } = new MessageLog(timeToRead: true);

        /// <summary>The message on screen, or null: main.js hides the message line with the HUD when the report opens.</summary>
        public Message? MessageShown => Dialog == Dialog.Report ? null : Messages.Current;

        /// <summary>The confirmation open on the pause screen.</summary>
        public PauseConfirm PauseConfirm { get; private set; }

        /// <summary>The task panel is shown (T toggles; stored).</summary>
        public bool TaskPanelOn { get; private set; }

        /// <summary>Guide me: numbers on the route and markers above the stations (stored).</summary>
        public bool Guide { get; private set; }

        /// <summary>The summary shown, or null.</summary>
        public SummaryModel? Summary { get; private set; }

        /// <summary>The report once the run ended, or null.</summary>
        public ReportModel? Report { get; private set; }

        /// <summary>
        /// True while a dialog is open. main.js: <c>running = started &amp;&amp; !ui.open</c>: the world then passes dt = 0 to
        /// <c>Game.Update</c> (clocks and the death sequence stop behind an overlay) and ignores movement and play keys.
        /// The rules' own <c>Paused</c> (question, summary) is left to the rules.
        /// </summary>
        public bool BlocksPlay => Dialog != Dialog.None;

        /// <summary>
        /// Another number whenever the player sees something else to press: another dialog, the explanation instead of the answers, a confirmation instead of
        /// the pause screen's buttons. Not after a pick in the inventory. 0 in play (T-546).
        /// </summary>
        public int Page => ((int)Dialog * 8) + (_answer != null ? 4 : 0) + (int)PauseConfirm;

        /// <summary>No sound of the weather (T-471): in a pause and behind the report. Behind the other dialogs it goes on.</summary>
        public bool WeatherHushed => Dialog is Dialog.Pause or Dialog.Report;

        /// <summary>Raised when the player asks for a new run: same seed (restart) or a new one (null).</summary>
        public event Action<long?>? RunRequested;

        /// <summary>Raised when the player quits the game.</summary>
        public event Action? QuitRequested;

        /// <summary>The question card now, or null when no question is open.</summary>
        public QuestionModel? Question => _question == null ? null : QuestionModel.Of(_question, _picked, _answer, _heading);

        /// <summary>The inventory now.</summary>
        public InventoryModel Inventory => InventoryModel.Of(_game);

        /// <summary>The task panel now (with Guide-me numbers when on); <paramref name="position"/> adds the hint.</summary>
        public TaskPanelView TaskPanelNow(FloorPoint? position = null) =>
            TaskPanelView.Of(TaskPanel.Model(_game, position, Guide), Wording.InHeadset && TaskPanelView.ToolDoesTheStep(_game));

        /// <summary>The Guide-me labels of the stations (for the world's markers); empty when Guide me is off.</summary>
        public IReadOnlyList<GuideLabel> GuideLabels => Guide ? TaskPanel.GuideLabels(_game) : new List<GuideLabel>();

        /// <summary>
        /// The labels of the markers in the scene: <see cref="GuideLabels"/> until the run ends (main.js).
        /// </summary>
        public IReadOnlyList<GuideLabel> GuideMarks =>
            Guide && !_game.Finished ? GuideLabels : Array.Empty<GuideLabel>();

        /// <summary>The "!" over the van while a thunderstorm stops the work (T-450), with and without Guide me; else null.</summary>
        public GuideLabel? StormMark => _game.StormGoal == null ? null : TaskPanel.Model(_game).Storm?.Guide;

        /// <summary>The SCADA view now.</summary>
        public ScadaView ScadaNow => ScadaView.Of(Scada.Model(_game), !_game.Started);

        /// <summary>The pause screen now.</summary>
        public PauseModel PauseNow => PauseModel.Of(_game, RunLabel);

        /// <summary>
        /// T and M switch the task panel and the sound: not during a question or once the run is
        /// finished (main.js keydown).
        /// </summary>
        public bool SwitchKeys => Dialog != Dialog.Question && !_game.Finished;

        /// <summary>The run has finished and the report waits for its delay (<see cref="GameOverReportDelaySeconds"/>, <see cref="TimeUpReportDelaySeconds"/>).</summary>
        public bool ReportPending => _pendingReport != null;

        /// <summary>Count down the message line, the summary delay and the report delay.</summary>
        public void Tick(double dt)
        {
            if (!Wording.InHeadset || Dialog == Dialog.None)
            {
                Messages.Tick(dt); // in a headset a dialog hides the message, so its time waits (T-536)
            }
            _guard = Math.Max(0, _guard - Math.Max(0, dt));
            if (_pendingReport is { } report)
            {
                _reportDelay -= Math.Max(0, dt);
                if (_reportDelay <= 0)
                {
                    ShowReport(report);
                }
            }
            if (_pendingSummary is { } pending)
            {
                _summaryDelay -= Math.Max(0, dt);
                if (_summaryDelay <= 0 && (Dialog == Dialog.None || Dialog == Dialog.Question))
                {
                    _pendingSummary = null;
                    CloseQuestionIfOpen();
                    Summary = SummaryModel.Of(pending.Kase, pending.Result, _game.LastStation, _game.FreeOrder);
                    Open(Dialog.Summary);
                }
            }
        }

        /// <summary>I: open or close the inventory (only in play or from itself).</summary>
        public void ToggleInventory()
        {
            if (Dialog == Dialog.Inventory)
            {
                Open(Dialog.None);
            }
            else if (Dialog == Dialog.None && !_game.Finished && !_game.Dying)
            {
                Open(Dialog.Inventory);
            }
        }

        /// <summary>A card of the inventory was clicked: the rules equip or remove it.</summary>
        public void PickItem(string id)
        {
            if (Dialog == Dialog.Inventory)
            {
                _game.ToggleItem(id);
            }
        }

        /// <summary>E on the kiosk's screen opens the full view; E or Esc closes it.</summary>
        public void ToggleScada()
        {
            if (Dialog == Dialog.Scada)
            {
                Open(Dialog.None);
            }
            else if (Dialog == Dialog.None && !_game.Finished)
            {
                Open(Dialog.Scada);
            }
        }

        /// <summary>Answer the open question with option <paramref name="index"/> (once).</summary>
        public void AnswerQuestion(int index)
        {
            if (Dialog != Dialog.Question || _question == null || _answer != null || index < 0 || index >= _question.Options.Count)
            {
                return;
            }
            _picked = index;
            _answer = _game.Answer(index);
        }

        /// <summary>1-4 while a question is open: the option of the key, if any.</summary>
        public void AnswerKey(int number)
        {
            if (_question != null && QuestionModel.IndexOfKey(number, _question.Options.Count) is { } index)
            {
                AnswerQuestion(index);
            }
        }

        /// <summary>Continue after the answer: the rules close the question and move on.</summary>
        public void ContinueQuestion()
        {
            if (Dialog == Dialog.Question && _answer != null)
            {
                CloseQuestionIfOpen();
                Open(Dialog.None);
            }
        }

        /// <summary>Continue on the summary: the rules start the next case (or end the run).</summary>
        public void ContinueSummary()
        {
            if (Dialog != Dialog.Summary)
            {
                return;
            }
            Summary = null;
            Open(Dialog.None);
            if (Wording.InHeadset && _game.Kase is { } over)
            {
                Messages.Drop(m => MessageAge.AfterStation(m, over));
            }
            _game.NextCase();
        }

        /// <summary>Esc: closes inventory and SCADA, cancels an open confirmation, opens or closes the pause screen.</summary>
        public void Escape()
        {
            switch (Dialog)
            {
                case Dialog.Inventory:
                case Dialog.Scada:
                    Open(Dialog.None);
                    break;
                case Dialog.Pause when PauseConfirm != PauseConfirm.None:
                    CancelPause(); // ui.js pauseEscape: the confirmation first, then the screen
                    break;
                case Dialog.Pause:
                    Open(Dialog.None);
                    break;
                case Dialog.None when !_game.Finished:
                    Open(Dialog.Pause);
                    break;
            }
        }

        /// <summary>A button of the pause screen that would lose the run: ask first.</summary>
        public void AskPause(PauseConfirm confirm)
        {
            if (Dialog == Dialog.Pause)
            {
                PauseConfirm = confirm;
                _guard = GuardSeconds; // "Yes" appears where the pressed button was
            }
        }

        /// <summary>Cancel: back to the pause screen's buttons.</summary>
        public void CancelPause() => PauseConfirm = PauseConfirm.None;

        /// <summary>Yes: do what the open confirmation asks (not within <see cref="GuardSeconds"/> of asking).</summary>
        public void ConfirmPause()
        {
            if (_guard > 0)
            {
                return;
            }
            switch (PauseConfirm)
            {
                case PauseConfirm.Restart:
                    Restart();
                    break;
                case PauseConfirm.NewRoute:
                    NewRoute();
                    break;
                case PauseConfirm.Quit:
                    Quit();
                    break;
            }
        }

        /// <summary>
        /// The window lost the focus: play pauses (T-369), as main.js pauses when the browser takes the pointer lock. An
        /// open dialog stays, and coming back does not resume by itself.
        /// </summary>
        public void FocusLost()
        {
            if (Dialog == Dialog.None && !_game.Finished)
            {
                Open(Dialog.Pause);
            }
        }

        /// <summary>
        /// Each frame: whether the player is in play (<c>FirstPersonPlayer.Active</c>). When that stops without a dialog, e.g.
        /// because the system took the pointer away, keys and clocks stand still, so the pause screen opens and says so (version
        /// 2's pause screen does the same). Only the change counts: after Resume the player is back a frame later.
        /// </summary>
        public void WatchPlay(bool active)
        {
            if (Dialog != Dialog.None)
            {
                return;
            }
            if (_wasActive && !active)
            {
                FocusLost();
            }
            _wasActive = active;
        }

        /// <summary>
        /// A key of the actions asset, as main.js's keydown:
        /// Esc closes inventory, SCADA or pause, or pauses; I opens or closes the inventory (not while dying or
        /// finished); T switches the task panel and says so; E closes the SCADA view; 1-4 answer the open question.
        /// M belongs to the sound (<c>AudioDirector</c>). Returns true when the key was used.
        /// </summary>
        public bool Command(UiKey key, int number = 0)
        {
            switch (key)
            {
                case UiKey.Number when Dialog == Dialog.Question:
                    AnswerKey(number);
                    return true;
                case UiKey.Pause:
                    Escape();
                    return true;
                case UiKey.TaskPanel when SwitchKeys:
                    ToggleTaskPanel();
                    Say(TaskPanelOn ? "Task panel on (T)." : "Task panel off (T).");
                    return true;
                case UiKey.Inventory when Dialog == Dialog.None || Dialog == Dialog.Inventory:
                    var open = Dialog;
                    ToggleInventory();
                    return Dialog != open;
                case UiKey.Interact when Dialog == Dialog.Scada:
                    ToggleScada();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>T: show or hide the task panel (stored).</summary>
        public void ToggleTaskPanel() => TaskPanelOn = _settings.ToggleTaskPanel();

        /// <summary>Guide me on or off (stored).</summary>
        public void SetGuide(bool on)
        {
            _settings.Guide = on;
            Guide = on;
        }

        /// <summary>Restart this route (same seed) from the pause screen or the report.</summary>
        public void Restart()
        {
            if (!Guarded)
            {
                RunRequested?.Invoke(_game.Seed);
            }
        }

        /// <summary>A new random route.</summary>
        public void NewRoute()
        {
            if (!Guarded)
            {
                RunRequested?.Invoke(null);
            }
        }

        /// <summary>Quit the game (the report at once, the pause screen after its confirmation).</summary>
        public void Quit()
        {
            if (!Guarded)
            {
                QuitRequested?.Invoke();
            }
        }

        /// <summary>The report has just opened: a double press on the last summary must not leave it unread.</summary>
        private bool Guarded => Dialog == Dialog.Report && _guard > 0;

        /// <summary>Say something on the message line from the UI (e.g. "Sound off (M).").</summary>
        public void Say(string text, string kind = "info", double seconds = 2) =>
            Messages.Add(text, kind, seconds, StationNumber());

        /// <inheritdoc/>
        public void Dispose() => _game.Emitted -= Handle;

        private string? _cause; // of the last accident, until it is said again after the respawn (headset)
        private bool _again;

        /// <summary>Takes in an event of the run; needed only without <c>listen</c>.</summary>
        public void Handle(GameEvent e)
        {
            switch (e.Name)
            {
                case "say":
                    Messages.Add(e.Args[0] as string ?? "", e.Args.Count > 1 ? e.Args[1] as string : null,
                        e.Args.Count > 2 && e.Args[2] is double s ? s : (double?)null, StationNumber());
                    if (_again && _cause != null)
                    {
                        Messages.Before(_cause, "danger", FlashSchedule.DeathFadeSeconds); // it begins in the dark
                        _cause = null;
                    }
                    _again = false;
                    break;
                case "electrocuted" when Wording.InHeadset: // the view turns black over the rules' own message
                    var shock = e.Arg<ElectrocutionInfo>(0);
                    _cause = $"ELECTROCUTED ({shock.Voltage}): {shock.Text}";
                    break;
                case "burned" when Wording.InHeadset:
                    _cause = $"CLOTHES ON FIRE: {e.Arg<BurnInfo>(0).Text}";
                    break;
                case "respawn": // the rules' next message says where the player is now
                    _again = true;
                    break;
                case "emergency": // the rules give no text here: main.js writes the alarm
                    var seconds = Math.Floor(e.Arg<double>(1) + 0.5).ToString(CultureInfo.InvariantCulture); // Math.round
                    Say($"{e.Arg<Emergency>(0).Alarm} Go to the control kiosk: {seconds} s.", "danger", 7);
                    break;
                case "held":
                    if (e.Args[0] is string held)
                    {
                        var slot = _game.ToolSlots.ToList().IndexOf(held) + 1;
                        Say($"In hand ({slot}): {_game.Items[held].Label}. X uses it, Q: next tool.");
                    }
                    break;
                case "question":
                    if (e.Args.Count > 0 && e.Args[0] is ChooseStep step)
                    {
                        _question = step;
                        _heading = Wording.InHeadset ? QuestionModel.HeadingOf(step, _game.Kase) : "Question";
                        _picked = null;
                        _answer = null;
                        Open(Dialog.Question);
                    }
                    break;
                case "caseDone":
                    _pendingSummary = (e.Arg<Case>(0), e.Arg<CaseResult>(1));
                    _summaryDelay = SummaryDelaySeconds;
                    break;
                case "finished":
                    _pendingSummary = null;
                    _question = null;
                    Messages.Freeze();
                    Summary = null;
                    var report = e.Arg<HvGame.Rules.Report>(0);
                    // main.js: let the last electrocution play and fade out, or show the time-out message, first.
                    var delay = report.GameOver ? GameOverReportDelaySeconds : report.TimeUp ? TimeUpReportDelaySeconds : 0;
                    if (delay > 0)
                    {
                        _pendingReport = report;
                        _reportDelay = delay;
                        if (Dialog == Dialog.Question || Dialog == Dialog.Summary)
                        {
                            Open(Dialog.None);
                        }
                    }
                    else
                    {
                        ShowReport(report);
                    }
                    break;
            }
        }

        private void ShowReport(HvGame.Rules.Report report)
        {
            _pendingReport = null;
            Report = ReportModel.Of(report, RunLabel, accidents: true, RunChoice.Conditions(_game));
            Open(Dialog.Report);
        }

        private void CloseQuestionIfOpen()
        {
            if (_question != null && _answer != null)
            {
                _question = null;
                _picked = null;
                _answer = null;
                if (Wording.InHeadset && _game.Kase is { } kase)
                {
                    Messages.Drop(m => MessageAge.AfterQuestion(m, kase, _game.StepIndex));
                }
                _game.CloseQuestion();
            }
        }

        // What was worn and said when the inventory opened. A message said since then is about what the player just did there.
        private List<string> _worn = new List<string>();
        private Message? _said;

        private void Open(Dialog dialog)
        {
            if (Wording.InHeadset && Dialog == Dialog.Inventory && ReferenceEquals(Messages.Log.FirstOrDefault(), _said))
            {
                var changed = _worn.Except(_game.Equipped).Concat(_game.Equipped.Except(_worn)).ToList();
                Messages.Drop(m => MessageAge.AfterInventory(m, _game, changed));
            }
            if (dialog == Dialog.Inventory)
            {
                (_worn, _said) = (_game.Equipped.ToList(), Messages.Log.FirstOrDefault());
            }
            Dialog = dialog;
            PauseConfirm = PauseConfirm.None;
            _guard = dialog == Dialog.Report ? GuardSeconds : 0;
        }

        // The number on the task panel; 0 in the emergency (the kiosk has none), while the player chooses and after the run.
        private int StationNumber() =>
            _game.Finished || !_game.Started || _game.InEmergency || _game.Kase == null ? 0 : _game.StationNumber(_game.CaseIndex);
    }
}
