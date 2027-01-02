#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>One line of the task panel: a status mark, the text, a right-hand extra and the style class.</summary>
    public sealed class TaskLine
    {
        internal TaskLine(string mark, string text, string extra, string status, bool emergency = false, string number = "",
            string title = "", string voltage = "")
        {
            Number = number;
            Title = title;
            Voltage = voltage;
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

        /// <summary>A route entry's number ("!" for the emergency), or "".</summary>
        public string Number { get; }

        /// <summary>A route entry's title, or "".</summary>
        public string Title { get; }

        /// <summary>A route entry's voltage ("24 kV"), or "".</summary>
        public string Voltage { get; }

        /// <summary>A route entry in the strip: its number, with the mark once it is over ("1 ✓").</summary>
        public string Chip => Status is "current" or "next" or "todo" ? Number : $"{Number} {Mark}";

        /// <summary>The points, "outage", "not completed" or "".</summary>
        public string Extra { get; }

        /// <summary>done, current, next (free choice with Guide me: suggested), outage, missed or todo.</summary>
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
    /// (lives, score, clocks), the route, the current task with its steps, needs and hint. Pure; the Unity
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
            ["done"] = "✓", ["current"] = "▶", ["next"] = "▶", ["outage"] = "⚡", ["missed"] = "✗", ["todo"] = "○",
        };

        private TaskPanelView(string head, IReadOnlyList<TaskLine> route, string taskHeading, string taskTitle,
            string briefing, IReadOnlyList<TaskLine> steps, string needs, string hint, bool emergency, ClockView? clock,
            ClockView? emergencyClock, CurrentCase? current, WeatherView? weather, FreeChoice? free, StormGoal? shelter, bool sheltered)
        {
            _sheltered = sheltered;
            _shelter = shelter;
            Weather = weather;
            _free = free;
            _current = current;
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

        /// <summary>Above the open stations while the player chooses one.</summary>
        public const string ChoiceHeading = "Free choice", OpenStations = "Open stations";

        private readonly CurrentCase? _current;
        private readonly FreeChoice? _free;
        private readonly StormGoal? _shelter;
        private readonly bool _sheltered;

        /// <summary>The heading while a thunderstorm stops the work (T-450).</summary>
        public const string StormHeading = "Thunderstorm";

        /// <summary>The title while the player sits in the van.</summary>
        public const string SafeTitle = "In the closed van";

        /// <summary>True while the player must go to the closed van or sits in it: no station is current, and none can be chosen.</summary>
        public bool Storm => _shelter != null || _sheltered;

        /// <summary>The panel's red look: an emergency or a thunderstorm.</summary>
        public bool Alarm => Emergency || Storm;

        /// <summary>The run's weather with the advice for here and now, or null.</summary>
        public WeatherView? Weather { get; }

        /// <summary>True while the player chooses a station (T-446): the panel lists the open ones, and no task is current.</summary>
        public bool Choosing => !Storm && IsChoosing(_current, _free);

        private static bool IsChoosing(CurrentCase? current, FreeChoice? free) => current == null && free != null && !free.Started && free.Open.Count > 0;

        /// <summary>Free choice, at a station or the emergency: whether another station can be started now; else "".</summary>
        public string FreeText => _current != null ? _free?.Text ?? "" : "";

        // Worked out only when the panel is drawn again, not for the view of every frame (T-376).

        /// <summary>The current station's title, the van in a thunderstorm, <see cref="OpenStations"/> while the player chooses, or "".</summary>
        public string Title => _current?.Title ?? (_shelter != null ? Capital(_shelter.Label) : _sheltered ? SafeTitle : Choosing ? OpenStations : "");

        /// <summary>The current station's voltage for its badge, or "".</summary>
        public string Voltage => _current?.Voltage ?? "";

        /// <summary>"Current task · step 2 of 5", "Emergency · step 1 of 4", without the step when all are done, or "".</summary>
        public string Progress
        {
            get
            {
                var at = CurrentIndex;
                return at < 0 ? TaskHeading : $"{TaskHeading} · step {at + 1} of {Steps.Count}";
            }
        }

        /// <summary>What to do now: the current step's text, that all are done, to choose a station, to go to the van or to wait in it.</summary>
        public string Now => _shelter != null ? _shelter.Text : _sheltered ? WeatherView.InTheVan : _current == null ? (Choosing ? _free!.Text : "") : CurrentIndex is >= 0 and var at ? Steps[at].Text : AllDone;

        /// <summary>The current step's index in <see cref="Steps"/>, or -1.</summary>
        public int CurrentIndex
        {
            get
            {
                for (var i = 0; i < Steps.Count; i++)
                {
                    if (Steps[i].Status == "current")
                    {
                        return i;
                    }
                }
                return -1;
            }
        }

        /// <summary>The hint with its keys: how to do the current step.</summary>
        public KeyedText Action => KeyedText.Of(Hint);

        /// <summary><see cref="Needs"/>, or "" when the hint already names every item ("Press I and equip: ...").</summary>
        public string NeedsBesideHint =>
            _current != null && _current.Needs.All(n => Hint.Contains(n.Label, StringComparison.Ordinal)) ? "" : Needs;

        /// <summary>
        /// The items the panel names as still needed, for their pictures. Only what the rules' text says anyway (never a distractor):
        /// a step that lets the player choose has none.
        /// </summary>
        public IReadOnlyList<string> NeedIds => _current?.Needs.Select(n => n.Id).ToList() ?? new List<string>();

        /// <summary>The route entry after the current one, or null at the last and in free choice.</summary>
        public TaskLine? Next => _free != null ? null : Route.SkipWhile(r => r.Status != "current").Skip(1).FirstOrDefault();

        /// <summary>PauseModel's words when no step is left.</summary>
        public const string AllDone = "All steps of this station are done.";

        /// <summary>"♥♥♡  Score 85".</summary>
        public string Head { get; }

        /// <summary>The route clock (null when not finite).</summary>
        public ClockView? Clock { get; }

        /// <summary>The emergency countdown while one runs, else null.</summary>
        public ClockView? EmergencyClock { get; }

        /// <summary>One line per route entry.</summary>
        public IReadOnlyList<TaskLine> Route { get; }

        /// <summary>"Current task", "Emergency", "Thunderstorm", "Free choice" while the player chooses, or "" after the route.</summary>
        public string TaskHeading { get; }

        /// <summary>"Title · 24 kV", or "".</summary>
        public string TaskTitle { get; }

        /// <summary>The briefing (with the alarm in an emergency).</summary>
        public string Briefing { get; }

        /// <summary>One line per step of the current case, or per open station while the player chooses.</summary>
        public IReadOnlyList<TaskLine> Steps { get; }

        /// <summary>"Needs: Arc suit, Helmet", or "".</summary>
        public string Needs { get; }

        /// <summary>Where to go next (the rules' hint), or "".</summary>
        public string Hint { get; }

        /// <summary>The current task is the emergency.</summary>
        public bool Emergency { get; }

        /// <summary>Everything shown as one string: redraw only when it changes.</summary>
        public string Key => string.Join("\n", new[] { Head, Clock?.Text ?? "", EmergencyClock?.Text ?? "", TaskHeading,
                TaskTitle, Briefing, Needs, Hint, _free?.Text ?? "", _shelter?.Text ?? "", Weather?.Heading ?? "", Weather?.Advice ?? "" }
            .Concat(Route.Select(r => r.ToString())).Concat(Steps.Select(s => s.ToString())));

        /// <summary>Panel on unless the stored value is "off" (taskpanel.js <c>choosePanel</c>).</summary>
        public static bool ChoosePanel(string? stored) => stored != "off";

        /// <summary>Guide me on only when the stored value is "on" (taskpanel.js <c>chooseGuide</c>).</summary>
        public static bool ChooseGuide(string? stored) => stored == "on";

        /// <summary>
        /// The view of <paramref name="m"/> (from <see cref="TaskPanel.Model"/>); <paramref name="withTool"/>: the hint names the button that uses the
        /// tool in the hand, not the one that acts on the aimed part (<see cref="ToolDoesTheStep"/>).
        /// </summary>
        public static TaskPanelView Of(TaskPanelModel m, bool withTool = false)
        {
            if (m == null)
            {
                throw new ArgumentNullException(nameof(m));
            }
            var guided = m.Route.Any(r => r.Guide != null); // without Guide me nothing is suggested
            var route = m.Route.Select(r =>
            {
                var status = r.Status == "next" && !guided ? "todo" : r.Status;
                var extra = r.Status == "done" ? r.Points.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    : r.Status == "outage" ? "outage" : r.Status == "missed" ? "not completed" : "";
                var label = r.Guide?.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    ?? (r.Emergency ? "!" : r.Number?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "");
                var text = $"{label} {r.Title}{(r.Voltage.Length > 0 ? " · " + r.Voltage : "")}";
                return new TaskLine(MarkOf(status), text, extra, status, r.Emergency, label, r.Title, r.Voltage);
            }).ToList();
            var c = m.Current;
            var shelter = m.Storm?.Goal;
            var sheltered = WeatherView.Sheltered(m.Storm?.Phase);
            var choosing = shelter == null && !sheltered && IsChoosing(c, m.Free);
            var steps = c == null
                ? choosing ? route.Where(r => !r.Emergency && r.Status is "next" or "todo").ToList() : new List<TaskLine>()
                : c.Steps.Select(s => new TaskLine(MarkOf(s.Status), s.Text, "", s.Status)).ToList();
            var clock = HudFormat.ClockOf(m.RouteSeconds, m.RouteTotal, false);
            var emergencyClock = m.EmergencySeconds is { } es
                ? HudFormat.ClockOf(es, m.EmergencyTotal ?? es, true)
                : null;
            return new TaskPanelView(
                $"{HudFormat.Hearts(m.Lives, m.MaxLives)}  Score {m.Score}",
                route,
                shelter != null || sheltered ? StormHeading : c == null ? (choosing ? ChoiceHeading : "") : c.Emergency ? "Emergency" : "Current task",
                c == null ? "" : c.Voltage.Length > 0 ? $"{c.Title} · {c.Voltage}" : c.Title,
                c?.Briefing ?? "",
                steps,
                c == null || c.Needs.Count == 0 ? "" : "Needs: " + string.Join(", ", c.Needs.Select(n => n.Label)),
                withTool ? WithTool(HintOf(c)) : HintOf(c),
                c?.Emergency ?? false,
                clock,
                emergencyClock,
                c,
                WeatherView.Of(m.Weather, sheltered),
                m.Free,
                shelter,
                sheltered);
        }

        private static string Capital(string text) => text.Length > 0 ? char.ToUpperInvariant(text[0]) + text.Substring(1) : text;

        /// <summary>
        /// The rules' hint, but nothing for "Press I and equip: ." (game.js <c>groundHint</c>): with every item on, that
        /// step is done as soon as the inventory closes, and until then the sentence names no item.
        /// </summary>
        private static string HintOf(CurrentCase? current)
        {
            var hint = current?.Hint ?? "";
            return hint.EndsWith(": .", StringComparison.Ordinal) ? "" : hint;
        }

        private const string PressE = "press E.", PressX = "press X.";

        private static string WithTool(string hint) =>
            hint.EndsWith(PressE, StringComparison.Ordinal) ? hint.Substring(0, hint.Length - PressE.Length) + PressX : hint;

        /// <summary>
        /// The tool in the hand does the current step, although it is one for E: the prompt at its target then says "X: ..."
        /// (<c>Game.UseAction</c>), while the rules' hint says "press E". Both keys work; the headset's panel names the prompt's (T-533).
        /// </summary>
        public static bool ToolDoesTheStep(HvGame.Rules.Game game) =>
            game.Held is { Length: > 0 } held && game.Step is InteractStep step && step.Requires.Contains(held);

        /// <summary>The mark of <paramref name="status"/> (○ for an unknown one).</summary>
        public static string MarkOf(string status) => Marks.TryGetValue(status, out var mark) ? mark : "○";
    }
}
