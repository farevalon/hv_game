#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.RuntimeTests;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;

namespace HvGame.Simulated
{
    /// <summary>
    /// The pictures of every station (T-525): <c>--tour=stations</c>. The play-through's bot (<see cref="PlaythroughBot"/>) plays the run with the
    /// rules' own calls and without drawing. In front of each station and at each step that needs a hand, the simulated headset
    /// stands where the bot's feet are and takes the view: from the approach, then once with every tool, the right hand pointing at the
    /// step's target; of two stations also the summary, once both sleeves from above, and the kiosk's screen with the hand on it while the alarm is said. Every such step also asks whether the hand's ray finds the target from the working spot.
    /// <c>--tour=weather</c> stops after the first station's pictures, in a thunderstorm after those of the storm.
    /// "Reduce flashing" is on.
    /// </summary>
    public partial class SimulatedRun
    {
        /// <summary>Working spots tried with the hand before a target counts as out of its reach.</summary>
        private const int HandSpots = 4;

        /// <summary>Stations whose summary is kept (T-536): C10's has the longest texts and the longest last step, C02's says that the earths stay on.</summary>
        private static readonly string[] Summaries = { "C02", "C10" };

        /// <summary>After this station the arc suit is still worn: then the ends of both sleeves are kept (T-534), and of the bare forearms with every glove (T-555).</summary>
        private const string Sleeved = "C02";

        /// <summary>The tour has all its pictures.</summary>
        private sealed class TourOver : Exception;

        private async Task Tour(bool weatherOnly)
        {
            await WearHeadset();
            PictureSize(small: true);
            Require(Flow.Dialog == Dialog.Start, $"the start screen is not open ({Flow.Dialog})");
            var driver = new Tourist(this, weatherOnly);
            try
            {
                var report = await new PlaythroughBot().Play(driver);
                Require(report.Passed && report.Completed == Flow.Game.Cases.Count, "the run was not passed and complete");
            }
            catch (TourOver)
            {
            }
            Say($"tour: {driver.Reached} steps aimed at by the hand, {driver.Missed} not");
        }

        /// <summary>Small pictures between the ones that are kept: the software driver is slow.</summary>
        private static void PictureSize(bool small) =>
            ((OpenXRInterface)XRServer.FindInterface("OpenXR")).RenderTargetSizeMultiplier = small ? 1 : PictureScale;

        private async Task Keep(string name, bool bothEyes = false)
        {
            await Settle();
            PictureSize(small: false);
            await Frames(3);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Save(name, bothEyes);
            Covered(name);
            PictureSize(small: true);
        }

        /// <summary>The board of the open dialog, from its middle.</summary>
        private async Task KeepBoard(string name)
        {
            _look = null;
            Require(await Until(() => Rig.Screen!.Dialogs.Visible), $"no board for {name}");
            await Frames(3);
            _look = Rig.Screen!.Dialogs.GlobalPosition;
            await Frames(6);
            await Keep(name);
        }

        /// <summary>The hand points at the kiosk's screen, just where the alarm's message stood: that makes room (T-559).</summary>
        private async Task KeepAlarm()
        {
            var messages = Flow.Messages;
            var alarm = messages.Log.FirstOrDefault(m => m.Kind == "danger") ?? throw new SimulationFailed("no alarm was said");
            var again = messages.Add(alarm.Text, alarm.Kind, 600, alarm.Station); // it may be over by now: this driver is slow
            _rightAt = RightAt;
            var slot = _main.World!.Run.RouteStations[Flow.Game.CaseIndex]!.Slot;
            await Stand(new Vector3((float)slot.X, 1.2f, (float)slot.Z), point: false); // the picture of the approach
            await Settle();
            var kiosk = _main.World.FindChildren("*", "", true, false).OfType<AimArea>().First(a => a.Screen);
            _point = BoardCovers.BehindTheMessage(Rig.Screen!, kiosk, Rig.Camera.GlobalPosition);
            Require(await Until(() => Rig.AimedScreen), "the hand does not find the kiosk's screen");
            await Keep("scada-aimed");
            messages.Drop(m => m == again);
            _point = null;
        }

