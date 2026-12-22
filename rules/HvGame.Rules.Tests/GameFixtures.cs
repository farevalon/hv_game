using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HvGame.Rules.Tests
{
    /// <summary>
    /// Shared set-ups of the Game tests, mirroring the helpers of tests/js/game.test.mjs (makeGame, plain stations,
    /// makeEmergencyGame ...). Station geometry is hand-built as there; safety values and step distances come from
    /// the pool.
    /// </summary>
    internal static class GameFixtures
    {
        private static Pool? _pool;

        /// <summary>The exported pool, loaded once per test run (the Game never changes it).</summary>
        public static Pool GamePool => _pool ??= RepoData.Pool;

        public static Case CaseById(string id) => GamePool.Cases.Single(c => c.Id == id);

        public static Emergency EmergencyById(string id) => GamePool.Emergencies.Single(e => e.Id == id);

        public static T StepById<T>(Case kase, string id) where T : Step => (T)kase.Steps.Single(s => s.Id == id);

        public static string? TargetOf(Step step) => step switch
        {
            InteractStep i => i.Target,
            UseStep u => u.Target,
            _ => null,
        };

        public static Vec3 V(double x, double y, double z) => new Vec3(x, y, z);

        public static Box B(double x0, double y0, double z0, double x1, double y1, double z1) =>
            new Box(V(x0, y0, z0), V(x1, y1, z1));

        /// <summary>A station with every interact/use target of the case at <paramref name="at"/> (Node's plain()).</summary>
        public static StationData Plain(Case kase, double x = 0, double y = 1, double z = 0, FloorPoint? approach = null)
        {
            var station = new StationData { Approach = approach ?? new FloorPoint(0, 0) };
            foreach (var target in kase.Steps.Select(TargetOf).OfType<string>().Distinct())
            {
                station.Targets[target] = new Target(x, y, z);
            }
            return station;
        }

        /// <summary>A case built from JSON fields, like the hand-written cases of the Node tests.</summary>
        public static Case MakeCase(object fields) => JObject.FromObject(fields).ToObject<Case>()!;

        /// <summary>A step built from JSON fields.</summary>
        public static JObject StepJson(object fields) => JObject.FromObject(fields);

        /// <summary>Every event of a game, in order.</summary>
        public sealed class Recorder
        {
            public Recorder(Game game) => game.Emitted += Events.Add;

            public List<GameEvent> Events { get; } = new List<GameEvent>();

            public IEnumerable<GameEvent> Named(string name) => Events.Where(e => e.Name == name);

            public bool Any(string name) => Events.Any(e => e.Name == name);

            public List<string> Says => Named("say").Select(e => e.Arg<string>(0)).ToList();

            public string LastSay => Says.Last();

            public List<string> Names => Events.Select(e => e.Name).ToList();
        }

        /// <summary>
        /// makeGame(): C07 (five safety rules) at the origin, one live 24 kV feeder 3.05 m up, its interact targets
        /// 0.1 m apart; start 8 m away.
        /// </summary>
        public static (Game Game, Case Kase, Recorder Events) MakeGame()
        {
            var kase = CaseById("C07");
            var station = new StationData
            {
                Live = { new LivePart { Label = "feeder", Voltage = "hv24", Deenergisable = true, Box = B(-0.5, 3.05, -0.2, 0.5, 3.15, 0.2) } },
                Approach = new FloorPoint(0, 0),
            };
            var i = 0;
            foreach (var step in kase.Steps.OfType<InteractStep>())
            {
                station.Targets[step.Target] = new Target(i++ * 0.1, 1, 0);
            }
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 8));
            return (game, kase, new Recorder(game));
        }

        /// <summary>makeEmergencyGame(): C01 (no PPE or tools) and E02, everything at the origin.</summary>
        public static (Game Game, Case Kase, Emergency Emergency, Recorder Events) MakeEmergencyGame(string emergencyId = "E02")
        {
            var kase = CaseById("C01");
            var emergency = EmergencyById(emergencyId);
            var game = new Game(GamePool, new[] { kase }, new[] { Plain(kase) }, 1, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: Plain(emergency));
            return (game, kase, emergency, new Recorder(game));
        }

        /// <summary>finishCurrentCase(): play the current case right, everything at the origin.</summary>
        public static void FinishCurrentCase(Game game)
        {
            while (game.Step != null)
            {
                var before = (game.CaseIndex, game.StepIndex);
                switch (game.Step)
                {
                    case ChooseStep choose:
                        game.Interact(0, 0);
                        game.Answer(choose.Answer);
                        game.CloseQuestion();
                        break;
                    case EquipStep equip:
                        foreach (var id in equip.Items)
                        {
                            game.ToggleItem(id);
                        }
                        game.CheckEquip();
                        break;
                    default:
                        game.Interact(0, 0);
                        break;
                }
                if ((game.CaseIndex, game.StepIndex) == before && game.Step != null)
                {
                    throw new InvalidOperationException($"step {game.Step.Id} cannot be finished from the origin");
                }
            }
        }

        /// <summary>makeSpreadGame(): C07 with its targets 3 m apart plus a decoy; at c07-disconnect with the kit on.</summary>
        public static (Game Game, Recorder Events) MakeSpreadGame()
        {
            var kase = CaseById("C07");
            var station = new StationData
            {
                Approach = new FloorPoint(0, 0),
                Targets =
                {
                    ["isolator"] = new Target(0, 1, 0), ["lock"] = new Target(0, 1, 3), ["test_point"] = new Target(0, 1, -3),
                    ["earth_switch"] = new Target(3, 1, 0), ["cover"] = new Target(3, 1, 3), ["decoy"] = new Target(-3, 1, 0),
                },
            };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 0));
            var events = new Recorder(game);
            game.StepIndex = kase.Steps.ToList().FindIndex(s => s.Id == "c07-disconnect");
            foreach (var id in kase.Steps.OfType<EquipStep>().First().Items)
            {
                game.Equipped.Add(id);
            }
            return (game, events);
        }

        /// <summary>
        /// boxGame(): a synthetic case with one step on a 2 m wide cabinet at the origin facing +z (its target point is
        /// the centre of the front face). <paramref name="step"/> overrides the step's fields.
        /// </summary>
        public static (Game Game, Target Cabinet, Recorder Events, Hit Hit) BoxGame(object step)
        {
            var fields = JObject.FromObject(new
            {
                id = "cy-1", text = "Open the cabinet", target = "cabinet", min_m = 0.3, max_m = 0.8,
                requires = Array.Empty<string>(), done_text = "Open.",
            });
            fields.Merge(JObject.FromObject(step));
            var kase = MakeCase(new
            {
                id = "CY", title = "Cabinet", voltage = "lv460", station = "lv_panel_460", briefing = "", recommendation = "",
                common_mistake = "", sources = new[] { "test" }, steps = new[] { fields },
            });
            var cabinet = new Target(0, 1, 0.25, B(-1, 0, -0.25, 1, 2, 0.25), new FloorPoint(0, 1));
            var station = new StationData { Targets = { ["cabinet"] = cabinet }, Approach = new FloorPoint(0, 2) };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 2));
            return (game, cabinet, new Recorder(game), new Hit(0, "cabinet", "cabinet"));
        }

        /// <summary>Round-trip helper: serialise with game.js's JSON names and read back.</summary>
        public static T RoundTrip<T>(T value) => JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value))!;
    }
}
