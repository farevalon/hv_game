#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>One line of the task panel: a status mark, the text, a right-hand extra and the style class.</summary>
    public sealed class TaskLine
    {
        internal TaskLine(string mark, string text, string extra, string status, bool emergency = false)
        {
            Mark = mark;
            Text = text;
            Extra = extra;
            Status = status;
            Emergency = emergency;
        }

        /// <summary>ui.js <c>STATUS_MARK</c>: ✓ done, ▶ current, ⚡ outage, ✗ missed, ○ to do (shape, not colour alone).</summary>
        public string Mark { get; }

        /// <summary>"3 Switch off the feeder 24 kV" (the Guide-me number when on), or a step's text.</summary>
        public string Text { get; }

        /// <summary>The points, "outage", "not completed" or "".</summary>
        public string Extra { get; }

        /// <summary>done, current, outage, missed or todo.</summary>
        public string Status { get; }

        /// <summary>The emergency's entry.</summary>
        public bool Emergency { get; }

        /// <summary>The style class (<see cref="Palette.Styles"/>): <c>task--done</c> etc.</summary>
        public string ClassName => "task--" + Status;

        /// <summary>The line as one string (tests and the change check).</summary>
        public override string ToString() => $"{Mark} {Text}{(Extra.Length > 0 ? "  " + Extra : "")}";
    }

    /// <summary>
    /// The task panel as text lines (ui.js <c>taskPanelHtml</c>) from the rules' <see cref="TaskPanelModel"/>: head
    /// (lives, score, clocks), the route, the current task with its steps, needs and hint. Pure; the Godot
    /// <c>TaskSidebar</c> draws it and rebuilds only when <see cref="Key"/> changes.
    /// </summary>
    public sealed class TaskPanelView
    {
        /// <summary>taskpanel.js <c>TASK_PANEL_STORAGE_KEY</c> ("off" hides the panel).</summary>
        public const string PanelKey = "hv-task-panel";

        /// <summary>taskpanel.js <c>GUIDE_STORAGE_KEY</c> ("on" shows the Guide-me numbers).</summary>
        public const string GuideKey = "hv-guide";

        /// <summary>The panel's foot line.</summary>
        public const string Foot = "T: hide or show this panel";

        /// <summary>ui.js <c>STATUS_MARK</c>.</summary>
        public static readonly IReadOnlyDictionary<string, string> Marks = new Dictionary<string, string>
        {
            ["done"] = "✓", ["current"] = "▶", ["outage"] = "⚡", ["missed"] = "✗", ["todo"] = "○",
        };

        private TaskPanelView(string head, IReadOnlyList<TaskLine> route, string taskHeading, string taskTitle,
            string briefing, IReadOnlyList<TaskLine> steps, string needs, string hint, bool emergency, ClockView? clock,
            ClockView? emergencyClock)
        {
            Head = head;
            Route = route;
            TaskHeading = taskHeading;
            TaskTitle = taskTitle;
            Briefing = briefing;
            Steps = steps;
            Needs = needs;
            Hint = hint;
            Emergency = emergency;
            Clock = clock;
            EmergencyClock = emergencyClock;
        }

        /// <summary>"♥♥♡  Score 85".</summary>
        public string Head { get; }

        /// <summary>The route clock (null when not finite).</summary>
        public ClockView? Clock { get; }

        /// <summary>The emergency countdown while one runs, else null.</summary>
        public ClockView? EmergencyClock { get; }

        /// <summary>One line per route entry.</summary>
        public IReadOnlyList<TaskLine> Route { get; }

        /// <summary>"Current task", "Emergency", or "" after the route.</summary>
        public string TaskHeading { get; }

        /// <summary>"Title · 24 kV", or "".</summary>
        public string TaskTitle { get; }

        /// <summary>The briefing (with the alarm in an emergency).</summary>
        public string Briefing { get; }

        /// <summary>One line per step of the current case.</summary>
        public IReadOnlyList<TaskLine> Steps { get; }

        /// <summary>"Needs: Arc suit, Helmet", or "".</summary>
        public string Needs { get; }

        /// <summary>Where to go next (the rules' hint), or "".</summary>
        public string Hint { get; }

        /// <summary>The current task is the emergency.</summary>
        public bool Emergency { get; }

        /// <summary>Everything shown as one string: redraw only when it changes.</summary>
        public string Key => string.Join("\n", new[] { Head, Clock?.Text ?? "", EmergencyClock?.Text ?? "", TaskHeading,
                TaskTitle, Briefing, Needs, Hint }
            .Concat(Route.Select(r => r.ToString())).Concat(Steps.Select(s => s.ToString())));

        /// <summary>Panel on unless the stored value is "off" (taskpanel.js <c>choosePanel</c>).</summary>
        public static bool ChoosePanel(string? stored) => stored != "off";

        /// <summary>Guide me on only when the stored value is "on" (taskpanel.js <c>chooseGuide</c>).</summary>
        public static bool ChooseGuide(string? stored) => stored == "on";

        /// <summary>The view of <paramref name="m"/> (from <see cref="TaskPanel.Model"/>).</summary>
        public static TaskPanelView Of(TaskPanelModel m)
        {
            if (m == null)
            {
                throw new ArgumentNullException(nameof(m));
            }
            var route = m.Route.Select(r =>
            {
                var extra = r.Status == "done" ? r.Points.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : r.Status == "outage" ? "outage" : r.Status == "missed" ? "not completed" : "";
                var label = r.Guide?.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    ?? (r.Emergency ? "!" : r.Number?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "");
                var text = $"{label} {r.Title}{(r.Voltage.Length > 0 ? " " + r.Voltage : "")}";
                return new TaskLine(MarkOf(r.Status), text, extra, r.Status, r.Emergency);
            }).ToList();
            var c = m.Current;
            var steps = c == null
                ? new List<TaskLine>()
                : c.Steps.Select(s => new TaskLine(MarkOf(s.Status), s.Text, "", s.Status)).ToList();
            var clock = HudFormat.ClockOf(m.RouteSeconds, m.RouteTotal, false);
            var emergencyClock = m.EmergencySeconds is { } es
                ? HudFormat.ClockOf(es, m.EmergencyTotal ?? es, true)
                : null;
            return new TaskPanelView(
                $"{HudFormat.Hearts(m.Lives, m.MaxLives)}  Score {m.Score}",
                route,
                c == null ? "" : c.Emergency ? "Emergency" : "Current task",
                c == null ? "" : c.Voltage.Length > 0 ? $"{c.Title} · {c.Voltage}" : c.Title,
                c?.Briefing ?? "",
                steps,
                c == null || c.Needs.Count == 0 ? "" : "Needs: " + string.Join(", ", c.Needs.Select(n => n.Label)),
                HintOf(c),
                c?.Emergency ?? false,
                clock,
                emergencyClock);
        }

        /// <summary>
        /// The rules' hint, but nothing for "Press I and equip: ." (game.js <c>groundHint</c>): with every item on, that
        /// step is done as soon as the inventory closes, and until then the sentence names no item.
        /// </summary>
        private static string HintOf(CurrentCase? current)
        {
            var hint = current?.Hint ?? "";
            return hint.EndsWith(": .", StringComparison.Ordinal) ? "" : hint;
        }

        /// <summary>The mark of <paramref name="status"/> (○ for an unknown one).</summary>
        public static string MarkOf(string status) => Marks.TryGetValue(status, out var mark) ? mark : "○";
    }
}
