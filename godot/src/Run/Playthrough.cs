#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Ui;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Run
{
    /// <summary>A button of the UI the play-through clicks.</summary>
    public enum PlayButton
    {
        /// <summary>Start on the start screen.</summary>
        Start,

        /// <summary>Continue on the question card after the answer.</summary>
        ContinueQuestion,

        /// <summary>The summary's button (next case, or the report after the last one).</summary>
        ContinueSummary,

        /// <summary>An inventory card (the item id goes with it).</summary>
        Card,
    }

    /// <summary>
    /// What the play-through needs from the game it drives (T-301): the Godot player (<c>PlaythroughNode</c>: InputMap
    /// actions as input events, mouse clicks on the panels' buttons, the rig's aim ray, screenshots) or the pure test
    /// driver (<c>GameActions.Step</c> and <c>UiFlow</c> directly). The <see cref="PlaythroughBot"/> decides what to do.
    /// </summary>
    public interface IPlayDriver
    {
        /// <summary>The action layer of the run.</summary>
        GameActions Actions { get; }

        /// <summary>The UI's state.</summary>
        UiFlow Flow { get; }

        /// <summary>Seconds of one physics frame.</summary>
        double FrameSeconds { get; }

        /// <summary>Lets <paramref name="n"/> physics frames run.</summary>
        Task Frames(int n);

        /// <summary>Presses and releases an InputMap action (<see cref="InputBindings"/>), then lets the game react.</summary>
        Task Press(string action);

        /// <summary>Holds (<paramref name="down"/>) or releases an InputMap action, e.g. W.</summary>
        void Hold(string action, bool down);

        /// <summary>Clicks a button of the open panel; <paramref name="item"/> names the card for <see cref="PlayButton.Card"/>.</summary>
        Task Click(PlayButton button, string? item = null);

        /// <summary>
        /// Turns the view onto <paramref name="target"/> of the current station and returns true when the aim then
        /// means the current step (<c>Game.ActionFor(aimed).Kind == "step"</c>), so E or X acts on it. In a thunderstorm the
        /// target is <c>Game.ShelterTarget</c>, the van, and the kind "shelter" (T-449).
        /// </summary>
        Task<bool> Aim(string target);

        /// <summary>Saves a screenshot named <paramref name="name"/> (no-op without a renderer).</summary>
        Task Shot(string name);

        /// <summary>Writes a <c>[Play]</c> line to the log.</summary>
        void Log(string line);
    }

    /// <summary>The play-through failed: what is wrong, for the <c>[Play] FAILED</c> line.</summary>
    public sealed class PlaythroughFailed : Exception
    {
        /// <summary>A failure with its reason.</summary>
        public PlaythroughFailed(string message) : base(message) { }
    }

    /// <summary>
    /// The scripted player of CI's play-through of the exported build (T-301), like scripts/webgl_playthrough.mjs for
    /// Unity: the start screen, Start, first person (V), a walk with W held toward the first station, then every step
    /// of every case and the emergency with the player's own input (E, X, 1-9, I through the InputMap; the panels'
    /// buttons clicked; the view turned onto each target and checked through the aim ray), the summaries, and the
    /// report. Positions after the first station are reached by placing the feet at a working spot (a "teleport",
    /// logged): path finding is not what the run tests. If no spot lets the aim ray find a target, the step is done
    /// with the rules call E would make and logged as an aim fallback. Pure (no Godot types): the pure tests play it
    /// on <c>GameActions</c> without Godot.
    /// </summary>
    public sealed class PlaythroughBot
    {
        /// <summary>Seconds W is held for the movement check.</summary>
        public const double WalkSeconds = 1.5;

        /// <summary>Seconds to walk on toward the first station before placing the feet there.</summary>
        public const double ReachSeconds = 20;

        /// <summary>Working spots tried per step before the aim fallback.</summary>
        public const int SpotsPerStep = 12;

        /// <summary>Steps at most (a run has about 30): a loop that never ends fails instead of hanging CI.</summary>
        public const int MaxSteps = 200;

        private readonly HashSet<string> _shots = new();
        private IPlayDriver _d = null!;

        /// <summary>Metres walked with W held (the movement check).</summary>
        public double Walked { get; private set; }

        /// <summary>Times the feet were placed at a spot instead of walking.</summary>
        public int Teleports { get; private set; }

        /// <summary>Interact/use steps done by aiming and pressing E or X.</summary>
        public int AimedSteps { get; private set; }

        /// <summary>Interact/use steps done with the rules call because no spot let the aim ray find the target.</summary>
        public int AimFallbacks { get; private set; }

        /// <summary>The player walked to the van in a thunderstorm, answered its question and came out again.</summary>
        public bool Sheltered { get; private set; }

        /// <summary>Steps done in all.</summary>
        public int Steps { get; private set; }

        /// <summary>Plays the run to its report and returns it; throws <see cref="PlaythroughFailed"/> when stuck.</summary>
        public async Task<Report> Play(IPlayDriver driver)
        {
            _d = driver ?? throw new ArgumentNullException(nameof(driver));
            var flow = driver.Flow;
            var game = flow.Game;
            var actions = driver.Actions;
            await _d.Frames(10);
            Require(flow.Dialog == Dialog.Start, $"the start screen is not open (dialog {flow.Dialog})");
            _d.Log($"[Play] start screen: {flow.RunLabel}, cases {string.Join(" ", game.Cases.Select(c => c.Id))}");
            _d.Log($"[Play] conditions: {(game.Weather != null ? $"weather {game.Weather.Id}" : "no weather")}, {(game.FreeOrder ? "free choice" : "guided route")}");
            await _d.Shot("01-start");
            await _d.Click(PlayButton.Start);
            await Until(() => flow.Dialog == Dialog.None, 2, "Start did not close the start screen");
            _d.Log("[Play] started");

            await _d.Press(InputBindings.ToggleView);
            Require(actions.View == ViewMode.First, "V did not switch to first person");
            _d.Log("[Play] first person (V)");

            var first = game.Stations[0].Approach;
            var (x0, z0) = (actions.X, actions.Z);
            await Walk(first, WalkSeconds, stopAtStation: false);
            Walked = Math.Sqrt((actions.X - x0) * (actions.X - x0) + (actions.Z - z0) * (actions.Z - z0));
            _d.Log(Inv($"[Play] walked {Walked:0.00} m in {WalkSeconds:0.0} s with W held, from ({x0:0.00}, {z0:0.00}) to ({actions.X:0.00}, {actions.Z:0.00})"));
            await _d.Shot("02-walk");
            await Walk(first, ReachSeconds, stopAtStation: true);
            if (game.AtStation(actions.X, actions.Z))
            {
                _d.Log(Inv($"[Play] reached station 1 ({game.Kase!.Id}) on foot at ({actions.X:0.00}, {actions.Z:0.00})"));
            }
            else
            {
                Teleport(first.X, first.Z, "station 1 not reached on foot");
            }
            Face(game.Station!);
            await _d.Frames(3);
            await _d.Shot("03-station");

            while (!game.Finished)
            {
                if (Steps >= MaxSteps)
                {
                    throw new PlaythroughFailed($"more than {MaxSteps} steps without an end");
                }
                if (flow.Dialog == Dialog.Summary)
                {
                    await ContinueSummary();
                    continue;
                }
                if (game.StormGoal is { } door && flow.Dialog == Dialog.None)
                {
                    await WaitInVan(door);
                    continue;
                }
                if (!game.Started && !game.Paused && flow.Dialog == Dialog.None)
                {
                    await ChooseStation();
                    continue;
                }
                if (game.Step == null || game.Paused || flow.ReportPending)
                {
                    await Until(() => game.Finished || flow.Dialog == Dialog.Summary || game.Step != null && !game.Paused && flow.Dialog == Dialog.None,
                        3, $"case {game.Kase?.Id} waits for neither a step nor its summary");
                    continue;
                }
                await PlayStep();
            }
            await Until(() => flow.Dialog == Dialog.Report, UiFlow.GameOverReportDelaySeconds + 2, "the run finished but the report did not open");
            var report = game.Report();
            await _d.Frames(5);
            await _d.Shot("99-report");
            _d.Log($"[Play] input: {Steps} steps, {AimedSteps} by aim and E/X, {AimFallbacks} aim fallbacks, {Teleports} teleports");
            _d.Log(Inv($"[Play] report: {report.Percent:0.#}% (pass {report.PassPercent}%), passed {report.Passed}, ") +
                $"{report.Completed} of {game.Cases.Count} done, lives {report.Lives}/{report.MaxLives}, outages {report.Outages}, " +
                $"game over {report.GameOver}, time up {report.TimeUp}");
            return report;
        }

        /// <summary>A screenshot of a panel the first time the run shows it (T-371).</summary>
        private async Task ShotOnce(string name)
        {
            if (_shots.Add(name))
            {
                await _d.Shot(name);
            }
        }

        /// <summary>
        /// Free choice (T-442): E at the first station of the draw, then always at the last open one, against the suggested order.
        /// </summary>
        private async Task ChooseStation()
        {
            var game = _d.Flow.Game;
            var actions = _d.Actions;
            await ShotOnce("08-free-choice"); // no station is started: the panel lists the open ones
            var open = game.OpenStations;
            var index = open.Contains(0) ? 0 : open.Last();
            var station = game.Stations[index];
            Teleport(station.Approach.X, station.Approach.Z, $"to {game.Cases[index].Id} by choice");
            Face(station);
            actions.Pitch = -1.2; // the floor under the crosshair: the nearest station is meant
            await _d.Frames(2);
            await _d.Press(InputBindings.Interact);
            await Until(() => game.Started, 1, $"E did not start station {game.StationNumber(index)}");
            Require(game.CaseIndex == index, $"E started {game.Kase?.Id} instead of {game.Cases[index].Id}");
            actions.Pitch = 0;
            _d.Log($"[Play] chose station {game.StationNumber(index)} ({game.Kase!.Id})");
        }

        /// <summary>
        /// The thunderstorm (T-449): along the yellow line to the van with W held, E at its door, the question by its key, and out
        /// again half an hour later.
        /// </summary>
        private async Task WaitInVan(StormGoal door)
        {
            var game = _d.Flow.Game;
            var actions = _d.Actions;
            var flow = _d.Flow;
            _d.Log($"[Play] thunderstorm: {door.Path.Count - 1} legs to the {door.Label}");
            await _d.Frames((int)(1 / _d.FrameSeconds));
            await _d.Shot("09-storm");
            var (x, z, walked) = (actions.X, actions.Z, 0.0);
            foreach (var point in door.Path)
            {
                await Walk(point, 15, stopAtStation: false);
                walked += Math.Sqrt((actions.X - x) * (actions.X - x) + (actions.Z - z) * (actions.Z - z));
                (x, z) = (actions.X, actions.Z);
            }
            _d.Log(Inv($"[Play] walked {walked:0.0} m through the storm to ({x:0.00}, {z:0.00})"));
            if (!game.AtShelter(x, z))
            {
                Teleport(door.X, door.Z, $"the {door.Label} not reached on foot");
            }
            Require(game.StormPhase == "near", $"the storm is over before the {door.Label} (phase {game.StormPhase})");
            if (!await _d.Aim(RulesGame.ShelterTarget))
            {
                AimFallbacks++;
                _d.Log($"[Play] aim fallback: the aim ray found no {door.Label}; E beside it means it too");
            }
            await _d.Shot("10-van");
            await _d.Press(InputBindings.Interact);
            await Until(() => flow.Dialog == Dialog.Question, 1, $"E did not open the question in the {door.Label}");
            await _d.Frames((int)(2 / _d.FrameSeconds)); // the fade
            await _d.Shot("11-in-the-van");
            var answer = game.StormQuestion!.Answer;
            await _d.Press(InputBindings.Slot(answer + 1));
            await Until(() => flow.Question?.Answered == true, 1, $"key {answer + 1} did not answer in the {door.Label}");
            await _d.Click(PlayButton.ContinueQuestion);
            await Until(() => game.StormPhase == "passed" && flow.Dialog != Dialog.Question, 1, "the storm did not pass after the answer");
            await _d.Frames((int)(4 / _d.FrameSeconds)); // half an hour later
            await _d.Shot("12-after-the-storm");
            Sheltered = true;
            _d.Log($"[Play] thunderstorm: waited in the {door.Label}, key {answer + 1}, Continue");
        }

        private async Task PlayStep()
        {
            var game = _d.Flow.Game;
            var actions = _d.Actions;
            var flow = _d.Flow;
            var step = game.Step!;
            var before = (game.CaseIndex, game.StepIndex);
            var label = $"{game.Kase!.Id} step {game.StepIndex + 1}/{game.Kase.Steps.Count} {step.Type} {step.Id}";
            var how = "";
            if (game.StepIndex == 6)
            {
                await ShotOnce("07-task-panel"); // the seventh step (C07): the task panel must follow it
            }
            switch (step)
            {
                case ChooseStep choose:
                    if (game.Elevation == 0 && !game.AtStation(actions.X, actions.Z))
                    {
                        var a = game.Station!.Approach;
                        Teleport(a.X, a.Z, $"to {game.Kase.Id}");
                        Face(game.Station);
                    }
                    actions.Pitch = -1.2; // the floor under the crosshair: E means the decision, never a target
                    if (game.Kase.Station == "control_room")
                    {
                        actions.Yaw += Math.PI; // close to the kiosk its screen is in the way, and E there opens the SCADA view
                    }
                    await _d.Press(InputBindings.Interact);
                    for (var i = 0; i < 1 / _d.FrameSeconds && flow.Dialog != Dialog.Question; i++)
                    {
                        await _d.Frames(1);
                    }
                    Require(flow.Dialog == Dialog.Question, $"{label}: E did not open the question (open: {flow.Dialog})");
                    await _d.Frames(3);
                    await ShotOnce("03a-question");
                    await _d.Press(InputBindings.Slot(choose.Answer + 1));
                    await Until(() => flow.Question?.Answered == true, 1, $"{label}: key {choose.Answer + 1} did not answer");
                    await _d.Click(PlayButton.ContinueQuestion);
                    await Until(() => flow.Dialog != Dialog.Question, 1, $"{label}: Continue did not close the question");
                    actions.Pitch = 0;
                    how = $"E, key {choose.Answer + 1}, Continue";
                    break;
                case EquipStep equip:
                    await Take(equip.Items);
                    how = $"I, {string.Join(" ", equip.Items)}";
                    break;
                case InteractStep interact:
                    how = await Act(interact.Target, interact.MinM, interact.MaxM, interact.Requires, null);
                    break;
                case UseStep use:
                    how = await Act(use.Target, use.MinM, use.MaxM, use.Requires, use.Tool);
                    break;
                default:
                    throw new PlaythroughFailed($"{label}: the play-through has no rule for step type {step.Type}");
            }
            await Until(() => game.Finished || (game.CaseIndex, game.StepIndex) != before || flow.Dialog == Dialog.Summary,
                1, $"{label} did not complete ({how})");
            Steps++;
            _d.Log($"[Play] {label}: done ({how})");
        }

        private async Task ContinueSummary()
        {
            var flow = _d.Flow;
            var game = flow.Game;
            var kase = game.Kase?.Id;
            if (game.CaseIndex == 0)
            {
                await _d.Shot("04-summary");
            }
            await _d.Click(PlayButton.ContinueSummary);
            await Until(() => flow.Dialog != Dialog.Summary, 1, $"Continue did not close the summary of {kase}");
            _d.Log($"[Play] summary of {kase}: continued");
            if (!game.Finished && game.Started && game.Station is { } next && game.Elevation == 0)
            {
                Teleport(next.Approach.X, next.Approach.Z, $"to {game.Kase!.Id}");
                Face(next);
                await _d.Frames(2);
                if (game.InEmergency)
                {
                    await ShotOnce("05-emergency"); // the alarm on the message line
                    flow.ToggleScada(); // as E on the kiosk's screen (WorldRoot: ScadaRequested)
                    await _d.Frames(5);
                    await ShotOnce("06-scada");
                    await _d.Press(InputBindings.Interact);
                    await Until(() => flow.Dialog == Dialog.None, 1, "E did not close the SCADA view");
                }
            }
        }

        /// <summary>An interact or use step: the items, the tool in hand, a working spot, the aim, then E or X.</summary>
        private async Task<string> Act(string target, double lo, double hi, IEnumerable<string> requires, string? tool)
        {
            var game = _d.Flow.Game;
            var actions = _d.Actions;
            var need = requires.ToList();
            if (tool != null)
            {
                need.Add(tool);
            }
            await Take(need);
            var how = "";
            if (tool != null && game.Held != tool)
            {
                var slot = game.ToolSlots.ToList().IndexOf(tool) + 1;
                Require(slot > 0, $"the tool {tool} is not carried");
                await _d.Press(InputBindings.Slot(slot));
                Require(game.Held == tool, $"key {slot} did not take {tool} in hand");
                how = $"key {slot} ({tool}), ";
            }
            var key = tool != null ? InputBindings.UseTool : InputBindings.Interact;
            var keyName = tool != null ? "X" : "E";
            var aimed = false;
            if (game.Elevation > 0)
            {
                aimed = await _d.Aim(target); // on a ladder the player stays at the stand
            }
            else
            {
                var start = (actions.X, actions.Z);
                foreach (var p in Spots.Candidates(game, target, lo, hi).Where(p => actions.Mover.IsFree(p.X, p.Z)).Take(SpotsPerStep))
                {
                    Place(p.X, p.Z);
                    if (await _d.Aim(target))
                    {
                        aimed = true;
                        if (Math.Abs(p.X - start.X) > 1e-6 || Math.Abs(p.Z - start.Z) > 1e-6)
                        {
                            Teleports++;
                        }
                        how += Inv($"spot ({p.X:0.00}, {p.Z:0.00}), ");
                        break;
                    }
                }
            }
            if (aimed)
            {
                await _d.Press(key);
                AimedSteps++;
                return how + $"aimed at {target}, {keyName}";
            }
            // No spot let the aim ray find the target: the rules call E/X would make, from the best spot.
            if (game.Elevation == 0)
            {
                var spot = Spots.Candidates(game, target, lo, hi).FirstOrDefault()
                    ?? throw new PlaythroughFailed($"no working spot {lo}-{hi} m from {target} at {game.Kase!.Id}");
                Teleport(spot.X, spot.Z, $"aim fallback at {target}");
            }
            var hit = new Hit(game.CaseIndex, target, target);
            if (tool != null)
            {
                game.UseHeldTool(hit, actions.X, actions.Z);
            }
            else
            {
                game.InteractWith(hit, actions.X, actions.Z);
            }
            AimFallbacks++;
            _d.Log($"[Play] aim fallback: the aim ray found no {target} at {game.Kase?.Id}; the rules call of {keyName} instead");
            await _d.Frames(2);
            return how + $"aim fallback at {target}";
        }

        /// <summary>Takes the missing items with the inventory: I, a click on each card, I again.</summary>
        private async Task Take(IEnumerable<string> ids)
        {
            var flow = _d.Flow;
            var game = flow.Game;
            var missing = ids.Distinct().Where(id => !game.Equipped.Contains(id)).ToList();
            if (missing.Count == 0)
            {
                await _d.Frames(2);
                return;
            }
            await _d.Press(InputBindings.Inventory);
            await Until(() => flow.Dialog == Dialog.Inventory, 1, "I did not open the inventory");
            foreach (var id in missing)
            {
                await _d.Click(PlayButton.Card, id);
                Require(game.Equipped.Contains(id), $"a click on the card {id} did not take it");
            }
            await ShotOnce("03b-inventory");
            await _d.Press(InputBindings.Inventory);
            await Until(() => flow.Dialog == Dialog.None, 1, "I did not close the inventory");
            await _d.Frames(2); // CheckEquip runs in play
        }

        /// <summary>Walks toward <paramref name="goal"/> with W held, steering the view, for at most <paramref name="seconds"/>.</summary>
        private async Task Walk(FloorPoint goal, double seconds, bool stopAtStation)
        {
            var actions = _d.Actions;
            var game = _d.Flow.Game;
            var frames = (int)Math.Ceiling(seconds / _d.FrameSeconds);
            _d.Hold(InputBindings.Forward, true);
            try
            {
                for (var i = 0; i < frames; i++)
                {
                    var dx = goal.X - actions.X;
                    var dz = goal.Z - actions.Z;
                    if (dx * dx + dz * dz < 0.25 * 0.25 || stopAtStation && game.AtStation(actions.X, actions.Z))
                    {
                        break;
                    }
                    actions.Yaw = PlayerMotion.YawTowards(actions.X, actions.Z, goal.X, goal.Z);
                    actions.Pitch = 0;
                    await _d.Frames(1);
                }
            }
            finally
            {
                _d.Hold(InputBindings.Forward, false);
            }
            await _d.Frames(2);
        }

        private void Teleport(double x, double z, string why)
        {
            Place(x, z);
            Teleports++;
            _d.Log(Inv($"[Play] teleport to ({x:0.00}, {z:0.00}): {why}"));
        }

        private void Place(double x, double z)
        {
            var actions = _d.Actions;
            (actions.Mover.X, actions.Mover.Z) = (x, z);
        }

        private void Face(StationData station)
        {
            var actions = _d.Actions;
            var goal = station.Targets.Values.FirstOrDefault();
            if (goal != null)
            {
                actions.Yaw = PlayerMotion.YawTowards(actions.X, actions.Z, goal.X, goal.Z);
            }
            actions.Pitch = -0.1;
        }

        private async Task Until(Func<bool> done, double seconds, string failure)
        {
            var frames = (int)Math.Ceiling(seconds / _d.FrameSeconds);
            for (var i = 0; i < frames && !done(); i++)
            {
                await _d.Frames(1);
            }
            Require(done(), failure);
        }

        /// <summary>Numbers with a dot whatever the culture (scripts/godot.py reads the lines).</summary>
        private static string Inv(FormattableString text) => FormattableString.Invariant(text);

        private static void Require(bool ok, string failure)
        {
            if (!ok)
            {
                throw new PlaythroughFailed(failure);
            }
        }
    }

    /// <summary>
    /// Working spots for a step (T-301), as scripts/traces.mjs <c>spot</c>: on the target's front side, at the
    /// station, at a target distance inside the step's window (the middle first), outside every live working zone
    /// (vicinity-zone spots last); candidates go round the target starting from the side facing the approach. Pure.
    /// </summary>
    public static class Spots
    {
        private const double Eps = 0.02;

        /// <summary>The candidate spots for working on <paramref name="name"/> of the current station at lo-hi m.</summary>
        public static IEnumerable<FloorPoint> Candidates(RulesGame game, string name, double lo, double hi)
        {
            var station = game.Station;
            if (station == null || !station.Targets.TryGetValue(name, out var goal))
            {
                yield break;
            }
            var a = station.Approach;
            var baseAngle = Math.Atan2(a.Z - goal.Z, a.X - goal.X);
            var mid = (lo + hi) / 2;
            var wants = new List<double> { mid };
            foreach (var f in new[] { 0.25, 0.5, 0.75 })
            {
                wants.Add(lo + (mid - lo) * f);
                wants.Add(mid + (hi - mid) * f);
            }
            var warnings = new List<FloorPoint>();
            foreach (var w in wants)
            {
                for (var k = 0; k <= 180; k += 4)
                {
                    foreach (var sign in k == 0 || k == 180 ? new[] { 1 } : new[] { 1, -1 })
                    {
                        var angle = baseAngle + sign * k * Math.PI / 180;
                        if (Along(game, goal, angle, w) is not { } p)
                        {
                            continue;
                        }
                        var d = game.TargetDistance(goal, p.X, p.Z);
                        if (!(d > lo + Eps && d < hi - Eps) || !game.FacesTarget(goal, p.X, p.Z) || !game.AtStation(p.X, p.Z))
                        {
                            continue;
                        }
                        var verdict = game.VerdictAt(p.X, p.Z);
                        if (verdict == Verdict.Ok)
                        {
                            yield return p;
                        }
                        else if (verdict == Verdict.Warning)
                        {
                            warnings.Add(p);
                        }
                    }
                }
            }
            foreach (var p in warnings)
            {
                yield return p;
            }
        }

        /// <summary>The point at target distance <paramref name="d"/> along <paramref name="angle"/> (bisection), or null.</summary>
        private static FloorPoint? Along(RulesGame game, Target goal, double angle, double d)
        {
            FloorPoint At(double r) => new FloorPoint(goal.X + r * Math.Cos(angle), goal.Z + r * Math.Sin(angle));
            double lo = 0, hi = d + 5;
            var far = At(hi);
            if (game.TargetDistance(goal, far.X, far.Z) < d)
            {
                return null;
            }
            for (var i = 0; i < 50; i++)
            {
                var m = (lo + hi) / 2;
                var p = At(m);
                if (game.TargetDistance(goal, p.X, p.Z) < d)
                {
                    lo = m;
                }
                else
                {
                    hi = m;
                }
            }
            return At(hi);
        }
    }
}
