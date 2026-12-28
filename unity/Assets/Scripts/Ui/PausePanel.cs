#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The pause screen (T-96, docs/unity-ui.md screen 15; ui.js <c>pause</c> on /play/ after T-241). Opens on the
    /// Player map's Pause action (Esc, gamepad Start) during play, or when the cursor lock is lost (WebGL: the browser
    /// releases it on Esc itself); not while dying, after the run or over another panel. While open play stops
    /// (<see cref="Open"/>: the clocks pause). It shows the run, the current task, goal and step with the stopped clocks
    /// (<see cref="PauseModel"/>), Resume, Restart this route and New random route (both behind a confirmation whose
    /// No is focused first; Yes reloads Boot with <see cref="RunOptions.QueryFor"/>), in the desktop player also Quit
    /// (asks the same way), the "Reduce flashing" checkbox
    /// (<see cref="ElectrocutionPanel.ReduceFlash"/>) and how to play (<see cref="HowToPlay.Controls"/>).
    /// Focus (decision 12): Resume first, Tab in reading order; Esc (UI Cancel, gamepad B) closes the confirmation, or
    /// else resumes, never in the frame that opened it. Styles in UI/Pause/Pause.uss. Registered in
    /// <see cref="GamePanelRegistry"/> (pause container), last, so it sees the other panels' state of the frame.
    /// </summary>
    public sealed class PausePanel : IGamePanel
    {
        private readonly PanelInput _input = new PanelInput();
        private GameRunner? _runner;
        private VisualElement? _root;
        private VisualElement? _actions;
        private VisualElement? _confirm;
        private Label? _run;
        private Label? _station;
        private Label? _title;
        private Label? _goal;
        private Label? _step;
        private Label? _progress;
        private Label? _clocks;
        private Label? _confirmText;
        private int _openedFrame = -1;
        private bool _cancelRequested;
        private bool _wasActive;
        private string? _confirmKind;
        private bool _openLogged;

        /// <summary>True while the pause screen is shown (play stops).</summary>
        public bool Open { get; private set; }

        /// <summary>True while the restart or new-route confirmation is shown.</summary>
        public bool Confirming => _confirmKind != null;

        /// <summary>The model shown (null before the first <see cref="Show"/>).</summary>
        public PauseModel? Shown { get; private set; }

        /// <summary>The overlay root (null before <see cref="Attach"/>).</summary>
        public VisualElement? Root => _root;

        /// <summary>Resume.</summary>
        public Button? ResumeButton { get; private set; }

        /// <summary>Restart this route (asks first).</summary>
        public Button? RestartButton { get; private set; }

        /// <summary>New random route (asks first).</summary>
        public Button? NewRouteButton { get; private set; }

        /// <summary>Quit (asks first); only in the desktop player, else null.</summary>
        public Button? QuitButton { get; private set; }

        /// <summary>The confirmation's Yes.</summary>
        public Button? YesButton { get; private set; }

        /// <summary>The confirmation's No (focused first: the safe answer).</summary>
        public Button? NoButton { get; private set; }

        /// <summary>The "Reduce flashing" checkbox.</summary>
        public Toggle? ReduceFlashToggle { get; private set; }

        /// <summary>The controls list's lines as text, in order.</summary>
        public IReadOnlyList<string> ControlTexts { get; private set; } = new List<string>();

        /// <summary>The query Boot was reloaded with by Yes (null until then).</summary>
        public string? ReloadQuery { get; private set; }

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = OverlayParts.Frame("pause", out var card);
            var head = OverlayParts.Box(card, "pause-head", "pause-head");
            OverlayParts.Text(head, "pause-heading", "overlay-title", "Paused");
            _run = OverlayParts.Text(head, "pause-run", "pause-run");
            var columns = OverlayParts.Box(card, "pause-columns", "pause-columns");

            var main = OverlayParts.Box(columns, "pause-main", "pause-main");
            _station = OverlayParts.Text(main, "pause-station", "pause-station");
            _title = OverlayParts.Text(main, "pause-title", "pause-title");
            _goal = OverlayParts.Text(main, "pause-goal", "pause-line");
            _step = OverlayParts.Text(main, "pause-step", "pause-line");
            _progress = OverlayParts.Text(main, "pause-progress", "pause-line");
            _clocks = OverlayParts.Text(main, "pause-clocks", "pause-line");
            _actions = OverlayParts.Box(main, "pause-actions", "pause-actions");
            ResumeButton = OverlayParts.Button(_actions, "pause-resume", "Resume", Resume);
            RestartButton = OverlayParts.Button(_actions, "pause-restart", "Restart this route", () => Ask("restart"));
            NewRouteButton = OverlayParts.Button(_actions, "pause-new", "New random route", () => Ask("new"));
            QuitButton = DesktopApp.IsDesktop
                ? OverlayParts.Button(_actions, "pause-quit", "Quit", () => Ask("quit"))
                : null;
            _confirm = OverlayParts.Box(main, "pause-confirm", "pause-confirm");
            _confirmText = OverlayParts.Text(_confirm, "pause-confirm-text", "pause-line");
            var answers = OverlayParts.Box(_confirm, "pause-confirm-answers", "pause-actions");
            NoButton = OverlayParts.Button(answers, "pause-confirm-no", "Cancel", CancelConfirm);
            YesButton = OverlayParts.Button(answers, "pause-confirm-yes", "Yes", ConfirmYes);
            OverlayParts.Show(_confirm, false);
            ReduceFlashToggle = new Toggle("Reduce flashing (one steady fade instead of flashes)") { name = "pause-reduce-flash" };
            ReduceFlashToggle.AddToClassList("pause-toggle");
            ReduceFlashToggle.RegisterValueChangedCallback(e => ElectrocutionPanel.ReduceFlash = e.newValue);
            main.Add(ReduceFlashToggle);

            var help = OverlayParts.Box(columns, "pause-help", "pause-help");
            OverlayParts.Text(help, "pause-help-heading", "pause-help-heading", "How to play");
            var lines = new List<string>();
            foreach (var control in DesktopApp.IsDesktop ? HowToPlay.Controls.Concat(DesktopApp.Controls) : HowToPlay.Controls)
            {
                var row = OverlayParts.Box(help, "", "pause-key-row");
                foreach (var key in control.Keys)
                {
                    OverlayParts.Text(row, "", "pause-key", key);
                }
                OverlayParts.Text(row, "", "pause-key-text", control.Text);
                lines.Add(control.ToString());
            }
            ControlTexts = lines;
            container.Add(_root); // add, never clear

            _input.On(runner.Player?.Actions?.Pause, OnPauseKey);
            _input.On(PanelInput.Ui(PanelInput.AssetOf(runner), "Cancel"), OnCancelKey);
            _wasActive = runner.Player != null && runner.Player.Active;
        }

        private void OnPauseKey()
        {
            if (!Open)
            {
                Show();
            }
        }

        // Esc: handled in Tick, and not in the frame the same Esc (Pause and Cancel share it) opened the screen.
        private void OnCancelKey()
        {
            if (Open && UnityEngine.Time.frameCount != _openedFrame)
            {
                _cancelRequested = true;
            }
        }

        /// <summary>Opens the pause screen; not while dying, after the run or over another panel. Returns <see cref="Open"/>.</summary>
        public bool Show()
        {
            var runner = _runner;
            var game = runner?.Game;
            if (Open || runner == null || game == null || _root == null || game.Dying || game.Finished || runner.Panels.AnyOpen)
            {
                return Open;
            }
            Open = true;
            _openedFrame = UnityEngine.Time.frameCount;
            _openLogged = false;
            _cancelRequested = false;
            _root.style.display = DisplayStyle.Flex;
            FirstPersonPlayer.ReleaseCursor();
            Render();
            ReduceFlashToggle?.SetValueWithoutNotify(ElectrocutionPanel.ReduceFlash);
            CancelConfirm();
            ResumeButton?.Focus(); // decision 12: the first actionable control
            return true;
        }

        /// <summary>The console line once the pause screen is laid out (T-269).</summary>
        public const string OpenPrefix = "[Pause] open resume=";

        /// <summary>The console line when Resume closes the pause screen (T-269).</summary>
        public const string ResumeLine = "[Pause] resume";

        /// <summary>
        /// The open line with the Resume button's centre as fractions of the panel (x from the left, y from the top,
        /// 0..1), so the WebGL play-through can click Resume at any canvas size (T-269); null while not laid out.
        /// </summary>
        public static string? OpenLine(UnityEngine.Rect button, UnityEngine.Rect panel)
        {
            if (!(panel.width > 0f) || !(panel.height > 0f) || !(button.width > 0f) || !(button.height > 0f))
            {
                return null; // NaN before the first layout, or hidden
            }
            var x = (button.center.x - panel.xMin) / panel.width;
            var y = (button.center.y - panel.yMin) / panel.height;
            return FormattableString.Invariant($"{OpenPrefix}{x:0.000},{y:0.000}");
        }

        /// <summary>
        /// Resume: closes the pause screen. A click on Resume also takes the pointer lock in WebGL (T-269: the plugin
        /// asks when <see cref="CursorLock.Want"/> turns true right after the click; main.js <c>resume</c> on /play/);
        /// a key (Enter, Esc) resumes unlocked with the "Click to look around" hint.
        /// </summary>
        public void Resume()
        {
            _cancelRequested = false;
            _confirmKind = null;
            if (!Open || _root == null)
            {
                return;
            }
            Open = false;
            _root.style.display = DisplayStyle.None;
            UnityEngine.Debug.Log(ResumeLine);
        }

        /// <summary>
        /// Asks before a restart (<c>restart</c>), a new random route (<c>new</c>) or the end of the program
        /// (<c>quit</c>); No is focused.
        /// </summary>
        public void Ask(string kind)
        {
            if (!Open || _confirmText == null || YesButton == null)
            {
                return;
            }
            _confirmKind = kind == "restart" || kind == "quit" ? kind : "new";
            (_confirmText.text, YesButton.text) = _confirmKind switch
            {
                "restart" => (PauseModel.RestartQuestion, "Yes, restart this route"),
                "quit" => (PauseModel.QuitQuestion, "Yes, quit"),
                _ => (PauseModel.NewRouteQuestion, "Yes, new random route"),
            };
            OverlayParts.Show(_actions, false);
            OverlayParts.Show(_confirm, true);
            NoButton?.Focus(); // the safe answer first
        }

        /// <summary>Closes the confirmation and focuses the button that asked.</summary>
        public void CancelConfirm()
        {
            var from = _confirmKind == "new" ? NewRouteButton : _confirmKind == "quit" ? QuitButton : RestartButton;
            var was = _confirmKind != null;
            _confirmKind = null;
            OverlayParts.Show(_confirm, false);
            OverlayParts.Show(_actions, true);
            if (was && Open)
            {
                from?.Focus();
            }
        }

        /// <summary>Yes: reloads Boot with the same seed (restart) or a new random seed (new route), or ends the program.</summary>
        public void ConfirmYes()
        {
            var runner = _runner;
            var game = runner?.Game;
            if (!Open || _confirmKind == null || runner == null || game == null)
            {
                return;
            }
            if (_confirmKind == "quit")
            {
                DesktopApp.Quit();
                return;
            }
            var options = runner.Run?.Options ?? new RunOptions(game.Seed, RunOptions.DefaultRelease, true, false);
            var seed = _confirmKind == "restart" ? game.Seed : RunOptions.NewSeed();
            ReloadQuery = options.QueryFor(seed);
            Resume();
            Boot.Reload(ReloadQuery);
        }

        private void Render()
        {
            var runner = _runner;
            var game = runner?.Game;
            if (runner == null || game == null || _run == null)
            {
                return;
            }
            var model = PauseModel.Of(game, RunText.Label(game.Seed, runner.Run?.Options));
            Shown = model;
            _run.text = model.Run;
            _station!.text = model.Station;
            _title!.text = model.Title;
            _goal!.text = model.Goal;
            _step!.text = model.Step;
            _progress!.text = model.Progress;
            _clocks!.text = model.Clocks;
            OverlayParts.Show(_station, model.Station.Length > 0);
            OverlayParts.Show(_goal, model.Goal.Length > 0);
            OverlayParts.Show(_step, model.Step.Length > 0);
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var runner = _runner;
            var game = runner?.Game;
            var player = runner?.Player;
            if (runner == null || game == null)
            {
                return;
            }
            if (Open)
            {
                LogOpen();
                if (game.Finished)
                {
                    Resume(); // the report takes over
                }
                else if (_cancelRequested)
                {
                    _cancelRequested = false;
                    if (Confirming)
                    {
                        CancelConfirm();
                    }
                    else
                    {
                        Resume();
                    }
                }
            }
            else
            {
                // Lost the cursor lock during play (WebGL: the browser's own Esc), with no other panel opening: pause.
                var active = player != null && player.Active;
                if (_wasActive && !active && !runner.Panels.AnyOpen)
                {
                    Show();
                }
            }
            _wasActive = player != null && player.Active;
        }

        // Once per opening, on the first tick with a layout: where Resume is (the play-through clicks it, T-269).
        private void LogOpen()
        {
            if (_openLogged || ResumeButton?.panel == null)
            {
                return;
            }
            var line = OpenLine(ResumeButton.worldBound, ResumeButton.panel.visualTree.worldBound);
            if (line != null)
            {
                _openLogged = true;
                UnityEngine.Debug.Log(line);
            }
        }

        /// <inheritdoc />
        public void Detach()
        {
            _input.Clear();
            _root?.RemoveFromHierarchy();
            _root = null;
            _runner = null;
            Open = false;
            _confirmKind = null;
        }
    }
}
