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

        /// <summary>finishCurrentCase(): complete the current case so NextCase moves on.</summary>
        public static void FinishCurrentCase(Game game)
        {
            // Shortcut until the step rules (Game.Steps.cs) exist: the state completeStep leaves after the last step.
            game.StepIndex = game.Kase!.Steps.Count;
            game.Results[game.CaseIndex].Completed = true;
            game.Paused = true;
        }

        /// <summary>Round-trip helper: serialise with game.js's JSON names and read back.</summary>
        public static T RoundTrip<T>(T value) => JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(value))!;
    }
}
