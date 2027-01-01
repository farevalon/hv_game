#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using HvGame.SceneData.Tests;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>
    /// T-419: the bot of CI's play-through plays whole runs on the scene data here, without Unity: the keys do what the panels do with
    /// them, the feet move among the footprints, and the aim ray meets the same bodies that the builder makes colliders from. It must
    /// reach a passed report with no aim fallback, so a failure in CI points at the player, its input or its panels.
    /// </summary>
    public class PlaythroughTests
    {
        private static readonly Lazy<SceneFile> Scene =
            new(() => SceneLoader.Load(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "scene.json"))));

        /// <summary>The player without Unity; a frame is what the player, <c>GameRunner</c> and <c>DesktopUi</c> do in it.</summary>
        private sealed class PureDriver : IPlayDriver
        {
            private readonly RunPlan _plan;
            private readonly string _label;
            private readonly BodyRay _ray;
            private readonly FootprintMover _mover;
            private readonly List<(SceneBody Body, AimCandidate What)> _bodies;
            private readonly HeldMove _held = new();
            private UiFlow? _flow;
            private bool _forward;
            private float _yaw, _pitch; // Unity's axes

            public PureDriver(RunPlan plan, string label)
            {
                (_plan, _label, _ray) = (plan, label, new BodyRay(plan));
                var scene = plan.Scene!;
                _mover = new FootprintMover(PlayerMotion.Limit(plan.Layout.AreaM)) { X = plan.Spawn.X, Z = plan.Spawn.Z, Obstacles = scene.Obstacles() };
                _yaw = plan.Axes.Heading(plan.Spawn.Yaw);
                _bodies = SceneAiming.All(scene).ToList();
                plan.Game.Emitted += OnEvent;
            }

            public List<string> Lines { get; } = new();

            public List<string> Shots { get; } = new();

            /// <summary>Looks at the run at each picture.</summary>
            public Action<string, UiFlow>? Seen { get; init; }

            public bool InHeadset => false;

            /// <summary>The aim ray meets nothing.</summary>
            public bool Blind { get; init; }

            /// <summary>Continue on the question card does nothing.</summary>
            public bool ContinueIsStuck { get; init; }

            public string? StartScreen => _flow == null ? _label : null;

            public UiFlow? Flow => _flow;

            public FloorPoint Feet => new(_mover.X, _mover.Z);

            public ViewMode View { get; private set; } = ViewMode.Third;

            /// <summary>The worker glides, as in T-483.</summary>
            public bool Glides { get; init; }

            public double? Stride => View == ViewMode.First ? null : Glides ? 0.1 : 0.4 * Math.Sin(2 * Math.PI * (_mover.X + _mover.Z) / 1.75);

            public double FrameSeconds => 1.0 / 60;

            public bool IsFree(double x, double z) => _mover.IsFree(x, z);

            public void Place(double x, double z)
            {
                Assert.That(_plan.Game.Elevation, Is.Zero, "the feet are placed on the ground only");
                (_mover.X, _mover.Z) = (x, z);
            }

            public void Look(double yaw, double pitch) => (_yaw, _pitch) = (_plan.Axes.Heading((float)yaw), (float)pitch);

            public Task Frames(int n)
            {
                for (var i = 0; i < n && _flow != null; i++)
                {
                    var game = _plan.Game;
                    var play = !_flow.BlocksPlay;
                    var (sx, sy) = _held.Allow(play && !game.Dying, 0, _forward ? 1 : 0);
                    var bumped = false;
                    if (play && game.Elevation == 0)
                    {
                        var (ux, uz) = PlayerMotion.Step(sx, sy, _yaw, false, (float)FrameSeconds);
                        var (dx, dz) = _plan.Axes.Ground(ux, uz);
                        _mover.Move(dx, dz);
                        bumped = _mover.Bumped;
                    }
                    game.Update(play ? FrameSeconds : 0, _mover.X, _mover.Z, bumped);
                    if (play)
                    {
                        game.CheckEquip();
                    }
                    _flow.Tick(FrameSeconds);
                }
                return Task.CompletedTask;
            }

            public async Task Press(PlayKey key)
            {
                var game = _plan.Game;
                var flow = _flow!;
                switch (key)
                {
                    case PlayKey.Inventory:
                        flow.Command(UiKey.Inventory);
                        break;
                    case >= PlayKey.Digit1 when flow.BlocksPlay:
                        flow.Command(UiKey.Number, key - PlayKey.Digit1 + 1);
                        break;
                    case PlayKey.Interact when flow.BlocksPlay:
                        flow.Command(UiKey.Interact);
                        break;
                    case PlayKey.Interact when Aimed() is { Kind: AimKind.Screen }:
                        flow.ToggleScada();
                        break;
                    case PlayKey.Interact:
                        game.InteractWith(Aiming.HitFor(game, Aimed()), _mover.X, _mover.Z);
                        break;
                    case PlayKey.UseTool when !flow.BlocksPlay:
                        game.UseHeldTool(Aiming.HitFor(game, Aimed()), _mover.X, _mover.Z);
                        break;
                    case PlayKey.View when !flow.BlocksPlay:
                        View = View == ViewMode.First ? ViewMode.Third : ViewMode.First;
                        break;
                    case >= PlayKey.Digit1:
                        game.SelectSlot(key - PlayKey.Digit1 + 1);
                        break;
                }
                await Frames(2);
            }

            public void Hold(PlayKey key, bool down)
            {
                Assert.That(key, Is.EqualTo(PlayKey.Forward));
                _forward = down;
            }

            public async Task Click(PlayButton button, string? item = null)
            {
                switch (button)
                {
                    case PlayButton.Start:
                        _flow = new UiFlow(_plan.Game, _label, new UserSettings(new MemorySettingsStore()));
                        break;
                    case PlayButton.ContinueQuestion when !ContinueIsStuck:
                        _flow!.ContinueQuestion();
                        break;
                    case PlayButton.ContinueSummary:
                        _flow!.ContinueSummary();
                        break;
                    case PlayButton.Card:
                        _flow!.PickItem(item!);
                        break;
                }
                await Frames(2);
            }

            public async Task<bool> Aim(string target)
            {
                var game = _plan.Game;
                if (target == HvGame.Rules.Game.ShelterTarget)
                {
                    return await LookAtOne(b => b.What.Kind == AimKind.Shelter,
                        aimed => game.ActionFor(Aiming.HitFor(game, aimed), _mover.X, _mover.Z).Kind == "shelter");
                }
                return await LookAtOne(b => b.What.Station == game.CaseIndex && Aiming.TargetOf(game, b.What) == target,
                    aimed => game.ActionFor(Aiming.HitFor(game, aimed), _mover.X, _mover.Z).Kind == "step");
            }

            public Task<bool> AimAtScreen() => LookAtOne(b => b.What.Kind == AimKind.Screen, aimed => aimed is { Kind: AimKind.Screen });

            private async Task<bool> LookAtOne(Func<(SceneBody Body, AimCandidate What), bool> of, Func<AimCandidate?, bool> found)
            {
                foreach (var at in _bodies.Where(of).Select(b => b.Body.Box()).OfType<PlacedBox>().Select(b => SceneAxes.Point(b.Pose.At)))
                {
                    var eye = Eye();
                    double dx = at.X - eye.X, dy = at.Y - eye.Y, dz = at.Z - eye.Z;
                    (_yaw, _pitch) = (PlayerMotion.YawTowards(dx, dz), (float)Math.Clamp(Math.Atan2(-dy, Math.Sqrt(dx * dx + dz * dz)), -PlayerMotion.MaxPitch, PlayerMotion.MaxPitch));
                    await Frames(2);
                    if (found(Aimed()))
                    {
                        return true;
                    }
                }
                return false;
            }

            public Task Shot(string name)
            {
                Shots.Add(name);
                if (_flow != null)
                {
                    Seen?.Invoke(name, _flow);
                }
                return Task.CompletedTask;
            }

            public void Log(string line) => Lines.Add(line);

            private Point3 Eye()
            {
                var (x, z) = _plan.Axes.Ground(_mover.X, _mover.Z);
                return new Point3(x, _plan.Game.Elevation + PlayerMotion.EyeHeight, z);
            }

            private AimCandidate? Aimed()
            {
                if (Blind)
                {
                    return null;
                }
                var way = new Point3(Math.Sin(_yaw) * Math.Cos(_pitch), -Math.Sin(_pitch), Math.Cos(_yaw) * Math.Cos(_pitch));
                return Aiming.FirstInReach(_plan.Game, _ray.Cast(Eye(), way), _mover.X, _mover.Z);
            }

            // GameRunner and DeathSequence.
            private void OnEvent(GameEvent e)
            {
                var scene = _plan.Scene!;
                switch (e.Name)
                {
                    case "effect":
                        scene.ApplyEffect(Convert.ToInt32(e.Args[0]), (string)e.Args[1]!);
                        _mover.Obstacles = scene.Obstacles();
                        if (_plan.Game.Elevation == 0)
                        {
                            _mover.StepOut((x, z) => _plan.Game.VerdictAt(x, z) is Verdict.Ok or Verdict.Warning);
                        }
                        break;
                    case "climb":
                        var climb = e.Arg<ClimbInfo>(0);
                        scene.Climb(climb);
                        (_mover.X, _mover.Z) = (climb.X, climb.Z);
                        break;
                    case "electrocuted":
                        Assert.Fail($"electrocuted at {_plan.Game.Kase?.Id}\n{string.Join("\n", Lines)}");
                        break;
                }
            }
        }

        /// <summary>T-483: all was right but the legs, and no test saw it.</summary>
        [Test]
        public void AWorkerWhoGlidesFailsTheRun()
        {
            var bot = new PlaythroughBot();
            var error = Assert.ThrowsAsync<PlaythroughFailed>(() => bot.Play(Driver(42, "v2.0", glides: true)));
            Assert.That(error!.Message, Does.Contain("glides"));
        }

        private static PureDriver Driver(long seed, string? release, bool blind = false, bool stuck = false, bool glides = false,
            string? weather = null, bool freeOrder = false, Action<string, UiFlow>? seen = null)
        {
            var pool = RepoData.Pool;
            var (cases, emergency) = Selection.SelectRun(pool, seed, release);
            return new PureDriver(RunPlan.For(pool, cases, emergency, seed, Scene.Value,
                weather == null ? null : Selection.RunWeather(pool, seed, weather), freeOrder), $"seed {seed}") { Blind = blind, ContinueIsStuck = stuck, Glides = glides, Seen = seen };
        }

        /// <summary>The seeds of the whole pool's traces: between them every case and every emergency.</summary>
        private static readonly long[] PoolSeeds = { 1, 3, 28, 30 };

        [Test]
        public void ThePoolSeedsPlayEveryCaseAndEmergency()
        {
            var pool = RepoData.Pool;
            var played = PoolSeeds.Select(s => Selection.SelectRun(pool, s, null)).SelectMany(r => r.Item1.Append(r.Item2)).Select(c => c.Id).Distinct();
            Assert.That(played, Is.EquivalentTo(pool.Cases.Concat(pool.Emergencies).Select(c => c.Id)));
        }

        [TestCase(42, "v2.0")]
        [TestCase(1, "v2.0")]
        [TestCase(7, "v2.0")]
        [TestCase(1, null)]
        [TestCase(3, null)]
        [TestCase(28, null)]
        [TestCase(30, null)]
        [TestCase(42, "v2.0", "haze", true)] // T-446: each weather, guided and in free choice, as in version 3
        [TestCase(1, "v2.0", "normal", true)]
        [TestCase(8, "v2.0", "heavy_rain", true)]
        [TestCase(6, "v2.0", "thunderstorm", true)]
        [TestCase(3, "v2.0", "extreme_heat", true)]
        [TestCase(7, "v2.0", "snow", true)]
        [TestCase(7, "v2.0", "snow", false)]
        [TestCase(28, null, "heavy_rain", false)]
        [TestCase(30, null, "snow", true)]
        [TestCase(1, null, "extreme_heat", true)]
        [TestCase(6, "v2.0", "thunderstorm", false)]
        [TestCase(5, "v2.0", "volcanic_ash", true)]
        [TestCase(3, null, "volcanic_ash", false)]
        public void TheBotPlaysARunToAPassedReport(long seed, string? release, string? weather = null, bool freeOrder = false)
        {
            var driver = Driver(seed, release, weather: weather, freeOrder: freeOrder);
            var bot = new PlaythroughBot();
            var report = bot.Play(driver).GetAwaiter().GetResult();
            var lines = string.Join("\n", driver.Lines);
            var game = driver.Flow!.Game;
            Assert.That(driver.Flow.Dialog, Is.EqualTo(Dialog.Report), lines);
            Assert.That(PlaythroughBot.IsComplete(report, game.Cases.Count), lines);
            Assert.That(report.Percent, Is.EqualTo(100), lines);
            Assert.That(report.Lives, Is.EqualTo(report.MaxLives), lines);
            Assert.That(bot.AimFallbacks, Is.Zero, lines);
            Assert.That(bot.AimedSteps, Is.GreaterThan(5), lines);
            Assert.That(bot.Walked, Is.GreaterThan(1.0), "W held 1.5 s walks about 3.3 m unless something is in the way");
            Assert.That(driver.Lines, Has.Some.StartsWith("[Play] reached station 1"), "on foot");
            var shots = new[] { "01-start", "02-walk", "03-station", "03a-question", "03b-inventory", "03c-target", "04-summary", "05-emergency", "06-scada", "99-report" };
            Assert.That(driver.Shots, Is.SupersetOf(shots).And.Unique, lines);
            Assert.That(report.Weather, Is.EqualTo(weather));
            Assert.That(bot.Sheltered, Is.EqualTo(weather == "thunderstorm"), lines);
            Assert.That(lines, Does.Not.Contain("not reached on foot"));
            Assert.That(game.WeatherAsked, Has.Count.EqualTo(game.WeatherQuestions), "every question of the weather was asked and answered");
            if (freeOrder)
            {
                var regular = game.Cases.Where(c => c is not Emergency).Select(c => c.Title).ToList();
                var played = driver.Flow.Report!.Rows.Select(r => r.Title).Where(regular.Contains).ToList();
                Assert.That(played, Is.EqualTo(regular.Take(1).Concat(regular.Skip(1).Reverse())), "the report has the stations as played");
                Assert.That(driver.Shots, Has.Member("08-free-choice"));
            }
        }

        /// <summary>Line, beacon, marker, panel, header and pause screen lead to the van, in both orders and without Guide me (T-450).</summary>
        [Test]
        public void EveryCueLeadsToTheVan([Values] bool free)
        {
            var driver = Driver(42, "v2.0", weather: "thunderstorm", freeOrder: free, seen: (name, flow) =>
            {
                var game = flow.Game;
                if (name == "09-storm")
                {
                    ToTheVan(flow);
                }
                else if (name == "11-in-the-van")
                {
                    Assert.That((flow.Dialog, flow.StormMark), Is.EqualTo((Dialog.Question, (GuideLabel?)null)));
                    InTheVan(flow);
                }
                else if (name == "12-after-the-storm")
                {
                    Assert.That(WeatherView.Of(game)!.Label, Is.EqualTo("After a thunderstorm"));
                    Assert.That(RunChoice.Conditions(game), Does.StartWith("Weather: After a thunderstorm"));
                    Assert.That(flow.TaskPanelNow().Storm, Is.False);
                }
            });
            new PlaythroughBot().Play(driver).GetAwaiter().GetResult();
            Assert.That(driver.Shots, Is.SupersetOf(new[] { "09-storm", "10-van", "11-in-the-van", "12-after-the-storm" }));
        }

        /// <summary>T-515: the picture has the cone over the target and the words of the vicinity zone.</summary>
        [Test]
        public void OnePictureShowsTheConeAndTheVicinityZone()
        {
            PureDriver? driver = null;
            var step = "";
            driver = Driver(42, "v2.0", seen: (name, flow) =>
            {
                if (name == "03c-target")
                {
                    var (game, feet) = (flow.Game, driver!.Feet);
                    step = $"{game.Kase!.Id} {game.Step!.Id}";
                    Assert.That(RouteCues.Cone(game, feet.X, feet.Z, 0), Is.Not.Null);
                    Assert.That(HudModel.Of(game, game.Update(0, feet.X, feet.Z), "").Zone.Text, Does.Contain("⚠").And.Contain("VICINITY ZONE"));
                }
            });
            new PlaythroughBot().Play(driver).GetAwaiter().GetResult();
            Assert.That(step, Is.Not.Empty);
            TestContext.Out.WriteLine(step);
        }

        /// <summary>In the van nothing sends the player there again or offers a station.</summary>
        private static void InTheVan(UiFlow flow)
        {
            var game = flow.Game;
            Assert.That(game.StormPhase, Is.EqualTo("sheltered"));
            var panel = flow.TaskPanelNow(new FloorPoint(-2, 8.6));
            Assert.That((panel.Storm, panel.Alarm, panel.Emergency, panel.Choosing), Is.EqualTo((true, true, false, false)));
            Assert.That((panel.Progress, panel.Title, panel.Now), Is.EqualTo((TaskPanelView.StormHeading, TaskPanelView.SafeTitle, WeatherView.InTheVan)));
            Assert.That(panel.Steps, Is.Empty);
            Assert.That(panel.Weather!.PanelText, Is.EqualTo("Weather: Thunderstorm. Wait in the closed van until the storm has passed."));
            Assert.That(WeatherView.Of(game)!.Advice, Is.EqualTo(WeatherView.InTheVan));
            var hud = HudModel.Of(game, null, "seed 42");
            Assert.That((hud.Header, hud.Storm, hud.Step), Is.EqualTo((HudModel.StormHeader, true, $"▶ {WeatherView.InTheVan}")));
            Assert.That(flow.PauseNow.Title, Is.EqualTo(WeatherView.InTheVan));
            Assert.That(RunChoice.Conditions(game), Does.Not.Contain("press E"));
        }

        private static void ToTheVan(UiFlow flow)
        {
            var game = flow.Game;
            var goal = game.StormGoal!;
            Assert.That(RouteCues.Beacon(game, 5, -5), Is.EqualTo((goal.X, 0.03, goal.Z)));
            Assert.That(RouteCues.Beacon(game, goal.X, goal.Z), Is.Null, "there");
            Assert.That(RouteCues.Cone(game, 5, -5, 0), Is.Null);
            Assert.That((flow.StormMark!.Text, flow.StormMark.State), Is.EqualTo(("!", "current")));
            Assert.That(RouteCues.ShelterSpot(game.Shelter!).Y, Is.GreaterThan(game.Shelter!.Box.Max.Y + 0.5));
            var legs = RouteCues.StormLine(goal);
            Assert.That((RouteCues.LineWidthM, RouteCues.LineLiftM), Is.EqualTo((SiteDimensions.RouteWidthM, SiteDimensions.RouteLiftM)));
            Assert.That(legs, Has.Count.InRange(1, goal.Path.Count - 1));
            Assert.That(legs.Sum(l => l.LengthM), Is.GreaterThan(3));
            Assert.That(legs.Select(l => l.Y), Is.All.LessThan(0.02));

            var panel = flow.TaskPanelNow(new FloorPoint(5, -5));
            Assert.That((panel.Storm, panel.Alarm, panel.Emergency, panel.Choosing), Is.EqualTo((true, true, false, false)));
            Assert.That((panel.Progress, panel.Title, panel.Now), Is.EqualTo((TaskPanelView.StormHeading, "Closed van", goal.Text)));
            Assert.That(panel.Steps, Is.Empty);
            var hud = HudModel.Of(game, null, "seed 42");
            Assert.That((hud.Header, hud.Storm, hud.Step), Is.EqualTo((HudModel.StormHeader, true, $"▶ {goal.Text}")));
            Assert.That(flow.PauseNow.Title, Is.EqualTo(goal.Text));

            var hit = Aiming.HitFor(game, new AimCandidate(AimKind.Shelter));
            var aim = Aiming.PromptAction(game, hit, goal.X, goal.Z);
            Assert.That((aim.Prompt, Aiming.Emphasised(aim)), Is.EqualTo(($"E: get into the {goal.Label}", true)));
        }

        /// <summary>Without an aim the run still ends, and says how often it had no aim.</summary>
        [Test]
        public void ABlindAimIsLoggedAndCounted()
        {
            var driver = Driver(42, "v2.0", blind: true);
            var bot = new PlaythroughBot();
            bot.Play(driver).GetAwaiter().GetResult();
            Assert.That(bot.AimedSteps, Is.Zero);
            Assert.That(bot.AimFallbacks, Is.GreaterThan(5));
            Assert.That(driver.Lines.Count(l => l.StartsWith("[Play] aim fallback:")), Is.EqualTo(bot.AimFallbacks));
        }

        [Test]
        public void AButtonThatDoesNothingFailsTheRun()
        {
            var error = Assert.ThrowsAsync<PlaythroughFailed>(() => new PlaythroughBot().Play(Driver(42, "v2.0", stuck: true)));
            Assert.That(error!.Message, Does.Contain("Continue did not close the question"));
        }

        [Test]
        public void OnlyAPassedAndWholeRunIsComplete()
        {
            static Report Of(bool passed, int done, bool over = false, bool up = false) => new() { Passed = passed, Completed = done, GameOver = over, TimeUp = up };
            Assert.That(PlaythroughBot.IsComplete(Of(true, 6), 6));
            Assert.That(PlaythroughBot.IsComplete(Of(false, 6), 6), Is.False);
            Assert.That(PlaythroughBot.IsComplete(Of(true, 5), 6), Is.False);
            Assert.That(PlaythroughBot.IsComplete(Of(true, 6, over: true), 6), Is.False);
            Assert.That(PlaythroughBot.IsComplete(Of(true, 6, up: true), 6), Is.False);
        }
    }
}
