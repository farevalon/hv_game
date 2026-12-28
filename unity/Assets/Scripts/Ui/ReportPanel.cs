#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The final report (T-96, docs/unity-ui.md screen 18; ui.js <c>report</c>): when the run ends (the rules'
    /// <c>finished</c>, which <see cref="DeathSequence.RunEnded"/> also passes on: the last entry, game over or the route
    /// time-out) and the death sequence is over, it shows <see cref="ReportModel"/> of the rules' <c>Game.Report</c>:
    /// score and percent, pass or fail from <c>Report.Passed</c> / <c>Report.PassPercent</c> (✓/✗, not colour alone),
    /// lives, the run label and one row per entry. Replay this route (focused first) and New random route reload Boot
    /// with <see cref="RunOptions.QueryFor"/>; Copy seed copies the run label and, in a web build, the replay address
    /// through <see cref="Clipboard"/> (WebGL: Plugins/WebGL/Clipboard.jslib). It stays open (the run is over); Esc does
    /// nothing. Styles in UI/Report/Report.uss. Registered in <see cref="GamePanelRegistry"/> (report container).
    /// </summary>
    public sealed class ReportPanel : IGamePanel
    {
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private GameRunner? _runner;
        private VisualElement? _root;
        private Label? _title;
        private Label? _score;
        private Label? _run;
        private Label? _verdict;
        private VisualElement? _rows;
        private Label? _copyStatus;
        private Report? _report;

        /// <summary>True while the report is shown.</summary>
        public bool Open { get; private set; }

        /// <summary>The model shown (null before the run ends).</summary>
        public ReportModel? Shown { get; private set; }

        /// <summary>The overlay root (null before <see cref="Attach"/>).</summary>
        public VisualElement? Root => _root;

        /// <summary>Replay this route.</summary>
        public Button? ReplayButton { get; private set; }

        /// <summary>New random route.</summary>
        public Button? NewRouteButton { get; private set; }

        /// <summary>Copy seed.</summary>
        public Button? CopyButton { get; private set; }

        /// <summary>Quit; only in the desktop player, else null (T-411).</summary>
        public Button? QuitButton { get; private set; }

        /// <summary>The verdict line shown.</summary>
        public string VerdictText => _verdict?.text ?? "";

        /// <summary>The score line shown.</summary>
        public string ScoreText => _score?.text ?? "";

        /// <summary>The line under Copy seed ("" until pressed).</summary>
        public string CopyStatus => _copyStatus?.text ?? "";

        /// <summary>Each table row's cells joined with " | ", in order.</summary>
        public IReadOnlyList<string> RowTexts =>
            _rows?.Query<VisualElement>(className: "report-row").ToList()
                .Select(r => string.Join(" | ", r.Query<Label>().ToList().Select(l => l.text))).ToList()
            ?? new List<string>();

        /// <summary>The query Boot was reloaded with (null until Replay or New random route).</summary>
        public string? ReloadQuery { get; private set; }

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = OverlayParts.Frame("report", out var card);
            _title = OverlayParts.Text(card, "report-title", "overlay-title");
            _score = OverlayParts.Text(card, "report-score", "report-score");
            _run = OverlayParts.Text(card, "report-run", "report-run");
            _verdict = OverlayParts.Text(card, "report-verdict", "report-verdict");
            var table = OverlayParts.Box(card, "report-table", "report-table");
            var head = OverlayParts.Box(table, "report-head", "report-head");
            Cell(head, "Station", "report-cell--title");
            Cell(head, "Points", "report-cell--points");
            Cell(head, "Mistakes", "report-cell--mistakes");
            Cell(head, "Recommendation", "report-cell--rec");
            _rows = OverlayParts.Box(table, "report-rows", "report-rows");
            var actions = OverlayParts.Box(card, "report-actions", "report-actions");
            ReplayButton = OverlayParts.Button(actions, "report-replay", "Replay this route", Replay);
            NewRouteButton = OverlayParts.Button(actions, "report-new", "New random route", NewRoute);
            CopyButton = OverlayParts.Button(actions, "report-copy", "Copy seed", CopySeed);
            QuitButton = DesktopApp.IsDesktop ? OverlayParts.Button(actions, "report-quit", "Quit", () => DesktopApp.Quit()) : null;
            _copyStatus = OverlayParts.Text(card, "report-copy-status", "report-copy-status");
            container.Add(_root); // add, never clear

            _subscriptions.Add(runner.Events.On(GameEventNames.Finished, e => _report ??= e.Arg<Report>(0)));
        }

        private static void Cell(VisualElement row, string text, string className)
        {
            var label = new Label(text);
            label.AddToClassList("report-cell");
            label.AddToClassList(className);
            row.Add(label);
        }

        /// <summary>Shows the report of the ended run now. Returns <see cref="Open"/>.</summary>
        public bool Show()
        {
            var runner = _runner;
            var game = runner?.Game;
            if (Open || runner == null || game == null || _root == null || !game.Finished)
            {
                return Open;
            }
            var report = _report ??= game.Report();
            var model = ReportModel.Of(report, RunText.Label(report.Seed, runner.Run?.Options));
            Shown = model;
            _title!.text = model.Title;
            _score!.text = $"Score {model.Score} · stations completed {model.Completed} · lives left {model.Lives}";
            _run!.text = model.Run;
            _verdict!.text = model.Verdict;
            _verdict.EnableInClassList("report-verdict--passed", report.Passed);
            _verdict.EnableInClassList("report-verdict--failed", !report.Passed);
            _rows!.Clear();
            foreach (var row in model.Rows)
            {
                var line = OverlayParts.Box(_rows, "", "report-row");
                Cell(line, row.Title, "report-cell--title");
                Cell(line, row.Points, "report-cell--points");
                Cell(line, row.Mistakes.ToString(System.Globalization.CultureInfo.InvariantCulture), "report-cell--mistakes");
                Cell(line, row.Recommendation, "report-cell--rec");
            }
            _copyStatus!.text = "";
            Open = true;
            _root.style.display = DisplayStyle.Flex;
            FirstPersonPlayer.ReleaseCursor();
            ReplayButton!.Focus(); // decision 12: the first actionable control
            return true;
        }

        /// <summary>Replay this route: reloads Boot with the same seed (and release).</summary>
        public void Replay() => Reload(replay: true);

        /// <summary>New random route: reloads Boot with a new random seed (same release).</summary>
        public void NewRoute() => Reload(replay: false);

        private void Reload(bool replay)
        {
            var runner = _runner;
            var game = runner?.Game;
            if (!Open || runner == null || game == null)
            {
                return;
            }
            var options = runner.Run?.Options ?? new RunOptions(game.Seed, RunOptions.DefaultRelease, true, false);
            ReloadQuery = options.QueryFor(replay ? game.Seed : RunOptions.NewSeed());
            Boot.Reload(ReloadQuery);
        }

        /// <summary>Copy seed: the run label and, in a web build, the address that replays it.</summary>
        public void CopySeed()
        {
            var runner = _runner;
            if (Shown == null || runner == null || _copyStatus == null)
            {
                return;
            }
            var options = runner.Run?.Options;
            var url = Application.platform == RuntimePlatform.WebGLPlayer && options != null
                ? ReplayUrl(Application.absoluteURL, options.QueryFor(Shown.Report.Seed))
                : "";
            var text = Shown.CopyText(url);
            _copyStatus.text = Clipboard.Copy(text)
                ? $"Copied: {text}"
                : $"This page cannot use the clipboard: note the seed ({Shown.Run}).";
        }

        /// <summary><paramref name="page"/> without its query and fragment, followed by <paramref name="query"/>.</summary>
        public static string ReplayUrl(string? page, string query)
        {
            var url = page ?? "";
            var cut = url.IndexOfAny(new[] { '?', '#' });
            return (cut >= 0 ? url.Substring(0, cut) : url) + query;
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var game = _runner?.Game;
            if (!Open && game != null && game.Finished && !game.Dying)
            {
                Show();
            }
        }

        /// <inheritdoc />
        public void Detach()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            _root?.RemoveFromHierarchy();
            _root = null;
            _runner = null;
            Open = false;
        }
    }
}
