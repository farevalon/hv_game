#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>A button the play-through clicks.</summary>
    public enum PlayButton
    {
        /// <summary>Start on the start screen.</summary>
        Start,

        /// <summary>Continue on the question card after the answer.</summary>
        ContinueQuestion,

        /// <summary>The summary's button (next case, or the report after the last one).</summary>
        ContinueSummary,

        /// <summary>An inventory card (the item's id goes with it).</summary>
        Card,
    }

    /// <summary>A key the play-through presses; <see cref="Digit1"/> + n is the key n + 1.</summary>
    public enum PlayKey
    {
        /// <summary>W.</summary>
        Forward,

        /// <summary>V.</summary>
        View,

        /// <summary>E.</summary>
        Interact,

        /// <summary>X.</summary>
        UseTool,

        /// <summary>I.</summary>
        Inventory,

        /// <summary>1; the keys to 9 follow.</summary>
        Digit1,
    }

    /// <summary>
    /// What the play-through needs from the game it plays (T-419): the desktop player (<c>DesktopPlaythrough</c>: key and mouse events, the
    /// aim ray, pictures) or the tests' driver without Unity. Places and headings are the pool's (<see cref="PlayerMotion"/>'s convention).
    /// </summary>
    public interface IPlayDriver
    {
        /// <summary>The run on the start screen, for the log, or null if Start cannot be pressed.</summary>
        string? StartScreen { get; }

        /// <summary>The panels of the run, or null before the run is there.</summary>
        UiFlow? Flow { get; }

        /// <summary>The player's feet, metres.</summary>
        FloorPoint Feet { get; }

        /// <summary>First or third person.</summary>
        ViewMode View { get; }

        /// <summary>How far the drawn left foot is ahead of the right one, metres, or null while the worker is not drawn walking.</summary>
        double? Stride { get; }

        /// <summary>Game seconds of one frame.</summary>
        double FrameSeconds { get; }

        /// <summary>The body has room at (x, z).</summary>
        bool IsFree(double x, double z);

        /// <summary>Puts the feet on the ground at (x, z).</summary>
        void Place(double x, double z);

        /// <summary>Turns the view to a heading and a pitch (positive looks down), radians.</summary>
        void Look(double yaw, double pitch);

        /// <summary>Lets <paramref name="n"/> frames run.</summary>
        Task Frames(int n);

        /// <summary>Presses and releases a key, then lets the game react.</summary>
        Task Press(PlayKey key);

        /// <summary>Holds or releases a key.</summary>
        void Hold(PlayKey key, bool down);

        /// <summary>Clicks a button of the open panel; <paramref name="item"/> names the card.</summary>
        Task Click(PlayButton button, string? item = null);

        /// <summary>
        /// Turns the view onto <paramref name="target"/> of the current station; true if E or X then acts on the current step
        /// (<c>Game.ActionFor</c> of what the aim ray finds is the step).
        /// </summary>
        Task<bool> Aim(string target);

        /// <summary>Turns the view onto the kiosk's SCADA screen; true if E then opens it.</summary>
        Task<bool> AimAtScreen();

        /// <summary>Saves a picture (nothing without a graphics card).</summary>
        Task Shot(string name);

        /// <summary>Writes a line to the log.</summary>
        void Log(string line);
    }

    /// <summary>The play-through is stuck: why, for the line <c>[Play] FAILED</c>.</summary>
    public sealed class PlaythroughFailed : Exception
    {
        /// <summary>A failure with its reason.</summary>
        public PlaythroughFailed(string message) : base(message) { }
    }

    /// <summary>
    /// The scripted player of the desktop version (T-419), version 3's bot of the same name (<c>godot/src/Run/Playthrough.cs</c>, T-301; change
    /// both): the start screen, Start, first person (V), a walk with W held to the first station, then every step of every case and of the
    /// emergency with the player's own input, the summaries and the report. The later stations and the working places are reached by
    /// placing the feet ("teleport", logged and counted): finding the way is not what it tests. If the aim ray finds a target from no
    /// place, the bot makes the call of the rules that E or X would make, and logs and counts it as an aim fallback. Pure, so that the tests under
    /// <c>rules/</c> play whole runs without Unity.
    /// </summary>
    public sealed class PlaythroughBot
    {
        /// <summary>Seconds W is held for the movement check.</summary>
        public const double WalkSeconds = 1.5;

        /// <summary>
        /// W held in third person for the steps, seconds, and the least way that shows them, metres.
        /// </summary>
        public const double StepsSeconds = 1.2, LeastGoneM = 1.2;

        private (double Least, double Most) _ahead;

        /// <summary>Seconds to walk on toward the first station before the feet are placed there.</summary>
        public const double ReachSeconds = 20;

        /// <summary>Working places tried per step before the aim fallback.</summary>
        public const int SpotsPerStep = 12;

        /// <summary>Steps at most (a run has about 30): a loop without an end fails instead of hanging.</summary>
        public const int MaxSteps = 200;

        private readonly HashSet<string> _shots = new HashSet<string>();
        private IPlayDriver _d = null!;
        private UiFlow _flow = null!;
        private RulesGame _game = null!;

        /// <summary>Metres walked with W held (the movement check).</summary>
        public double Walked { get; private set; }

        /// <summary>Times the feet were placed somewhere.</summary>
        public int Teleports { get; private set; }

        /// <summary>Interact and use steps done by aiming and pressing E or X.</summary>
        public int AimedSteps { get; private set; }

        /// <summary>Steps and views done without the aim ray because it found the target from no place.</summary>
        public int AimFallbacks { get; private set; }

        /// <summary>Steps done in all.</summary>
        public int Steps { get; private set; }

        /// <summary>The player has waited in the closed van while a thunderstorm passed (T-450).</summary>
        public bool Sheltered { get; private set; }

        /// <summary>Plays the run to its report and returns it; throws <see cref="PlaythroughFailed"/> when it is stuck.</summary>
        public async Task<Report> Play(IPlayDriver driver)
        {
            _d = driver ?? throw new ArgumentNullException(nameof(driver));
            await Until(() => _d.StartScreen != null, 10, "the start screen has no run to start");
            await _d.Frames(10);
            _d.Log($"[Play] start screen: {_d.StartScreen}");
            await _d.Shot("01-start");
            await _d.Click(PlayButton.Start);
            await Until(() => _d.Flow != null, 10, "Start did not start the run");
            _flow = _d.Flow!;
            _game = _flow.Game;
            await _d.Frames(5);
            Require(_flow.Dialog == Dialog.None, $"the run starts with a dialog ({_flow.Dialog})");
            _d.Log("[Play] started");
            _d.Log($"[Play] conditions: {(_game.Weather != null ? $"weather {_game.Weather.Id}" : "no weather")}, {(_game.FreeOrder ? "free choice" : "guided route")}");

            await _d.Press(PlayKey.View);
            Require(_d.View == ViewMode.First, "V did not switch to first person");
            _d.Log("[Play] first person (V)");

            var first = _game.Stations[0].Approach;
            var from = _d.Feet;
            await Walk(first, WalkSeconds, stopAtStation: false);
            var to = _d.Feet;
            Walked = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Z - from.Z) * (to.Z - from.Z));
            _d.Log(Inv($"[Play] walked {Walked:0.00} m in {WalkSeconds:0.0} s with W held, from ({from.X:0.00}, {from.Z:0.00}) to ({to.X:0.00}, {to.Z:0.00})"));
            await _d.Shot("02-walk");

            // T-483: back in third person he walks and does not glide.
            await _d.Press(PlayKey.View);
            Require(_d.View == ViewMode.Third, "V did not switch to third person");
            var before = _d.Feet;
            await Walk(from, StepsSeconds, stopAtStation: false); // back to where he came from: this way is free
            var (gone, swing) = (Math.Sqrt(Math.Pow(_d.Feet.X - before.X, 2) + Math.Pow(_d.Feet.Z - before.Z, 2)), Math.Max(0, _ahead.Most - _ahead.Least));
            Require(gone > LeastGoneM, Inv($"W walked only {gone:0.00} m in third person"));
            Require(swing > WorkerBlend.LeastSwingM, Inv($"the worker glides: {gone:0.00} m without a step, his feet move {swing:0.00} m past each other"));
            _d.Log(Inv($"[Play] steps: {gone:0.00} m in third person, the feet move {swing:0.00} m past each other"));
            await _d.Press(PlayKey.View);
            Require(_d.View == ViewMode.First, "V did not switch back to first person");
            await Walk(first, ReachSeconds, stopAtStation: true);
            if (AtStation())
            {
                _d.Log(Inv($"[Play] reached station 1 ({_game.Kase!.Id}) on foot at ({_d.Feet.X:0.00}, {_d.Feet.Z:0.00})"));
            }
            else
            {
                Teleport(first.X, first.Z, "station 1 not reached on foot");
            }
            Face(_game.Station!);
            await _d.Frames(3);
            await _d.Shot("03-station");

            while (!_game.Finished)
            {
                Require(Steps < MaxSteps, $"more than {MaxSteps} steps without an end");
                if (_flow.Dialog == Dialog.Summary)
                {
                    await ContinueSummary();
                }
                else if (_game.StormGoal is { } door && _flow.Dialog == Dialog.None)
                {
                    await WaitInVan(door);
                }
                else if (!_game.Started && !_game.Paused && _flow.Dialog == Dialog.None)
                {
                    await ChooseStation();
                }
                else if (_game.Step == null || _game.Paused || _flow.ReportPending)
                {
                    await Until(() => _game.Finished || _flow.Dialog == Dialog.Summary || (_game.Step != null && !_game.Paused && _flow.Dialog == Dialog.None),
                        3, $"case {_game.Kase?.Id} waits for neither a step nor its summary");
                }
                else
                {
                    await PlayStep();
                }
            }
            await Until(() => _flow.Dialog == Dialog.Report, UiFlow.GameOverReportDelaySeconds + 2, "the run finished but the report did not open");
            var report = _game.Report();
            await _d.Frames(5);
            await _d.Shot("99-report");
            _d.Log($"[Play] input: {Steps} steps, {AimedSteps} by aim and E/X, {AimFallbacks} aim fallbacks, {Teleports} teleports");
            _d.Log(Inv($"[Play] report: {report.Percent:0.#}% (pass {report.PassPercent}%), passed {report.Passed}, ") +
                $"{report.Completed} of {_game.Cases.Count} done, lives {report.Lives}/{report.MaxLives}, outages {report.Outages}, " +
                $"game over {report.GameOver}, time up {report.TimeUp}");
            return report;
        }

        /// <summary>The report of a run that counts as played through: passed, every station done, nothing lost on the way.</summary>
        public static bool IsComplete(Report report, int stations) =>
            report.Passed && !report.GameOver && !report.TimeUp && report.Completed == stations;

        private bool AtStation() => _game.AtStation(_d.Feet.X, _d.Feet.Z);

        // A picture of a panel the first time the run shows it.
        private async Task ShotOnce(string name)
        {
            if (_shots.Add(name))
            {
                await _d.Shot(name);
            }
        }

        /// <summary>
        /// Free choice (T-446): E at the first station of the draw, then always at the last open one, against the suggested order.
        /// </summary>
        private async Task ChooseStation()
        {
            await ShotOnce("08-free-choice"); // no station is started: the panel lists the open ones
            var open = _game.OpenStations;
            var index = open.Contains(0) ? 0 : open.Last();
            var station = _game.Stations[index];
            Teleport(station.Approach.X, station.Approach.Z, $"to {_game.Cases[index].Id} by choice");
            _d.Look(YawTo(station), 1.2); // the floor under the crosshair: the nearest station is meant
            await _d.Frames(2);
            await _d.Press(PlayKey.Interact);
            await Until(() => _game.Started, 1, $"E did not start station {_game.StationNumber(index)}");
            Require(_game.CaseIndex == index, $"E started {_game.Kase?.Id} instead of {_game.Cases[index].Id}");
            Face(station);
            _d.Log($"[Play] chose station {_game.StationNumber(index)} ({_game.Kase!.Id})");
        }

        /// <summary>
        /// The thunderstorm (T-450): along the yellow line to the van with W held, E at its door, the question by its key, and out again half
        /// an hour later.
        /// </summary>
        private async Task WaitInVan(StormGoal door)
        {
            _d.Log($"[Play] thunderstorm: {door.Path.Count - 1} legs to the {door.Label}");
            await _d.Frames(FramesOf(1));
            await _d.Shot("09-storm");
            var (at, walked) = (_d.Feet, 0.0);
            foreach (var point in door.Path)
            {
                await Walk(point, 15, stopAtStation: false);
                var now = _d.Feet;
                walked += Math.Sqrt((now.X - at.X) * (now.X - at.X) + (now.Z - at.Z) * (now.Z - at.Z));
                at = now;
            }
            _d.Log(Inv($"[Play] walked {walked:0.0} m through the storm to ({at.X:0.00}, {at.Z:0.00})"));
            if (!_game.AtShelter(at.X, at.Z))
            {
                Teleport(door.X, door.Z, $"the {door.Label} not reached on foot");
            }
            Require(_game.StormPhase == "near", $"the storm is over before the {door.Label} (phase {_game.StormPhase})");
            if (!await _d.Aim(RulesGame.ShelterTarget))
            {
                AimFallbacks++;
                _d.Log($"[Play] aim fallback: the aim ray found no {door.Label}; E beside it means it too");
            }
            await _d.Shot("10-van");
            await _d.Press(PlayKey.Interact);
            await Until(() => _flow.Dialog == Dialog.Question, 1, $"E did not open the question in the {door.Label}");
            await _d.Frames(FramesOf(2)); // the fade
            await _d.Shot("11-in-the-van");
            var answer = _game.StormQuestion!.Answer + 1;
            await _d.Press(Digit(answer));
            await Until(() => _flow.Question?.Answered == true, 1, $"key {answer} did not answer in the {door.Label}");
            await _d.Click(PlayButton.ContinueQuestion);
            await Until(() => _game.StormPhase == "passed" && _flow.Dialog != Dialog.Question, 1, "the storm did not pass after the answer");
            await _d.Frames(FramesOf(4)); // half an hour later
            await _d.Shot("12-after-the-storm");
            Sheltered = true;
            _d.Log($"[Play] thunderstorm: waited in the {door.Label}, key {answer}, Continue");
        }

        private async Task PlayStep()
        {
            var step = _game.Step!;
            var before = (_game.CaseIndex, _game.StepIndex);
            var label = $"{_game.Kase!.Id} step {_game.StepIndex + 1}/{_game.Kase.Steps.Count} {step.Type} {step.Id}";
            string how;
            if (_game.StepIndex == 6)
            {
                await ShotOnce("07-task-panel"); // the seventh step (C07): the task panel must follow it
            }
            switch (step)
            {
                case ChooseStep choose:
                    how = await Choose(choose, label);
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
            await Until(() => _game.Finished || (_game.CaseIndex, _game.StepIndex) != before || _flow.Dialog == Dialog.Summary,
                1, $"{label} did not complete ({how})");
            Steps++;
            _d.Log($"[Play] {label}: done ({how})");
        }

        private async Task<string> Choose(ChooseStep choose, string label)
        {
            if (_game.Elevation == 0 && !AtStation())
            {
                var approach = _game.Station!.Approach;
                Teleport(approach.X, approach.Z, $"to {_game.Kase!.Id}");
            }
            // The floor under the crosshair: E means the decision, never a target; and away from the kiosk, whose screen is in the way
            // there (E on it opens the SCADA view).
            var turn = _game.Kase!.Station == "control_room" ? Math.PI : 0;
            _d.Look(YawTo(_game.Station!) + turn, 1.2);
            await _d.Frames(2);
            await _d.Press(PlayKey.Interact);
            await Until(() => _flow.Dialog == Dialog.Question, 1, $"{label}: E did not open the question (open: {_flow.Dialog})");
            await _d.Frames(3);
            await ShotOnce("03a-question");
            await _d.Press(Digit(choose.Answer + 1));
            await Until(() => _flow.Question?.Answered == true, 1, $"{label}: key {choose.Answer + 1} did not answer");
            await _d.Click(PlayButton.ContinueQuestion);
            await Until(() => _flow.Dialog != Dialog.Question, 1, $"{label}: Continue did not close the question");
            return $"E, key {choose.Answer + 1}, Continue";
        }

        private async Task ContinueSummary()
        {
            var kase = _game.Kase?.Id;
            if (_game.CaseIndex == 0)
            {
                await ShotOnce("04-summary");
            }
            await _d.Click(PlayButton.ContinueSummary);
            await Until(() => _flow.Dialog != Dialog.Summary, 1, $"Continue did not close the summary of {kase}");
            _d.Log($"[Play] summary of {kase}: continued");
            if (_game.Finished || !_game.Started || _game.Elevation > 0 || _game.Station is not { } next)
            {
                return;
            }
            Teleport(next.Approach.X, next.Approach.Z, $"to {_game.Kase!.Id}");
            Face(next);
            await _d.Frames(3);
            if (_game.InEmergency)
            {
                await ShotOnce("05-emergency"); // the alarm on the message line
                await LookAtScada();
            }
        }

        private async Task LookAtScada()
        {
            if (await _d.AimAtScreen())
            {
                await _d.Press(PlayKey.Interact);
            }
            else
            {
                AimFallbacks++;
                _d.Log("[Play] aim fallback: the aim ray found no SCADA screen; its view opened directly");
                _flow.ToggleScada();
            }
            await Until(() => _flow.Dialog == Dialog.Scada, 1, "E on the kiosk's screen did not open the SCADA view");
            await _d.Frames(5);
            await ShotOnce("06-scada");
            await _d.Press(PlayKey.Interact);
            await Until(() => _flow.Dialog == Dialog.None, 1, "E did not close the SCADA view");
        }

        // An interact or use step: the items, the tool in hand, a working place, the aim, then E or X.
        private async Task<string> Act(string target, double lo, double hi, IEnumerable<string> requires, string? tool)
        {
            await Take(tool == null ? requires : requires.Append(tool));
            var how = "";
            if (tool != null && _game.Held != tool)
            {
                var slot = _game.ToolSlots.ToList().IndexOf(tool) + 1;
                Require(slot > 0, $"the tool {tool} is not carried");
                await _d.Press(Digit(slot));
                Require(_game.Held == tool, $"key {slot} did not take {tool} in hand");
                how = $"key {slot} ({tool}), ";
            }
            var (key, keyName) = tool != null ? (PlayKey.UseTool, "X") : (PlayKey.Interact, "E");
            var aimed = false;
            if (_game.Elevation > 0)
            {
                aimed = await _d.Aim(target); // on a ladder the player stays where it leans
            }
            else
            {
                var start = _d.Feet;
                foreach (var spot in Spots.Candidates(_game, target, lo, hi).Where(p => _d.IsFree(p.X, p.Z)).Take(SpotsPerStep))
                {
                    _d.Place(spot.X, spot.Z);
                    if (await _d.Aim(target))
                    {
                        aimed = true;
                        if (Math.Abs(spot.X - start.X) > 1e-3 || Math.Abs(spot.Z - start.Z) > 1e-3)
                        {
                            Teleports++;
                        }
                        how += Inv($"spot ({spot.X:0.00}, {spot.Z:0.00}), ");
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
            if (_game.Elevation == 0)
            {
                var spot = Spots.Candidates(_game, target, lo, hi).FirstOrDefault()
                    ?? throw new PlaythroughFailed($"no working place {lo}-{hi} m from {target} at {_game.Kase!.Id}");
                Teleport(spot.X, spot.Z, $"aim fallback at {target}");
            }
            var hit = new Hit(_game.CaseIndex, target, target);
            var kase = _game.Kase?.Id;
            if (tool != null)
            {
                _game.UseHeldTool(hit, _d.Feet.X, _d.Feet.Z);
            }
            else
            {
                _game.InteractWith(hit, _d.Feet.X, _d.Feet.Z);
            }
            AimFallbacks++;
            _d.Log($"[Play] aim fallback: the aim ray found no {target} at {kase}; the rules' call of {keyName} instead");
            await _d.Frames(2);
            return how + $"aim fallback at {target}";
        }

        // Takes the missing items with the inventory: I, a click on each card, I again.
        private async Task Take(IEnumerable<string> ids)
        {
            var missing = ids.Distinct().Where(id => !_game.Equipped.Contains(id)).ToList();
            if (missing.Count > 0)
            {
                await _d.Press(PlayKey.Inventory);
                await Until(() => _flow.Dialog == Dialog.Inventory, 1, "I did not open the inventory");
                foreach (var id in missing)
                {
                    await _d.Click(PlayButton.Card, id);
                    Require(_game.Equipped.Contains(id), $"a click on the card {id} did not take it");
                }
                await ShotOnce("03b-inventory");
                await _d.Press(PlayKey.Inventory);
                await Until(() => _flow.Dialog == Dialog.None, 1, "I did not close the inventory");
            }
            await _d.Frames(2); // the rules check what is worn in play
        }

        // Walks toward the goal with W held, turning the view, for at most these seconds.
        private async Task Walk(FloorPoint goal, double seconds, bool stopAtStation)
        {
            _ahead = (double.MaxValue, double.MinValue);
            _d.Hold(PlayKey.Forward, true);
            for (var i = FramesOf(seconds); i > 0; i--)
            {
                double dx = goal.X - _d.Feet.X, dz = goal.Z - _d.Feet.Z;
                if (dx * dx + dz * dz < 0.25 * 0.25 || (stopAtStation && AtStation()))
                {
                    break;
                }
                _d.Look(PlayerMotion.YawTowards(dx, dz), 0);
                await _d.Frames(1);
                if (_d.Stride is { } ahead)
                {
                    _ahead = (Math.Min(_ahead.Least, ahead), Math.Max(_ahead.Most, ahead));
                }
            }
            _d.Hold(PlayKey.Forward, false);
            await _d.Frames(2);
        }

        private void Teleport(double x, double z, string why)
        {
            _d.Place(x, z);
            Teleports++;
            _d.Log(Inv($"[Play] teleport to ({x:0.00}, {z:0.00}): {why}"));
        }

        private void Face(StationData station) => _d.Look(YawTo(station), 0.1);

        // The heading from the feet to the station's first target.
        private double YawTo(StationData station)
        {
            var goal = station.Targets.Values.FirstOrDefault();
            return goal != null ? PlayerMotion.YawTowards(goal.X - _d.Feet.X, goal.Z - _d.Feet.Z) : 0;
        }

        private static PlayKey Digit(int number) => PlayKey.Digit1 + (number - 1);

        private int FramesOf(double seconds) => (int)Math.Ceiling(seconds / _d.FrameSeconds);

        private async Task Until(Func<bool> done, double seconds, string failure)
        {
            for (var i = FramesOf(seconds); i > 0 && !done(); i--)
            {
                await _d.Frames(1);
            }
            Require(done(), failure);
        }

        // Numbers with a dot in every language: scripts/unity.py reads the lines.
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
    /// Working places for a step, as version 3's class of the same name: at the station, in front of the target, at a distance inside the step's
    /// limits (the middle first), outside every live working zone, and those in a vicinity zone last. They go round the target from the
    /// side of the approach. Pure.
    /// </summary>
    public static class Spots
    {
        private const double Eps = 0.02;

        /// <summary>The places for work on <paramref name="name"/> of the current station at lo to hi metres.</summary>
        public static IEnumerable<FloorPoint> Candidates(RulesGame game, string name, double lo, double hi)
        {
            var station = game.Station;
            if (station == null || !station.Targets.TryGetValue(name, out var goal))
            {
                yield break;
            }
            var side = Math.Atan2(station.Approach.Z - goal.Z, station.Approach.X - goal.X);
            var mid = (lo + hi) / 2;
            var wants = new List<double> { mid };
            foreach (var f in new[] { 0.25, 0.5, 0.75 })
            {
                wants.Add(lo + (mid - lo) * f);
                wants.Add(mid + (hi - mid) * f);
            }
            var warnings = new List<FloorPoint>();
            foreach (var want in wants)
            {
                for (var k = 0; k <= 180; k += 4)
                {
                    foreach (var sign in k == 0 || k == 180 ? new[] { 1 } : new[] { 1, -1 })
                    {
                        if (Along(game, goal, side + sign * k * Math.PI / 180, want) is not { } p)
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

        // The place at this distance from the target in this direction (bisection), or null.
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