        /// <summary>
        /// Both hands held low, seen along the arms from above, without the boards: the ends of the sleeves at the elbow (T-534). Then the
        /// hands alone take off the suit, and the gloves change; the game's equipment stays.
        /// </summary>
        private async Task KeepSleeves()
        {
            Require(Flow.Game.Equipped.Contains("arc_suit"), "no arc suit is worn for the picture of the sleeves");
            var boards = Rig.Screen!.FindChildren("*", "", true, false).OfType<VisualInstance3D>().Select(v => (Board: v, v.Layers)).ToList();
            boards.ForEach(b => b.Board.Layers = 0);
            (_leftAt, _rightAt, _both) = (new Vector3(-0.15f, -0.5f, -0.35f), new Vector3(0.15f, -0.5f, -0.35f), new Vector3(0, 1, -1)); // the thumbs up, so the arms come from behind
            _look = Rig.Camera.GlobalPosition with { Y = 0 } + Ahead() * 0.9f;
            await Frames(10);
            await Settle();
            PictureSize(small: false);
            await Look("sleeves");
            var (left, right) = (Rig.Hands.Left, Rig.Hands.Right);
            var worn = right.Look!;
            WorkerLook Work(WorkerGloves gloves) => worn with { Suit = WorkerSuit.Work, Gloves = gloves };
            left.Dress(Work(WorkerGloves.Bare));
            right.Dress(Work(WorkerGloves.Insulating));
            await Look("forearms");
            left.Dress(Work(WorkerGloves.Leather));
            right.Dress(Work(WorkerGloves.Bare));
            await Look("forearms-leather");
            left.Dress(worn);
            right.Dress(worn);
            PictureSize(small: true);
            boards.ForEach(b => b.Board.Layers = b.Layers);
            (_leftAt, _rightAt, _both, _look) = (LeftAt, RightAt, null, null);
            await Frames(5);

            async Task Look(string name)
            {
                await Frames(3);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                Save(name, false);
            }
        }

        /// <summary>The head over the feet, looking at <paramref name="goal"/>, after the short fade.</summary>
        private async Task Stand(Vector3 goal, bool point)
        {
            (_look, _point) = (goal, point ? goal : null);
            Rig.Recentre(); // the bot put the feet somewhere else
            await Frames(HeadTrack.SettleFrames + 2);
            var clear = Time.GetTicksMsec() + 1000 * (XrComfort.BlinkSeconds + 0.1);
            Require(await Until(() =>
            {
                var head = Rig.Camera.GlobalPosition;
                var over = new Vector2(head.X - (float)Actions.X, head.Z - (float)Actions.Z).Length() < 0.05f;
                return over && Time.GetTicksMsec() > clear && (-Rig.Camera.GlobalBasis.Z).AngleTo(goal - head) < 0.05f;
            }), Text($"the head does not look at {goal} from the feet"));
        }

        /// <summary>The bot's driver: the pure layers, as in <c>PlaythroughTests</c>, with a stop wherever a view is wanted.</summary>
        private sealed class Tourist(SimulatedRun run, bool weatherOnly) : IPlayDriver
        {
            private readonly HashSet<string> _held = new(), _pressed = new(), _seen = new();
            private readonly Dictionary<(int, int), int> _tries = new();
            private Hit? _aimed;
            private bool _busy;

            public int Reached { get; private set; }

            public int Missed { get; private set; }

            public GameActions Actions => run.Actions;

            public UiFlow Flow => run.Flow;

            public double FrameSeconds => 1.0 / 60;

            public async Task Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    Actions.Step(Input(), FrameSeconds, Actions.Pitch < -1 ? null : _aimed); // looking at the floor
                    Flow.Tick(FrameSeconds);
                    _pressed.Clear();
                }
                await Arrive();
            }

            public async Task Press(string action)
            {
                _pressed.Add(action);
                await Frames(2);
            }

            public void Hold(string action, bool down) => _ = down ? _held.Add(action) : _held.Remove(action);

            public async Task Click(PlayButton button, string? item = null)
            {
                switch (button)
                {
                    case PlayButton.Start:
                        Flow.Start();
                        break;
                    case PlayButton.ContinueQuestion:
                        Flow.ContinueQuestion();
                        break;
                    case PlayButton.ContinueSummary:
                        if (Flow.Game.Kase is { } done && Summaries.Contains(done.Id))
                        {
                            Require(Flow.Summary is { Last.Length: > 0 }, $"the summary of {done.Id} does not repeat what the last step said");
                            await run.KeepBoard($"{done.Id}-summary");
                        }
                        var sleeved = Flow.Game.Kase?.Id == Sleeved;
                        Flow.ContinueSummary();
                        if (sleeved)
                        {
                            await run.KeepSleeves();
                        }
                        break;
                    case PlayButton.Card:
                        Flow.PickItem(item!);
                        break;
                }
                await Frames(2);
            }

            /// <summary>The view from the approach, once at every station.</summary>
            private async Task Arrive()
            {
                var game = Flow.Game;
                if (_busy || Flow.Dialog != Dialog.None || !game.Started || game.Paused || game.Finished || game.StormGoal != null
                    || game.Kase is not { } kase || game.Station is not { } station || !game.AtStation(Actions.X, Actions.Z) || !_seen.Add(kase.Id))
                {
                    return;
                }
                _busy = true;
                (Actions.Mover.X, Actions.Mover.Z) = (station.Approach.X, station.Approach.Z);
                var slot = run._main.World!.Run.RouteStations[game.CaseIndex]!.Slot;
                await run.Stand(new Vector3((float)slot.X, 1.2f, (float)slot.Z), point: false);
                await run.Keep($"{kase.Id}-approach");
                _busy = false;
            }

