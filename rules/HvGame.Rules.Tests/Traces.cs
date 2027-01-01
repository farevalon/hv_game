#nullable enable

using Newtonsoft.Json.Linq;

namespace HvGame.Rules.Tests
{
    /// <summary>
    /// The trace fixtures of scripts/traces.mjs (tests/parity/traces/*.json): one scripted run of the web game each,
    /// with the stations as the Game sees them, the inputs and game.js's outputs. <see cref="Replay"/> sets up the C#
    /// Game the same way and feeds it the same inputs.
    /// </summary>
    internal sealed class Trace
    {
        private Trace(string name, JObject json)
        {
            Name = name;
            Json = json;
        }

        /// <summary>Folder of the traces.</summary>
        public static string Folder => Path.Combine(RepoData.Root, "tests", "parity", "traces");

        /// <summary>Scenario names (file names without .json), sorted.</summary>
        public static IEnumerable<string> Names() =>
            Directory.GetFiles(Folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).OrderBy(n => n, StringComparer.Ordinal);

        /// <summary>Load one trace.</summary>
        public static Trace Load(string name) =>
            new Trace(name, JObject.Parse(File.ReadAllText(Path.Combine(Folder, name + ".json"))));

        /// <summary>The scenario name.</summary>
        public string Name { get; }

        /// <summary>The whole trace.</summary>
        public JObject Json { get; }

        /// <summary>The run's seed.</summary>
        public long Seed => Json.Value<long>("seed");

        /// <summary>The release the run plays, or null for the full pool (version 3, T-298).</summary>
        public string? Release => Json.Value<string?>("release");

        /// <summary>The run's weather (T-433), or null: a run of a version that shows none.</summary>
        public Weather? Weather(Pool pool) =>
            Json.Value<string?>("weather") is { } id ? Selection.RunWeather(pool, Seed, id) : null;

        /// <summary>The player chooses the order of the stations (T-438).</summary>
        public bool FreeOrder => Json.Value<bool?>("freeOrder") ?? false;

        /// <summary>Route index of the emergency.</summary>
        public int EmergencyIndex => Json.Value<int>("emergencyIndex");

        /// <summary>The recorded inputs with their outputs.</summary>
        public JArray Ops => (JArray)Json["ops"]!;

        /// <summary>The stations in route order (the emergency kiosk at <see cref="EmergencyIndex"/>), as recorded at the start.</summary>
        public List<StationData> Stations() => Json["stations"]!.Select(ReadStation).ToList();

        /// <summary>A recorded station without the trace's own fields (<c>case</c>, <c>slot</c>), read strictly.</summary>
        private static StationData ReadStation(JToken json)
        {
            var copy = (JObject)json.DeepClone();
            copy.Remove("case");
            copy.Remove("slot");
            return copy.ToObject<StationData>()!;
        }

        /// <summary>The recorded station of case <paramref name="id"/>, with its layout slot (an index, or "emergency").</summary>
        public (StationData Station, JToken Slot) StationOf(string id)
        {
            var json = Json["stations"]!.Single(s => s.Value<string>("case") == id);
            return (ReadStation(json), json["slot"]!);
        }

        /// <summary>The C# Game of this trace: the same seed, release, stations, background and start.</summary>
        public Game NewGame(Pool pool)
        {
            var (cases, emergency) = Selection.SelectRun(pool, Seed, Release);
            var stations = Stations();
            var emergencyStation = stations[EmergencyIndex];
            stations.RemoveAt(EmergencyIndex);
            return new Game(
                pool, cases, stations, Seed, Json["start"]!.ToObject<FloorPoint>()!,
                Json["background"]!.ToObject<List<LivePart>>(), emergency, emergencyStation, Weather(pool), FreeOrder);
        }
    }

    /// <summary>Feeds a trace's inputs to a C# Game and gives its outputs in the trace's JSON shapes.</summary>
    internal sealed class Replay
    {
        private readonly List<GameEvent> _events = new List<GameEvent>();
        private JArray _retarget = new JArray();

        public Replay(Game game)
        {
            Game = game;
            game.Emitted += OnEvent;
        }

        public Game Game { get; }

        /// <summary>What the last frame found, or null before the first.</summary>
        public UpdateResult? LastUpdate { get; private set; }

        /// <summary>Run one recorded input; returns {events, result, state} as the trace records them.</summary>
        public JObject Run(JObject op)
        {
            _events.Clear();
            _retarget = op["retarget"] as JArray ?? new JArray();
            var result = TraceJson.Ser(Execute(op));
            var output = new JObject
            {
                ["events"] = new JArray(_events.Select(TraceJson.Event)),
                ["result"] = result,
                ["state"] = State(Game),
            };
            if (op["views"] is JObject views)
            {
                output["views"] = Views(Game, views["at"]!.ToObject<FloorPoint>()!);
            }
            return output;
        }

