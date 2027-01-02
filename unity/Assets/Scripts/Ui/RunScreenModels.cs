#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>One line of the controls list: its key caps and what they do (web/js/help.js <c>CONTROLS</c>).</summary>
    public sealed class ControlLine
    {
        internal ControlLine(string text, params string[] keys)
        {
            Keys = keys;
            Text = text;
        }

        /// <summary>The key labels, each drawn as a key cap.</summary>
        public IReadOnlyList<string> Keys { get; }

        /// <summary>What the keys do.</summary>
        public string Text { get; }

        /// <summary>The line as plain text: "W A S D  move".</summary>
        public override string ToString() => $"{string.Join(" ", Keys)}  {Text}";
    }

    /// <summary>
    /// How to play (docs/unity-ui.md screen 16): the controls list of /play/ (web/js/help.js <c>CONTROLS</c>), in its
    /// order and words, so the pause screens of both versions say the same, without the task panel (T), which the slice
    /// does not have yet (T-274). tests/test_unity_controls.py keeps the two lists equal apart from it.
    /// </summary>
    public static class HowToPlay
    {
        /// <summary>The controls, in reading order.</summary>
        public static readonly IReadOnlyList<ControlLine> Controls = new[]
        {
            new ControlLine("move", "W", "A", "S", "D"),
            new ControlLine("walk faster", "Shift"),
            new ControlLine("look around", "Mouse"),
            new ControlLine("interact / answer / climb", "E"),
            new ControlLine("answer a question (or click the answer)", "1–4"),
            new ControlLine("on the kiosk's SCADA screen: open it full screen; Esc or E closes it", "E"),
            new ControlLine("tool in hand", "1–9", "Wheel"),
            new ControlLine("next tool", "Q"),
            new ControlLine("use the tool in hand", "X"),
            new ControlLine("climb down a ladder", "C"),
            new ControlLine("inventory (PPE and tools)", "I"),
            new ControlLine("first / third person", "V"),
            new ControlLine("sound on/off", "M"),
            new ControlLine("pause", "Esc"),
        };

        /// <summary>
        /// The controls of the desktop version, in help.js's order: with the task panel (T), which the browser slice lacks,
        /// and the desktop game's own keys at the end.
        /// </summary>
        public static readonly IReadOnlyList<ControlLine> DesktopControls = Controls.Take(Controls.Count - 1)
            .Append(TaskPanelLine).Append(Controls[Controls.Count - 1]).Append(FullScreenLine).ToList();

        /// <summary>The task panel's key (the desktop version only).</summary>
        public static ControlLine TaskPanelLine => new ControlLine("task panel", new[] { "T" });

        /// <summary>The key for full screen (the desktop version only).</summary>
        public static ControlLine FullScreenLine => new ControlLine("full screen / window", new[] { "F11" });

        /// <summary>The line above the zone legend (web/index.html; version 3's meter has no pattern yet).</summary>
        public const string ZonesHeading = "Distance meter, top right (colour, symbol and word):";

        /// <summary>
        /// The distance meter's legend (help.js <c>zoneLegend</c>): the meter's own symbol, word (up to the first ":")
        /// and colour of each zone, and what it means. Without v1's pattern words, as version 3 draws no pattern.
        /// </summary>
        public static readonly IReadOnlyList<ZoneLine> Zones = new[]
        {
            new ZoneLine(Zone.Safe, "outside every zone"),
            new ZoneLine(Zone.Vicinity, "keep out unless your task needs it, then only with the PPE"),
            new ZoneLine(Zone.Live, "never allowed: you are electrocuted"),
        };
    }

    /// <summary>One line of the zone legend.</summary>
    public sealed class ZoneLine
    {
        internal ZoneLine(Zone zone, string meaning)
        {
            var view = HudFormat.ZoneOf(zone);
            Label = $"{view.Symbol} {view.Word.Split(':')[0].Trim()}";
            ClassName = view.ClassName;
            Meaning = meaning;
        }

        /// <summary>"⚠ VICINITY ZONE".</summary>
        public string Label { get; }

        /// <summary>The style class of the zone's colour.</summary>
        public string ClassName { get; }

        /// <summary>What it means.</summary>
        public string Meaning { get; }
    }

    /// <summary>The pause screen's open confirmation (ui.js <c>pauseConfirm</c>).</summary>
    public enum PauseConfirm
    {
        /// <summary>No confirmation: the buttons show.</summary>
        None,

        /// <summary>Restart this route?</summary>
        Restart,

        /// <summary>A new random route?</summary>
        NewRoute,

        /// <summary>Quit the game? (version 3 only: a browser tab has its own close button.)</summary>
        Quit,
    }

    /// <summary>The run label of the start screen, the pause screen and the report ("seed 7, v2.0.0 slice").</summary>
    public static class RunText
    {
        /// <summary>
        /// "seed N, v2.0.0 slice" for the slice, "seed N, release R" for a drawn release, "seed N, whole pool" for the
        /// desktop player's draw from all cases (StartScreen's label), or "seed N" without options.
        /// </summary>
        public static string Label(long seed, RunOptions? options)
        {
            if (options == null)
            {
                return TaskPanel.RunLabel(seed);
            }
            return options.PlaysSlice || options.WholePool
                ? $"seed {seed}, {options.SourceName}"
                : TaskPanel.RunLabel(seed, options.Release);
        }
    }

    /// <summary>
    /// The pause screen's view model (docs/unity-ui.md screen 15; taskpanel.js <c>pauseSummary</c> and ui.js
    /// <c>pauseTaskHtml</c>): the run, the current task and goal, the step, progress and the stopped clocks. Derived from
    /// <see cref="TaskPanel.Model"/> only.
    /// </summary>
    public sealed class PauseModel
    {
        /// <summary>ui.js <c>pauseConfirm("restart")</c>.</summary>
        public const string RestartQuestion =
            "Restart this route from the start (same stations and emergency)? Your progress in this run is lost.";

        /// <summary>Before Quit (the desktop player only, T-411).</summary>
        public const string QuitQuestion = "Quit the game? Your progress in this run is lost.";

        /// <summary>ui.js <c>pauseConfirm("new")</c>.</summary>
        public const string NewRouteQuestion = "Start a new random route? Your progress in this run is lost.";

        /// <summary>The question of <paramref name="confirm"/>, or "".</summary>
        public static string QuestionOf(PauseConfirm confirm) => confirm switch
        {
            PauseConfirm.Restart => RestartQuestion,
            PauseConfirm.NewRoute => NewRouteQuestion,
            PauseConfirm.Quit => QuitQuestion,
            _ => "",
        };

        /// <summary>The confirming button of <paramref name="confirm"/>, or "".</summary>
        public static string YesOf(PauseConfirm confirm) => confirm switch
        {
            PauseConfirm.Restart => "Yes, restart this route",
            PauseConfirm.NewRoute => "Yes, new random route",
            PauseConfirm.Quit => "Yes, quit",
            _ => "",
        };

        private PauseModel(string run, string station, string title, string goal, string step, string progress, string clocks,
            IReadOnlyList<string> route, string weather)
        {
            Weather = weather;
            Route = route;
            Run = run;
            Station = station;
            Title = title;
            Goal = goal;
            Step = step;
            Progress = progress;
            Clocks = clocks;
        }

        /// <summary>Every route entry with mark, title, voltage and points; only the desktop version shows it (T-418).</summary>
        public IReadOnlyList<string> Route { get; }

        /// <summary>The weather and its advice for here and now, or "".</summary>
        public string Weather { get; }

        /// <summary>"(seed 7, v2.0.0 slice)".</summary>
        public string Run { get; }

        /// <summary>"Station 1 of 1", "Emergency", "Free choice" while the player chooses, or "" after the route.</summary>
        public string Station { get; }

        /// <summary>The current case's title with its voltage, or "No station is open: the route is finished.".</summary>
        public string Title { get; }

        /// <summary>"Goal: " and the briefing, or "".</summary>
        public string Goal { get; }

        /// <summary>"Step 2 of 3: ..." or "All steps of this station are done.", or "" after the route.</summary>
        public string Step { get; }

        /// <summary>"Done 0 of 2 · Score 0 · Lives 3 of 3", with outages and missed entries when there are any.</summary>
        public string Progress { get; }

        /// <summary>"Route clock 09:50 (stopped)", plus the emergency countdown while one runs.</summary>
        public string Clocks { get; }

        /// <summary>The model of <paramref name="game"/>; <paramref name="run"/> is the run label.</summary>
        public static PauseModel Of(RulesGame game, string run)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }
            var m = TaskPanel.Model(game);
            var entry = m.Route.FirstOrDefault(r => r.Status == "current");
            var stations = m.Route.Count(r => !r.Emergency);
            var c = m.Current;
            var view = TaskPanelView.Of(m);
            var station = entry == null ? view.TaskHeading : entry.Emergency ? "Emergency" : $"Station {entry.Number} of {stations}";
            var title = c == null
                ? view.Choosing || view.Storm ? view.Now : "No station is open: the route is finished."
                : c.Voltage.Length > 0 ? $"{c.Title} · {c.Voltage}" : c.Title;
            var goal = c == null ? "" : $"Goal: {c.Briefing}";
            var stepIndex = c == null ? -1 : c.Steps.ToList().FindIndex(s => s.Status == "current");
            var step = c == null ? ""
                : stepIndex < 0 ? TaskPanelView.AllDone
                : $"Step {stepIndex + 1} of {c.Steps.Count}: {c.Steps[stepIndex].Text}";
            var done = m.Route.Count(r => r.Status == "done");
            var outage = m.Route.Count(r => r.Status == "outage");
            var missed = m.Route.Count(r => r.Status == "missed");
            var passed = (outage > 0 ? $", {outage} outage" : "") + (missed > 0 ? $", {missed} missed" : "");
            var progress = $"Done {done} of {m.Route.Count}{passed} · Score {m.Score} · Lives {m.Lives} of {m.MaxLives}";
            var clocks = $"Route clock {HudFormat.FormatClock(m.RouteSeconds)} (stopped)";
            if (m.EmergencySeconds is { } seconds)
            {
                clocks += $" · Emergency countdown {HudFormat.FormatClock(seconds)} (stopped)";
            }
            return new PauseModel(run.Length > 0 ? $"({run})" : "", station, title, goal, step, progress, clocks,
                view.Route.Select(r => r.ToString()).ToList(),
                view.Weather is { } weather ? $"{weather.Heading}. {weather.Advice}" : "");
        }
    }

    /// <summary>
    /// The case summary's view model (docs/unity-ui.md screen 17; ui.js <c>caseSummary</c>): the case and its
    /// <see cref="CaseResult"/> in the texts of version 1.
    /// </summary>
    public sealed class SummaryModel
    {
        /// <summary>ui.js: the event list without mistakes.</summary>
        public const string NoMistakes = "No mistakes. Well done.";

        private SummaryModel(string title, string score, IReadOnlyList<string> events, string recommendation,
            string commonMistake, string sources, string button, bool outage, string last)
        {
            Last = last;
            Title = title;
            Score = score;
            Events = events;
            Recommendation = recommendation;
            CommonMistake = commonMistake;
            Sources = sources;
            Button = button;
            Outage = outage;
        }

        /// <summary>
        /// What the last step said, or "": in the headset the summary hides that message after 0.9 s, and some say how the work ends safely ("The earths
        /// stay on until everybody is clear"; T-536).
        /// </summary>
        public string Last { get; }

        /// <summary>The case title.</summary>
        public string Title { get; }

        /// <summary>"95 / 100".</summary>
        public string Score { get; }

        /// <summary>"−20 Vicinity zone ...", one per result event, or <see cref="NoMistakes"/>.</summary>
        public IReadOnlyList<string> Events { get; }

        /// <summary>The pool's recommendation.</summary>
        public string Recommendation { get; }

        /// <summary>The pool's common mistake.</summary>
        public string CommonMistake { get; }

        /// <summary>The pool's sources joined with " · ".</summary>
        public string Sources { get; }

        /// <summary>"Continue to the next station", "Continue" where the player chooses the next one, or, after the last entry, "See the final report".</summary>
        public string Button { get; }

        /// <summary>The emergency timed out (an outage event is in the result).</summary>
        public bool Outage { get; }

        /// <summary>The summary of <paramref name="kase"/> with <paramref name="result"/>.</summary>
        public static SummaryModel Of(Case kase, CaseResult result, bool isLast, bool freeOrder = false)
        {
            if (kase == null)
            {
                throw new ArgumentNullException(nameof(kase));
            }
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }
            var events = result.Events.Count > 0
                ? result.Events.Select(e => $"−{e.Penalty} {e.Text}").ToList()
                : new List<string> { NoMistakes };
            return new SummaryModel(kase.Title, $"{result.Points} / 100", events, kase.Recommendation, kase.CommonMistake,
                string.Join(" · ", kase.Sources), isLast ? "See the final report" : freeOrder ? "Continue" : "Continue to the next station",
                result.Events.Any(e => e.Kind == "outage"),
                Wording.InHeadset && result.Completed ? kase.Steps.LastOrDefault() switch { InteractStep i => i.DoneText, UseStep u => u.DoneText, _ => "" } : "");
        }
    }

    /// <summary>One row of the report's table.</summary>
    public sealed class ReportRow
    {
        internal ReportRow(ReportCase c)
        {
            Title = c.Title;
            Points = c.Completed ? c.Points.ToString(CultureInfo.InvariantCulture)
                : c.Events.Any(e => e.Kind == "outage") ? "outage (0)" : "not completed (0)";
            Mistakes = c.Events.Count;
            Recommendation = c.Recommendation;
        }

        /// <summary>The case title.</summary>
        public string Title { get; }

        /// <summary>The points, "outage (0)" or "not completed (0)".</summary>
        public string Points { get; }

        /// <summary>Number of result events.</summary>
        public int Mistakes { get; }

        /// <summary>The pool's recommendation.</summary>
        public string Recommendation { get; }
    }

    /// <summary>
    /// The final report's view model (docs/unity-ui.md screen 18; ui.js <c>report</c>) from the rules'
    /// <see cref="Report"/>: the pass mark and the verdict come from <c>Report.PassPercent</c> and <c>Report.Passed</c>,
    /// never from a copy here. The verdict starts with ✓ or ✗, so it does not rely on colour.
    /// </summary>
    public sealed class ReportModel
    {
        private ReportModel(Report report, string title, string score, string lives, string completed, string verdict,
            string run, IReadOnlyList<ReportRow> rows, string conditions)
        {
            Conditions = conditions;
            Report = report;
            Title = title;
            Score = score;
            Lives = lives;
            Completed = completed;
            Verdict = verdict;
            Run = run;
            Rows = rows;
        }

        /// <summary>The rules' report.</summary>
        public Report Report { get; }

        /// <summary>"Game over", "Time is up" or "Final report".</summary>
        public string Title { get; }

        /// <summary>"512 / 600 (85 %)".</summary>
        public string Score { get; }

        /// <summary>"2 of 3".</summary>
        public string Lives { get; }

        /// <summary>"1 of 2".</summary>
        public string Completed { get; }

        /// <summary>The verdict, with ✓ or ✗.</summary>
        public string Verdict { get; }

        /// <summary>The run label ("seed 7, v2.0.0 slice"): enough to replay it.</summary>
        public string Run { get; }

        /// <summary>Weather and order (<see cref="RunChoice.Conditions"/>), or "".</summary>
        public string Conditions { get; }

        /// <summary>One row per route entry, in the order played.</summary>
        public IReadOnlyList<ReportRow> Rows { get; }

        /// <summary>The text Copy seed puts on the clipboard: the run label, and the replay address when there is one.</summary>
        public string CopyText(string? replayUrl) => string.IsNullOrEmpty(replayUrl) ? Run : $"{Run} {replayUrl}";

        /// <summary>
        /// The model of <paramref name="report"/>; <paramref name="run"/> is the run label. With <paramref name="accidents"/>
        /// (the desktop version, which has stations with a fire) burns are named and counted, as ui.js does.
        /// </summary>
        public static ReportModel Of(Report report, string run, bool accidents = false, string conditions = "")
        {
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }
            var title = report.GameOver ? "Game over" : report.TimeUp ? "Time is up" : "Final report";
            var verdict = report.GameOver
                ? (accidents && report.Burns > 0 ? "✗ Game over: no lives left. In a real installation each accident" : "✗ Game over: electrocuted three times. In a real installation each one")
                    + " could have been fatal. Review the recommendations and try again."
                : report.TimeUp
                    ? "✗ Time is up before the route was finished. Plan your moves, but never skip a safety step to save time."
                    : report.Passed
                        ? "✓ Passed: you worked safely."
                        : $"✗ Not passed (pass mark {report.PassPercent} %): review the recommendations and try again.";
            var count = accidents && report.Electrocutions + report.Burns > 0
                ? $" (electrocuted: {report.Electrocutions}, clothes on fire: {report.Burns})"
                : "";
            return new ReportModel(report, title, $"{report.Score} / {report.Max} ({RulesGame.Num(report.Percent)} %)",
                $"{report.Lives} of {report.MaxLives}{count}", $"{report.Completed} of {report.Cases.Count}", verdict, run,
                report.Cases.Select(c => new ReportRow(c)).ToList(), conditions);
        }
    }
}
