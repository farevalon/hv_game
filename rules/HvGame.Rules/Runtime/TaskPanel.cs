#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>
    /// View model of the task panel (left sidebar) and of "Guide me": the C# twin of web/js/taskpanel.js (its pure
    /// parts; the stored on/off choices stay UI code). Derived from the <see cref="Game"/> only, no Unity types; change
    /// both or neither. Parity: the trace snapshots of scripts/traces.mjs.
    /// </summary>
    public static class TaskPanel
    {
        /// <summary>Title of the emergency's route entry until it starts.</summary>
        public const string HiddenEmergencyTitle = "Emergency (the alarm comes during the route)";

        /// <summary>
        /// "seed 42" or, with a release, "seed 42, release v2.0": what a player needs to replay the same run
        /// (taskpanel.js <c>runLabel</c>).
        /// </summary>
        public static string RunLabel(long seed, string? release = null) =>
            string.IsNullOrEmpty(release) ? $"seed {seed}" : $"seed {seed}, release {release}";

        /// <summary>
        /// Status of route entry <paramref name="i"/>: "done", "outage" (emergency time-out), "missed" (ended without
        /// being completed: game over or time-up), "current", "next" (free order: only suggested, the player has not
        /// started a station) or "todo".
        /// </summary>
        public static string EntryStatus(Game game, int i)
        {
            var result = game.Results[i];
            if (result.Completed)
            {
                return "done";
            }
            if (result.Events.Any(e => e.Kind == "outage"))
            {
                return "outage";
            }
            if (game.Finished || game.Passed(i))
            {
                return "missed";
            }
            return i != game.CaseIndex || game.StormActive ? "todo" : game.Started ? "current" : "next";
        }

        private static string GuideState(string status) => status switch
        {
            "done" => "done",
            "current" => "current",
            "next" => "current",
            "todo" => "todo",
            _ => "missed", // outage, missed
        };

        /// <summary>
        /// "Guide me" labels, one per route entry in route order (taskpanel.js <c>guideLabels</c>). The numbers are
        /// <see cref="Game.StationNumber"/>'s, as in the task panel and the messages. The emergency kiosk never has one: it
        /// is "hidden" (no text) until its alarm, then it shows "!". In free order the suggested station is "current".
        /// Display only.
        /// </summary>
        public static List<GuideLabel> GuideLabels(Game game)
        {
            var labels = new List<GuideLabel>();
            for (var i = 0; i < game.Cases.Count; i++)
            {
                var emergency = game.IsEmergencyAt(i);
                if (emergency && !game.Reached(i))
                {
                    labels.Add(new GuideLabel(i, null, "hidden", ""));
                    continue;
                }
                var state = GuideState(EntryStatus(game, i));
                var mark = state == "done" ? "✓" : state == "missed" ? "✗" : null;
                var number = emergency ? (int?)null : game.StationNumber(i);
                labels.Add(new GuideLabel(i, number, state, mark ?? number?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "!"));
            }
            return labels;
        }

        /// <summary>
        /// The legend header's "Station n of total" as the markers count (taskpanel.js <c>guideProgress</c>): without the
        /// emergency kiosk; the number is null when no station is current (emergency, finished run).
        /// </summary>
        public static GuideProgress Progress(IReadOnlyList<GuideLabel> labels) => new GuideProgress(
            labels.FirstOrDefault(l => l.State == "current")?.Number,
            labels.Count(l => l.Number != null));

        /// <summary>
        /// Everything the task panel shows (taskpanel.js <c>taskPanelModel</c>), from <paramref name="game"/> and,
        /// for the hint, the player's position. The emergency's title stays hidden until it starts. Needs lists only
        /// the items the current step requires (a use step: its tool, then its other items) that are not equipped,
        /// never distractors. <paramref name="guide"/> adds the Guide-me numbers to the route.
        /// </summary>
        public static TaskPanelModel Model(Game game, FloorPoint? position = null, bool guide = false)
        {
            var voltages = game.Pool.Voltages;
            string VoltageLabel(string key) => voltages.TryGetValue(key, out var level) ? level.Label : "";
            var guides = guide ? GuideLabels(game) : null;
            var number = 0;
            var route = new List<RouteEntry>();
            for (var i = 0; i < game.Cases.Count; i++)
            {
                var kase = game.Cases[i];
                var emergency = game.IsEmergencyAt(i);
                var status = EntryStatus(game, i);
                var revealed = !emergency || game.Reached(i);
                if (!emergency)
                {
                    number += 1;
                }
                route.Add(new RouteEntry(
                    i,
                    emergency ? (int?)null : number,
                    guides?[i].Number,
                    revealed ? kase.Title : HiddenEmergencyTitle,
                    revealed ? VoltageLabel(kase.Voltage) : "",
                    emergency,
                    status,
                    status == "done" ? game.Results[i].Points : 0));
            }

            CurrentCase? current = null;
            var now = game.Kase;
            if (now != null && game.Started)
            {
                var step = game.Step;
                IEnumerable<string> wanted = step switch
                {
                    InteractStep interact => interact.Requires,
                    UseStep use => new[] { use.Tool }.Concat(use.Requires),
                    EquipStep equip => equip.Items,
                    _ => Array.Empty<string>(),
                };
                var needs = game.Missing(wanted)
                    .Where(id => !(game.Items.TryGetValue(id, out var item) && item.Unsafe != null))
                    .Select(id => new Need(id, game.Items.TryGetValue(id, out var item) ? item.Label : id))
                    .ToList();
                var inEmergency = game.InEmergency;
                current = new CurrentCase(
                    now.Title,
                    VoltageLabel(now.Voltage),
                    inEmergency,
                    inEmergency && now is Emergency alarm ? $"{alarm.Alarm} {now.Briefing}" : now.Briefing,
                    Math.Min(game.StepIndex, now.Steps.Count),
                    now.Steps.Select((s, i) => new StepEntry(
                        s.Text, i < game.StepIndex ? "done" : i == game.StepIndex ? "current" : "todo")).ToList(),
                    needs,
                    position != null ? game.Hint(position.X, position.Z) : "");
            }

            return new TaskPanelModel(
                game.Lives, Game.MaxLives, game.Score, game.RouteTime, game.RouteTimeTotal,
                game.InEmergency ? game.EmergencyTime : (double?)null, game.InEmergency ? game.EmergencyTimeTotal : (double?)null,
                game.Finished, route, current,
                game.Weather is { } weather
                    ? new WeatherLine(weather.Id, game.WeatherLabel, game.WeatherAdvice, FirstSentence(game.WeatherAdvice), game.WeatherStopped)
                    : null,
                game.FreeOrder ? FreeModel(game) : null,
                game.StormPhase is { } phase ? new StormLine(phase, game.StormGoal) : null);
        }

        /// <summary>The first sentence of an advice: it stands alone and is short enough for the panel during play.</summary>
        public static string FirstSentence(string text)
        {
            for (var i = 0; i < text.Length - 1; i++)
            {
                if ((text[i] == '.' || text[i] == '!' || text[i] == '?') && text[i + 1] == ' ')
                {
                    return text.Substring(0, i + 1);
                }
            }
            return text;
        }

        private static FreeChoice FreeModel(Game game)
        {
            var over = game.Kase == null;
            var at = !over && game.Started && !game.InEmergency ? game.StationNumber(game.CaseIndex) : (int?)null;
            var locked = !over && game.StationLocked;
            var text = over ? ""
                : game.StormActive ? game.Weather!.Storm!.GoText
                : !game.Started ? "Choose a station: go there, aim at it and press E."
                : game.InEmergency ? "First the emergency, then choose the next station."
                : locked ? $"Station {at} is the current one: finish it first."
                : $"Station {at} is the current one. You can still start another one.";
            return new FreeChoice(game.Started, locked, at, game.OpenStations.Select(game.StationNumber).ToList(), text);
        }
    }

    /// <summary>A "Guide me" label of a route entry.</summary>
    public sealed class GuideLabel
    {
        internal GuideLabel(int index, int? number, string state, string text)
        {
            Index = index;
            Number = number;
            State = state;
            Text = text;
        }

        /// <summary>Route index.</summary>
        public int Index { get; }

        /// <summary>Guide-me number, or null while hidden.</summary>
        public int? Number { get; }

        /// <summary>"current", "done", "missed", "todo" or "hidden".</summary>
        public string State { get; }

        /// <summary>The marker text: the number, a tick or a cross ("" while hidden).</summary>
        public string Text { get; }
    }

    /// <summary>"Station n of total" in Guide-me numbering.</summary>
    public sealed class GuideProgress
    {
        internal GuideProgress(int? number, int total)
        {
            Number = number;
            Total = total;
        }

        /// <summary>Number of the current entry, or null (finished run).</summary>
        public int? Number { get; }

        /// <summary>Entries shown.</summary>
        public int Total { get; }
    }

    /// <summary>What the task panel shows (taskpanel.js <c>taskPanelModel</c>).</summary>
    public sealed class TaskPanelModel
    {
        internal TaskPanelModel(int lives, int maxLives, int score, double routeSeconds, double routeTotal,
            double? emergencySeconds, double? emergencyTotal, bool finished, IReadOnlyList<RouteEntry> route, CurrentCase? current,
            WeatherLine? weather, FreeChoice? free, StormLine? storm)
        {
            Lives = lives;
            MaxLives = maxLives;
            Score = score;
            RouteSeconds = routeSeconds;
            RouteTotal = routeTotal;
            EmergencySeconds = emergencySeconds;
            EmergencyTotal = emergencyTotal;
            Finished = finished;
            Route = route;
            Current = current;
            Weather = weather;
            Free = free;
            Storm = storm;
        }

        /// <summary>Lives left.</summary>
        public int Lives { get; }

        /// <summary>Lives at the start.</summary>
        public int MaxLives { get; }

        /// <summary>Points of the completed stations.</summary>
        public int Score { get; }

        /// <summary>Seconds left on the route clock.</summary>
        public double RouteSeconds { get; }

        /// <summary>Total seconds of the route clock (for the low-time warning, palette.js <c>clockLow</c>).</summary>
        public double RouteTotal { get; }

        /// <summary>Seconds left on the emergency countdown, or null unless an emergency runs.</summary>
        public double? EmergencySeconds { get; }

        /// <summary>Total seconds of the emergency countdown, or null unless an emergency runs.</summary>
        public double? EmergencyTotal { get; }

        /// <summary>The run is over.</summary>
        public bool Finished { get; }

        /// <summary>The route entries in route order.</summary>
        public IReadOnlyList<RouteEntry> Route { get; }

        /// <summary>The current case, or null when finished or (free order) while the player chooses.</summary>
        public CurrentCase? Current { get; }

        /// <summary>The run's weather with its advice for here and now, or null in a run without one.</summary>
        public WeatherLine? Weather { get; }

        /// <summary>The choice of the station, or null in a run with a fixed order.</summary>
        public FreeChoice? Free { get; }

        /// <summary>The thunderstorm, or null in a run without one.</summary>
        public StormLine? Storm { get; }
    }

    /// <summary>The thunderstorm for the displays.</summary>
    public sealed class StormLine
    {
        internal StormLine(string phase, StormGoal? goal)
        {
            Phase = phase;
            Goal = goal;
            Guide = goal == null ? null : new GuideLabel(-1, null, "current", "!");
        }

        /// <summary><see cref="Game.StormPhase"/>.</summary>
        public string Phase { get; }

        /// <summary>Where to go now (yellow line, beacon, marker), or null unless the player must go to the shelter.</summary>
        public StormGoal? Goal { get; }

        /// <summary>The "Guide me" marker at the goal, or null. Its index is -1: it is no route entry.</summary>
        public GuideLabel? Guide { get; }
    }

    /// <summary>The choice of the station in a run in free order.</summary>
    public sealed class FreeChoice
    {
        internal FreeChoice(bool started, bool locked, int? number, IReadOnlyList<int> open, string text)
        {
            Started = started;
            Locked = locked;
            Number = number;
            Open = open;
            Text = text;
        }

        /// <summary>False while the player chooses.</summary>
        public bool Started { get; }

        /// <summary>The current station (or emergency) must be finished first.</summary>
        public bool Locked { get; }

        /// <summary>Number of the current station, null while choosing or at the emergency.</summary>
        public int? Number { get; }

        /// <summary>Numbers of the stations that are not finished.</summary>
        public IReadOnlyList<int> Open { get; }

        /// <summary>One line for the panel.</summary>
        public string Text { get; }
    }

    /// <summary>The weather in the task panel.</summary>
    public sealed class WeatherLine
    {
        internal WeatherLine(string id, string label, string advice, string @short, bool stopped)
        {
            Id = id;
            Label = label;
            Advice = advice;
            Short = @short;
            Stopped = stopped;
        }

        /// <summary>Weather id.</summary>
        public string Id { get; }

        /// <summary>Label.</summary>
        public string Label { get; }

        /// <summary>The whole advice, for the pause screen.</summary>
        public string Advice { get; }

        /// <summary>Its first sentence, for the panel during play.</summary>
        public string Short { get; }

        /// <summary>The rain, snow or ash fall has stopped at this station.</summary>
        public bool Stopped { get; }
    }

    /// <summary>A route entry of the task panel.</summary>
    public sealed class RouteEntry
    {
        internal RouteEntry(int index, int? number, int? guide, string title, string voltage, bool emergency, string status, int points)
        {
            Index = index;
            Number = number;
            Guide = guide;
            Title = title;
            Voltage = voltage;
            Emergency = emergency;
            Status = status;
            Points = points;
        }

        /// <summary>Route index.</summary>
        public int Index { get; }

        /// <summary>Station number, null for the emergency.</summary>
        public int? Number { get; }

        /// <summary>Guide-me number, or null (guide off, or hidden).</summary>
        public int? Guide { get; }

        /// <summary>Title (hidden for the emergency until it starts).</summary>
        public string Title { get; }

        /// <summary>Voltage label ("" while hidden).</summary>
        public string Voltage { get; }

        /// <summary>The emergency entry.</summary>
        public bool Emergency { get; }

        /// <summary>"done", "outage", "missed", "current", "next" (free order) or "todo".</summary>
        public string Status { get; }

        /// <summary>Points if done, else 0.</summary>
        public int Points { get; }
    }

    /// <summary>The current case in the task panel.</summary>
    public sealed class CurrentCase
    {
        internal CurrentCase(string title, string voltage, bool emergency, string briefing, int stepIndex,
            IReadOnlyList<StepEntry> steps, IReadOnlyList<Need> needs, string hint)
        {
            Title = title;
            Voltage = voltage;
            Emergency = emergency;
            Briefing = briefing;
            StepIndex = stepIndex;
            Steps = steps;
            Needs = needs;
            Hint = hint;
        }

        /// <summary>Case title.</summary>
        public string Title { get; }

        /// <summary>Voltage label.</summary>
        public string Voltage { get; }

        /// <summary>The emergency is running.</summary>
        public bool Emergency { get; }

        /// <summary>Briefing (the emergency's alarm first).</summary>
        public string Briefing { get; }

        /// <summary>Index of the current step (the step count when all are done).</summary>
        public int StepIndex { get; }

        /// <summary>Every step with "done", "current" or "todo".</summary>
        public IReadOnlyList<StepEntry> Steps { get; }

        /// <summary>Items the current step needs and the player lacks.</summary>
        public IReadOnlyList<Need> Needs { get; }

        /// <summary>The hint for the player's position ("" without a position).</summary>
        public string Hint { get; }
    }

    /// <summary>A step line of the task panel.</summary>
    public sealed class StepEntry
    {
        internal StepEntry(string text, string status)
        {
            Text = text;
            Status = status;
        }

        /// <summary>Step text.</summary>
        public string Text { get; }

        /// <summary>"done", "current" or "todo".</summary>
        public string Status { get; }
    }

    /// <summary>An item the current step needs.</summary>
    public sealed class Need
    {
        internal Need(string id, string label)
        {
            Id = id;
            Label = label;
        }

        /// <summary>Item id.</summary>
        public string Id { get; }

        /// <summary>Item label.</summary>
        public string Label { get; }
    }
}