        /// <summary>The view models at a checkpoint, as traces.mjs records them (T-191): the task panel with Guide me
        /// for the player at <paramref name="at"/>, the Guide-me labels and progress, and the SCADA screen.</summary>
        public static JObject Views(Game game, FloorPoint at)
        {
            var labels = TaskPanel.GuideLabels(game);
            return new JObject
            {
                ["at"] = TraceJson.Ser(at),
                ["taskPanel"] = TraceJson.Ser(TaskPanel.Model(game, at, guide: true)),
                ["guide"] = new JArray(labels.Select(TraceJson.Ser)),
                ["guideProgress"] = TraceJson.Ser(TaskPanel.Progress(labels)),
                ["scada"] = TraceJson.Ser(Scada.Model(game)),
            };
        }

        /// <summary>main.js re-reads a station's targets after each effect; the trace records the change with the
        /// effect event, and it is applied at the same moment here.</summary>
        private void OnEvent(GameEvent e)
        {
            _events.Add(e);
            foreach (var change in _retarget.Where(r => r.Value<int>("event") == _events.Count - 1))
            {
                var targets = Game.Stations[change.Value<int>("station")].Targets;
                foreach (var (name, target) in change["targets"]!.ToObject<Dictionary<string, Target>>()!)
                {
                    targets[name] = target;
                }
            }
        }

        private object? Execute(JObject op)
        {
            double X() => op.Value<double>("x");
            double Z() => op.Value<double>("z");
            Hit? HitOf(string key) => op[key]?.Type == JTokenType.Null ? null : op[key]!.ToObject<Hit>();
            switch (op.Value<string>("op"))
            {
                case "frame":
                    var update = Game.Update(op.Value<double>("dt"), X(), Z(), op.Value<bool?>("bumped") ?? false);
                    LastUpdate = update;
                    Game.CheckEquip();
                    var frame = new JObject { ["update"] = TraceJson.Ser(update), ["hint"] = Game.Hint(X(), Z()) };
                    if (op.ContainsKey("aim"))
                    {
                        var aim = HitOf("aim");
                        frame["e"] = TraceJson.Ser(Game.ActionFor(aim, X(), Z()));
                        frame["x"] = TraceJson.Ser(Game.UseAction(aim, X(), Z()));
                    }
                    return frame;
                case "e":
                    return Game.InteractWith(HitOf("hit"), X(), Z());
                case "x":
                    return Game.UseHeldTool(HitOf("hit"), X(), Z());
                case "c":
                    Game.ClimbDown(X(), Z());
                    return null;
                case "toggle":
                    return Game.ToggleItem(op.Value<string>("id")!);
                case "slot":
                    return Game.SelectSlot(op.Value<int>("n"));
                case "q":
                    return Game.NextTool();
                case "hold":
                    return Game.Hold(op.Value<string?>("id"));
                case "wheel":
                    return Game.CycleTool(op.Value<double>("direction"));
                case "answer":
                    return Game.Answer(op.Value<int>("index"));
                case "close":
                    Game.CloseQuestion();
                    return null;
                case "next":
                    Game.NextCase();
                    return null;
                default:
                    throw new InvalidOperationException($"unknown trace op {op["op"]}");
            }
        }

        /// <summary>The state the trace records after each input.</summary>
        public static JObject State(Game game)
        {
            var state = Common(game);
            if (game.Weather != null)
            {
                state["weatherStopped"] = game.WeatherStopped;
            }
            if (game.FreeOrder)
            {
                state["started"] = game.Started;
            }
            if (game.StormPhase != null)
            {
                state["storm"] = game.StormPhase;
            }
            return state;
        }

        private static JObject Common(Game game) => new JObject
        {
            ["caseIndex"] = game.CaseIndex,
            ["stepIndex"] = game.StepIndex,
            ["lives"] = game.Lives,
            ["score"] = game.Score,
            ["points"] = new JArray(game.Results.Select(r => r.Points)),
            ["completed"] = new JArray(game.Results.Select(r => r.Completed)),
            ["penalties"] = new JArray(game.Results.Select(r => r.Events.Count)),
            ["held"] = game.Held,
            ["equipped"] = new JArray(game.Equipped),
            ["elevation"] = game.Elevation,
            ["routeTime"] = game.RouteTime,
            ["emergencyTime"] = game.EmergencyTime,
            ["deathTime"] = game.DeathTime,
            ["arrived"] = game.Arrived,
            ["paused"] = game.Paused,
            ["finished"] = game.Finished,
            ["gameOver"] = game.GameOver,
            ["timeUp"] = game.TimeUp,
            ["outages"] = game.Outages,
        };
    }
}
