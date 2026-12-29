#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-301: the play-through bot of CI's Windows run, played here on the pure layers (<c>GameActions.Step</c> with
    /// <see cref="ActionFrame"/>s, <c>UiFlow</c>, the rules) without Godot: it must reach the report of v2.0 and full-pool runs
    /// with every step done right and no aim fallback (the pure aim always finds the target), so a failure in CI points
    /// at the Godot player, its input or its aim, not at the script.
    /// </summary>
    public class PlaythroughTests
    {
        /// <summary>A driver without Godot: frames are <c>GameActions.Step</c> calls, clicks are the panels' calls.</summary>
        internal sealed class PureDriver : IPlayDriver
        {
            private readonly HashSet<string> _held = new();
            private readonly HashSet<string> _pressed = new();
            private Hit? _aimed;

            public PureDriver(RunPlan run, string? release)
            {
                Actions = new GameActions(run);
                Flow = new UiFlow(run.Game, run.Game.Seed, release, new UserSettings(new MemorySettingsStore()));
                Actions.Blocks = () => Flow.BlocksPlay;
                Actions.UiKeyPressed += (key, number) => Flow.Command(key, number);
            }

            public GameActions Actions { get; }

            public UiFlow Flow { get; }

            public double FrameSeconds => 1.0 / 60;

            public List<string> Lines { get; } = new();

            public Task Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    Actions.Step(Frame(), FrameSeconds, Actions.Pitch < -1 ? null : _aimed); // looking at the floor
                    Flow.Tick(FrameSeconds);
                    _pressed.Clear();
                    EachFrame?.Invoke(this);
                }
                return Task.CompletedTask;
            }

            public async Task Press(string action)
            {
                _pressed.Add(action);
                await Frames(2);
            }

            public void Hold(string action, bool down)
            {
                if (down)
                {
                    _held.Add(action);
                }
                else
                {
                    _held.Remove(action);
                }
            }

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
                        Flow.ContinueSummary();
                        break;
                    case PlayButton.Card:
                        Flow.PickItem(item!);
                        break;
                }
                await Frames(2);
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
                var goal = game.Station!.Targets[target];
                return Aiming.InReach(game, _aimed, goal.X, goal.Z, Actions.X, Actions.Z) // the rig's limit (T-369)
                    && game.ActionFor(_aimed, Actions.X, Actions.Z).Kind == "step";
            }

            /// <summary>Looks at the run where CI takes a picture.</summary>
            public Action<string, PureDriver>? Look { get; init; }

            /// <summary>Runs after every frame.</summary>
            public Action<PureDriver>? EachFrame { get; init; }

            public Task Shot(string name)
            {
                Look?.Invoke(name, this);
                return Task.CompletedTask;
            }

            public void Log(string line) => Lines.Add(line);

            private ActionFrame Frame()
            {
                int? slot = null;
                for (var n = 1; n <= 9; n++)
                {
                    if (_pressed.Contains(InputBindings.Slot(n)))
                    {
                        slot = n;
                    }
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

        internal static (PlaythroughBot Bot, PureDriver Driver, Report Report) PlaySeed(long seed, string? release, string? weather = null, bool freeOrder = false,
            Action<string, PureDriver>? look = null, Action<PureDriver>? eachFrame = null)
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var run = RunPlan.ForSeed(pool, seed, release, weather == null ? null : Selection.RunWeather(pool, seed, weather), freeOrder);
            var driver = new PureDriver(run, release) { Look = look, EachFrame = eachFrame };
            var bot = new PlaythroughBot();
            var report = bot.Play(driver).GetAwaiter().GetResult();
            return (bot, driver, report);
        }

        /// <summary>The seeds of the full-pool traces: between them every case and every emergency (T-297).</summary>
        private static readonly long[] PoolSeeds = { 1, 3, 28, 30 };

        [Test]
        public void ThePoolSeedsPlayEveryCaseAndEmergency()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var played = PoolSeeds.SelectMany(s => RunPlan.ForSeed(pool, s).Game.Cases).Select(c => c.Id).Distinct();
            Assert.That(played, Is.EquivalentTo(pool.Cases.Cast<Case>().Concat(pool.Emergencies).Select(c => c.Id)));
        }

        [TestCase(42, "v2.0")]
        [TestCase(1, "v2.0")]
        [TestCase(7, "v2.0")]
        [TestCase(1, null)]
        [TestCase(3, null)]
        [TestCase(28, null)]
        [TestCase(30, null)]
        [TestCase(42, "v2.0", "haze", true)] // T-434, T-442: each weather, guided and in free choice
        [TestCase(1, "v2.0", "normal", true)]
        [TestCase(8, "v2.0", "heavy_rain", true)]
        [TestCase(6, "v2.0", "thunderstorm", true)]
        [TestCase(6, "v2.0", "thunderstorm", false)] // T-449: to the van, guided and in free choice
        [TestCase(42, "v2.0", "thunderstorm", false)]
        [TestCase(28, null, "thunderstorm", false)]
        [TestCase(30, null, "thunderstorm", true)]
        [TestCase(3, "v2.0", "extreme_heat", true)]
        [TestCase(7, "v2.0", "snow", true)]
        [TestCase(7, "v2.0", "snow", false)]
        [TestCase(28, null, "heavy_rain", false)]
        [TestCase(30, null, "snow", true)]
        [TestCase(1, null, "extreme_heat", true)]
        [TestCase(3, null, "volcanic_ash", true)] // T-456
        [TestCase(7, "v2.0", "volcanic_ash", false)]
        public void TheBotPlaysARunToAPassedReport(long seed, string? release, string? weather = null, bool freeOrder = false)
        {
            var (bot, driver, report) = PlaySeed(seed, release, weather, freeOrder);
            var lines = string.Join("\n", driver.Lines);
            Assert.That(driver.Flow.Dialog, Is.EqualTo(Dialog.Report), lines);
            Assert.That(report.GameOver || report.TimeUp, Is.False, lines);
            Assert.That(report.Completed, Is.EqualTo(driver.Flow.Game.Cases.Count), lines);
            Assert.That(report.Passed, Is.True, lines);
            Assert.That(bot.AimFallbacks, Is.Zero, lines);
            Assert.That(bot.Walked, Is.GreaterThan(1.0), "W held 1.5 s walks about 3.3 m unless blocked");
            Assert.That(driver.Lines, Has.Some.StartsWith("[Play] report: "));
            Assert.That(driver.Lines, Has.Some.StartsWith("[Play] walked "));
            var game = driver.Flow.Game;
            Assert.That(report.Weather, Is.EqualTo(weather));
            Assert.That(bot.Sheltered, Is.EqualTo(weather == "thunderstorm"), lines);
            Assert.That(driver.Lines, Has.None.Contains("not reached on foot"), "the yellow line to the van is free");
            Assert.That(game.WeatherAsked, Has.Count.EqualTo(game.WeatherQuestions), "every question of the weather was asked and answered");
            if (freeOrder)
            {
                var regular = game.Cases.Where(c => c is not Emergency).Select(c => c.Title).ToList();
                var played = driver.Flow.Report!.Rows.Select(r => r.Title).Where(regular.Contains).ToList();
                Assert.That(played, Is.EqualTo(regular.Take(1).Concat(regular.Skip(1).Reverse())), "the report has the stations as played");
            }
        }
    }
}