            public async Task<bool> Aim(string target)
            {
                var game = Flow.Game;
                if (target == Game.ShelterTarget)
                {
                    _aimed = new Hit(null, target, target);
                    await Frames(1);
                    return game.ActionFor(_aimed, Actions.X, Actions.Z).Kind == "shelter";
                }
                _aimed = new Hit(game.CaseIndex, target, target);
                await Frames(1);
                var at = game.Station!.Targets[target];
                if (!Aiming.InReach(game, _aimed, at.X, at.Z, Actions.X, Actions.Z) || game.ActionFor(_aimed, Actions.X, Actions.Z).Kind != "step")
                {
                    return false; // not a working spot, whatever the hand does
                }
                var tool = Tool(game);
                if (tool != null && game.Held != tool)
                {
                    await Press(InputBindings.Slot(game.ToolSlots.ToList().IndexOf(tool) + 1));
                }
                _busy = true;
                var goal = run._main.World!.FindChildren("*", "", true, false).OfType<AimArea>()
                    .Where(a => a.Hit?.Station == game.CaseIndex && a.Hit?.Target == target)
                    .Select(a => a.GetChildren().OfType<CollisionShape3D>().First().GlobalPosition).Cast<Vector3?>().FirstOrDefault()
                    ?? throw new SimulationFailed($"nothing to aim at for {target}");
                run._rightAt = RightAt;
                await run.Stand(goal, point: true);
                Task<bool> Finds() => run.Until(() => run.Rig.AimedHit is { } hit && game.ActionFor(hit, Actions.X, Actions.Z).Kind == "step", 15);
                var found = await Finds();
                if (!found)
                {
                    run._rightAt = RightNear; // as a person does in front of a door
                    found = await Finds();
                }
                var step = $"{game.Kase!.Id} {game.Step!.Id}";
                var hand = run.Rig.Pointer.GlobalPosition;
                if (!found)
                {
                    var key = (game.CaseIndex, game.StepIndex);
                    var tries = _tries[key] = _tries.GetValueOrDefault(key) + 1;
                    var first = run.Rig.AimedHit is { } other ? $"{other.Target ?? other.Label}" : "nothing";
                    Say(Text($"the hand does not find {step} {target} from ({Actions.X:0.00}, {Actions.Z:0.00}), {hand.DistanceTo(goal):0.00} m away: {first}"));
                    if (tries < HandSpots && game.Elevation == 0) // on a ladder there is only the one spot
                    {
                        _busy = false;
                        return false;
                    }
                    Missed++;
                    Say($"out of reach: {step} {target}");
                }
                else
                {
                    Reached++;
                    Say(Text($"hand on {step} {target}, {hand.DistanceTo(goal):0.00} m away, with {tool ?? "no tool"}{(run._rightAt == RightNear ? ", drawn back" : "")}"));
                }
                if (_seen.Add($"{game.Kase.Id}-{tool ?? "hand"}"))
                {
                    await run.Keep($"{game.Kase.Id}-{tool ?? "hand"}");
                }
                _busy = false;
                if (weatherOnly && game.StormPhase == null)
                {
                    throw new TourOver();
                }
                return true;
            }

            /// <summary>The tool that the current step needs and that can be in the hand.</summary>
            private static string? Tool(Game game) => game.Step switch
            {
                UseStep use => use.Tool,
                InteractStep step => step.Requires.FirstOrDefault(game.ToolSlots.Contains),
                _ => null,
            };

            /// <summary>The bot's own pictures, where the stations' do not show it.</summary>
            public async Task Shot(string name)
            {
                _busy = true;
                switch (name)
                {
                    case "05-emergency":
                        await run.KeepAlarm();
                        break;
                    case "06-scada":
                    case "11-in-the-van":
                        await run.KeepBoard(name[3..]);
                        if (name.EndsWith("van"))
                        {
                            throw new TourOver();
                        }
                        break;
                    case "09-storm":
                        var door = Flow.Game.StormGoal!;
                        await run.Stand(new Vector3((float)door.X, 1.4f, (float)door.Z), point: false);
                        await run.Keep("storm");
                        break;
                }
                _busy = false;
            }

            public void Log(string line) => GD.Print(line);

            private ActionFrame Input()
            {
                int? slot = null;
                for (var n = 1; n <= 9; n++)
                {
                    slot = _pressed.Contains(InputBindings.Slot(n)) ? n : slot;
                }
                return new ActionFrame
                {
                    Forward = _held.Contains(InputBindings.Forward) ? 1 : 0,
                    Interact = _pressed.Contains(InputBindings.Interact),
                    UseTool = _pressed.Contains(InputBindings.UseTool),
                    Inventory = _pressed.Contains(InputBindings.Inventory),
                    ToggleView = _pressed.Contains(InputBindings.ToggleView),
                    Pause = _pressed.Contains(InputBindings.Pause),
                    Slot = slot,
                };
            }
        }
    }
}
