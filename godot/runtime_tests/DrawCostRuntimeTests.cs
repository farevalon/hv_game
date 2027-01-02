#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-308: how much the Quest 3 app draws at every station and in every weather that adds something, counted from the scene
    /// (<see cref="DrawCost"/>), and that it stays inside this project's budget (docs/godot-v3-vr.md, How much is drawn). The stations are
    /// played to their end by the rules, because signs, padlocks, earth leads and covers only appear then. Where CI has a renderer
    /// (godot-draw-cost.yml) the counts are compared with the renderer's own. Nothing here measures time: only the headset can.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class DrawCostRuntimeTests
    {
        /// <summary>
        /// The project's budget for the draw calls of one picture, all included; not a limit of Meta's. Meta's ranges for the Quest 3 are 700-1000 for a
        /// light, 400-600 for a medium and 200-300 for a busy simulation (developers.meta.com/horizon/documentation/unity/unity-perf). This game has rules,
        /// a few rays and no moving bodies: a medium one at most. The budget is the lower end of that range, which leaves room for what a count cannot
        /// see. With a reason written in the docs it may be raised, up to <see cref="HighestBudget"/>.
        /// </summary>
        private const int Budget = 400;

        /// <summary>The upper end of the medium range: no budget goes above it. High, the player's own choice with live shadows, has all of it.</summary>
        private const int HighestBudget = 600;

        /// <summary>The same for triangles: the lower and the upper end of Meta's 1.3 to 1.8 million on the same page.</summary>
        private const long TriangleBudget = 1_300_000, HighestTriangleBudget = 1_800_000;

        /// <summary>
        /// What the boards of play may draw together in the turn of the left hand's board, as the renderer counted it: 81 (84 before T-532), and a message (5) and the camera's
        /// board (12) if they are new just then. The panels are 2D and cannot be counted without a renderer: <see cref="TheRendererDrawsWhatWasCounted"/> checks it.
        /// </summary>
        private const int BoardDraws = 105;

        /// <summary>
        /// The same for what may be drawn in the frame of the camera's picture: a new message (measured 5) or the board that shows the picture (12). The left
        /// hand's board is never drawn in that frame (<see cref="XrTurns"/>, and <see cref="TheHandsBoardAndTheCamerasPictureTakeTurns"/>).
        /// </summary>
        private const int SmallBoardDraws = 20;

        private const int Directions = 16;

        /// <summary>The distance between the standing places that are tried all over the site, metres.</summary>
        private const double GridM = 2;

        /// <summary>The directions in which a view is compared with the renderer, besides the camera's picture.</summary>
        private const int CompareDirections = 4;

        /// <summary>The row of the table for these places.</summary>
        private const string Anywhere = "anywhere inside the fence";

        private const float EyesM = 1.65f, HandsM = 1.2f, Down = -0.17f; // a glance 10 degrees down
        private static readonly string[] Weathers = { "normal", "heavy_rain", "thunderstorm", "snow", "volcanic_ash" }; // haze and extreme heat draw no more than normal weather

        private static bool Renders => DisplayServer.GetName() != "headless";

        /// <summary>A run in the headset, in play, with everything the hands and the boards can show.</summary>
        private sealed class Scene
        {
            public WorldRoot World = null!;
            public UiRoot Ui = null!;
            public XrScreen Screen = null!;
            public Camera3D Eyes = null!, Heat = null!;
            public List<Drawn> All = new();
            private HashSet<Node> _extras = new();
            private List<Drawn> _world = new(), _heat = new();

            public RunPlan Run => World.Run;

            public static async Task<Scene> Of(IReadOnlyList<Case> cases, Emergency emergency, string weather)
            {
                var pool = RuntimeWorld.Pool();
                var run = RunPlan.For(pool, cases, emergency, 42, Selection.RunWeather(pool, 42, weather));
                var settings = new UserSettings(new XrSettings(new MemorySettingsStore())) { Guide = true }; // its marks are drawn too
                var scene = new Scene { World = WorldRoot.Build(run, headset: true), Ui = new UiRoot() };
                scene.World.Headset!.Input = () => default;
                scene.World.Headset.Camera.Position = new Vector3(0, EyesM, 0.1f);
                scene.Screen = XrScreen.For(scene.Ui, new XrSettings(new MemorySettingsStore()));
                await RuntimeWorld.Add(scene.Screen);
                scene.Ui.Attach(run.Game, 42, null, settings);
                scene.World.Connect(scene.Ui);
                await RuntimeWorld.Add(scene.World);
                scene.World.Film?.SetProcess(false); // PlayTo wipes: never between a count and its picture
                scene.Ui.Flow!.Start();
                if (scene.World.Storm != null)
                {
                    scene.Ui.ShowStorm("near", 90); // rain, dark clouds and the van
                }
                run.Game.Equipped.Add(ViewfinderModel.Tool);
                run.Game.Held = ViewfinderModel.Tool;
                (run.Game.RouteTime, run.Game.EmergencyTime) = (1e6, 1e6); // counting takes longer than a shift
                scene.Eyes = DrawCost.Probe(scene.World);
                scene.Heat = DrawCost.Probe(scene.World, heat: true);
                await RuntimeWorld.Frames(3);
                return scene;
            }

            public async Task Show(QualityLevel level, bool drawn = false)
            {
                World.SetQuality(level);
                await RuntimeWorld.Frames(2);
                if (drawn) // the count leaves the warm-up out by itself; the renderer cannot
                {
                    foreach (var warm in RuntimeWorld.All<WarmUp>(World).Cast<Node>().Concat(RuntimeWorld.All<ToolWarmUp>(World)))
                    {
                        warm.QueueFree();
                    }
                    await RuntimeWorld.Frames(1);
                }
                Count();
            }

            public void Count()
            {
                All = DrawCost.Collect(World, Screen);
                // Hands, tool, ray, teleport, shade, the boards' faces and the two cues at a station: counted in every view, whether they show now or not.
                var cues = World.Cues!;
                _extras = All.Select(d => (Node)d.Node).Where(n => World.Headset!.IsAncestorOf(n) || Screen.IsAncestorOf(n) || cues.Beacon == n || cues.Cone == n).ToHashSet();
                _extras.ExceptWith(All.Select(d => (Node)d.Node).Where(n => World.Headset!.Worker.IsAncestorOf(n))); // the body is not seen in the headset
                _world = All.Where(d => d.Shown && (d.Layers & Eyes.CullMask) != 0 && !_extras.Contains(d.Node)).ToList();
                _heat = All.Where(d => d.Shown && (d.Layers & Heat.CullMask) != 0).ToList();
            }

            /// <summary>
            /// Plays on, by the rules' own steps, until station <paramref name="index"/> of the route is the current one (the number of stations: until
            /// all are finished), and calls <paramref name="each"/> with the current station before its first and after every step.
            /// </summary>
            public async Task PlayTo(int index, Action<int>? each = null)
            {
                var game = Run.Game;
                var left = 400; // steps, far more than a route has
                while (game.CaseIndex < index)
                {
                    var i = game.CaseIndex;
                    each?.Invoke(i); // the film of ash or snow still lies on this station
                    World.Film?._Process(AshPlan.WipeS);
                    while (!game.Results[i].Completed)
                    {
                        if (--left < 0)
                        {
                            throw new InvalidOperationException($"{game.Cases[i].Id} does not end: step {game.StepIndex + 1}, storm {game.StormPhase}, paused {game.Paused}, finished {game.Finished}");
                        }
                        if (game.StormPhase == "near") // into the van first; its question is the step then
                        {
                            game.InteractWith(new Hit(null, Game.ShelterTarget, game.Shelter!.Label, game.Shelter.Info), game.Shelter.Approach.X, game.Shelter.Approach.Z);
                        }
                        game.CompleteStep();
                        World.Film?._Process(AshPlan.WipeS); // a station with a question about the weather is wiped after the answer
                        await RuntimeWorld.Frames(1);
                        Count();
                        each?.Invoke(i);
                    }
                    if (i == game.Cases.Count - 1)
                    {
                        return; // the report would end the run
                    }
                    game.NextCase();
                    await RuntimeWorld.Frames(3);
                    Count();
                }
            }

            /// <summary>Places all over the site where a player can stand, every <see cref="GridM"/> metres.</summary>
            public IEnumerable<Vector3> Grid()
            {
                var mover = World.Actions.Mover;
                var n = (int)(mover.Limit / GridM);
                return from x in Enumerable.Range(-n, 2 * n + 1)
                       from z in Enumerable.Range(-n, 2 * n + 1)
                       where mover.IsFree(x * GridM, z * GridM)
                       select new Vector3((float)(x * GridM), 0, (float)(z * GridM));
            }

            public Cost Extras() => All.Where(d => _extras.Contains(d.Node)).Aggregate(default(Cost), (sum, d) => sum + d.Colour);

            /// <summary>The start and each station's approach, with the direction towards the station.</summary>
            public IEnumerable<(string Name, Vector3 Feet, float Yaw, StationPlan? Plan)> Places()
            {
                yield return ("start", new Vector3((float)Run.Spawn.X, 0, (float)Run.Spawn.Z), (float)Run.Spawn.Yaw, null);
                for (var i = 0; i < Run.RouteStations.Count; i++)
                {
                    var plan = Run.RouteStations[i]!;
                    var (x, z) = plan.Approach;
                    yield return ($"{(i == Run.Game.EmergencyIndex ? "kiosk" : Run.Game.Cases[i].Id)} {Run.Game.Cases[i].Station}", new Vector3((float)x, 0, (float)z),
                        (float)PlayerMotion.YawTowards(x, z, plan.Slot.X, plan.Slot.Z), plan);
                }
            }

            public static Transform3D Pose(Vector3 feet, float yaw, float height) =>
                new(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, Down), feet + Vector3.Up * height);

            /// <summary>What the headset draws of the world from <paramref name="feet"/> towards <paramref name="yaw"/>, without <see cref="Extras"/>.</summary>
            public Cost View(Vector3 feet, float yaw)
            {
                Eyes.GlobalTransform = Pose(feet, yaw, EyesM);
                return DrawCost.Seen(_world, Eyes);
            }

            /// <summary>The things of <see cref="View"/>.</summary>
            public IEnumerable<Drawn> InView(Vector3 feet, float yaw)
            {
                Eyes.GlobalTransform = Pose(feet, yaw, EyesM);
                return DrawCost.InView(_world, Eyes);
            }

            public Cost HeatView(Vector3 feet, float yaw)
            {
                Heat.GlobalTransform = Pose(feet, yaw, HandsM);
                return DrawCost.Seen(_heat, Heat);
            }

            public Cost Shadows(QualityLevel level) => World.Sun.ShadowEnabled
                ? Enumerable.Repeat(DrawCost.ShadowMap(All, Eyes.CullMask), GraphicsQuality.Of(level).ShadowSplits).Aggregate(default(Cost), (a, b) => a + b) : default;

            public async Task Leave()
            {
                RuntimeWorld.Tree.Root.RemoveChild(World);
                RuntimeWorld.Tree.Root.RemoveChild(Screen);
                World.QueueFree();
                Screen.QueueFree();
                await RuntimeWorld.Frames(1);
            }
        }

        /// <summary>The other tests are on the desktop, and their root shows the world.</summary>
        [AfterTest]
        public void LeaveNothingBehind()
        {
            Wording.InHeadset = false;
            RuntimeWorld.Tree.Root.Disable3D = false;
        }

        private static float Turned(int i) => i * Mathf.Tau / Directions;

        /// <summary>
        /// Three routes with all twelve cases, then the five stations that <paramref name="heavy"/> names, in both orders, and the five that draw most
        /// before their steps. What a view costs depends on which stations stand together and where: these are samples of the possible routes.
        /// </summary>
        private static IEnumerable<IReadOnlyList<Case>> Routes(Pool pool, Func<IReadOnlyList<string>>? heavy = null)
        {
            yield return pool.Cases.Take(5).ToList();
            yield return pool.Cases.Skip(5).Take(5).ToList();
            yield return pool.Cases.Skip(10).Concat(pool.Cases.Take(3)).ToList();
            if (heavy != null)
            {
                foreach (var ids in new[] { heavy(), heavy().Reverse().ToList(), new[] { "C10", "C11", "C09", "C12", "C07" } })
                {
                    yield return ids.Select(id => pool.Cases.Single(c => c.Id == id)).ToList();
                }
            }
        }

        private static readonly List<string> Report = new();

        private static void Tell(string line)
        {
            GD.Print($"[Draw] {line}");
            Report.Add(line);
            if (OS.GetEnvironment("HVGAME_DRAW_COST") is { Length: > 0 } file)
            {
                System.IO.File.WriteAllLines(file, Report);
            }
        }

        private static string K(long triangles) => (triangles / 1000.0).ToString("0", CultureInfo.InvariantCulture) + "k";

        /// <summary>What one place costs at most: towards its station, in the worst direction, the camera's picture there, and what is added in every view.</summary>
        private sealed class Row
        {
            public Cost At, Worst, Heat, Added;

            /// <summary>The most one picture can take: the world, the hands, and either the largest board drawn anew or the camera's picture.</summary>
            public Cost All => Worst + Added + new Cost(Math.Max(BoardDraws, Heat.Draws + SmallBoardDraws), Heat.Triangles);
        }

        /// <summary>The dearest view of all at low or medium quality, and what it is made of.</summary>
        private sealed class Dearest
        {
            public long Value;
            public List<string> Lines = new();

            public void Try(long value, Func<IEnumerable<string>> lines)
            {
                if (value > Value)
                {
                    (Value, Lines) = (value, lines().ToList());
                }
            }
        }

        [TestCase(Timeout = 360000)]
        public async Task EveryViewStaysInsideTheBudget()
        {
            var pool = RuntimeWorld.Pool();
            var (weight, places) = (new Dictionary<string, int>(), int.MaxValue);
            var (byDraws, byTriangles) = (new Dearest(), new Dearest());
            var tooMuch = new List<string>();
            List<string>? heavy = null;
            IReadOnlyList<string> Heaviest() => heavy ??= weight.OrderByDescending(w => w.Value).ThenBy(w => w.Key, StringComparer.Ordinal).Take(5).Select(w => w.Key).ToList();
            foreach (var weather in Weathers)
            {
                var rows = new SortedDictionary<string, Dictionary<QualityLevel, Row>>(StringComparer.Ordinal);
                var route = 0;
                foreach (var cases in Routes(pool, Heaviest))
                {
                    var scene = await Scene.Of(cases, pool.Emergencies[Math.Min(route++, pool.Emergencies.Count - 1)], weather);
                    var (game, added) = (scene.Run.Game, default(Cost));
                    var stations = scene.Places().ToList(); // the start, then the route

                    void Judge(QualityLevel level, string name, Vector3 feet, float yaw, string when)
                    {
                        var turns = Enumerable.Range(0, Directions).Select(i => scene.View(feet, yaw + Turned(i))).ToList();
                        var heat = Enumerable.Range(0, Directions).Select(i => scene.HeatView(feet, yaw + Turned(i))).Aggregate(Cost.Most);
                        var levels = rows.TryGetValue(name, out var known) ? known : rows[name] = new Dictionary<QualityLevel, Row>();
                        var row = levels.TryGetValue(level, out var old) ? old : levels[level] = new Row();
                        var here = new Row { At = turns[0], Worst = turns.Aggregate(Cost.Most), Heat = heat, Added = added };
                        (row.At, row.Worst, row.Heat, row.Added) = (Cost.Most(row.At, here.At), Cost.Most(row.Worst, here.Worst), Cost.Most(row.Heat, heat), Cost.Most(row.Added, added));
                        var all = here.All;
                        string Where(int turn) => $"{weather} {level}, {when}, {name} ({feet.X:0.0}, {feet.Z:0.0}) towards {Mathf.PosMod(Mathf.RadToDeg(yaw + Turned(turn)), 360):0} deg, nearest "
                            + $"{stations.Skip(1).MinBy(p => p.Feet.DistanceTo(feet)).Name}: {all.Draws} / {K(all.Triangles)} all together";
                        if (level != QualityLevel.High)
                        {
                            var (d, t) = (turns.FindIndex(c => c.Draws == here.Worst.Draws), turns.FindIndex(c => c.Triangles == here.Worst.Triangles));
                            byDraws.Try(all.Draws, () => Parts(scene, feet, yaw + Turned(d)).Prepend($"most draw calls | {Where(d)}"));
                            byTriangles.Try(all.Triangles, () => Parts(scene, feet, yaw + Turned(t)).Prepend($"most triangles | {Where(t)}"));
                        }
                        var (most, mostTriangles) = level == QualityLevel.High ? (HighestBudget, HighestTriangleBudget) : (Budget, TriangleBudget);
                        if (all.Draws > most || all.Triangles > mostTriangles)
                        {
                            tooMuch.Add($"{weather} {level}, {when}, {name} ({feet.X:0.0}, {feet.Z:0.0}): {all.Draws} draw calls, {all.Triangles} triangles");
                        }
                    }
                    void Station(int i) => Judge(QualityLevel.Medium, stations[i + 1].Name, stations[i + 1].Feet, stations[i + 1].Yaw, "in play");

                    // The whole site at every quality, from all places.
                    async Task Everywhere(string when)
                    {
                        foreach (var level in new[] { QualityLevel.Low, QualityLevel.High, QualityLevel.Medium })
                        {
                            await scene.Show(level);
                            added = scene.Extras() + scene.Shadows(level);
                            foreach (var (name, feet, yaw, _) in stations)
                            {
                                Judge(level, name, feet, yaw, when);
                            }
                            if (level != QualityLevel.Low) // it draws no more than medium
                            {
                                var grid = scene.Grid().ToList();
                                places = Math.Min(places, grid.Count);
                                foreach (var feet in grid)
                                {
                                    Judge(level, Anywhere, feet, 0, when);
                                }
                            }
                        }
                    }

                    await scene.Show(QualityLevel.Medium);
                    added = scene.Extras();
                    await scene.PlayTo(game.EmergencyIndex, Station);
                    await Everywhere("emergency");
                    await scene.PlayTo(game.Cases.Count, Station);
                    AssertThat(game.Results.All(r => r.Completed)).IsTrue();
                    await Everywhere("all finished");
                    if (heavy == null)
                    {
                        for (var i = 0; i < game.Cases.Count; i++)
                        {
                            var root = scene.World.Stations[i]!.Root;
                            weight[game.Cases[i].Id] = i == game.EmergencyIndex ? 0
                                : scene.All.Where(d => d.Shown && (d.Layers & scene.Eyes.CullMask) != 0 && root.IsAncestorOf(d.Node)).Sum(d => d.Colour.Draws);
                        }
                    }
                    await scene.Leave();
                }
                foreach (var (name, levels) in rows)
                {
                    foreach (var (level, row) in levels)
                    {
                        Tell($"{weather} | {level} | {name} | at {row.At.Draws} / {K(row.At.Triangles)} | worst {row.Worst.Draws} / {K(row.Worst.Triangles)}, see-through {row.Worst.SeeThrough} / {K(row.Worst.SeeThroughTriangles)}, cut {row.Worst.Cut}"
                            + $" | heat {row.Heat.Draws} / {K(row.Heat.Triangles)} | hands, boards, shadows {row.Added.Draws} / {K(row.Added.Triangles)} | all {row.All.Draws} / {K(row.All.Triangles)}");
                    }
                }
                AssertThat(rows.Count).IsEqual(1 + pool.Cases.Count + 1 + 1); // the start, the stations, the kiosk and the grid
                AssertThat(rows.Values.All(levels => levels.Count >= 2)).IsTrue();
            }
            Tell($"the heaviest five: {string.Join(" ", heavy!)}; at least {places} places on the grid");
            byDraws.Lines.Concat(byTriangles.Lines).ToList().ForEach(Tell);
            AssertThat(places).IsGreater(40);
            AssertThat(byDraws.Value).IsGreater(Budget / 2); // something was counted
            AssertThat(tooMuch.Count).OverrideFailureMessage($"{tooMuch.Count} views above the project's budget of {Budget} draw calls and {TriangleBudget} triangles (high: {HighestBudget} and {HighestTriangleBudget}). "
                + $"Draw less, or raise the budget to at most {HighestBudget} and {HighestTriangleBudget} with the reason written in docs/godot-v3-vr.md. {string.Join("; ", tooMuch.Take(12))}").IsEqual(0);
        }

        /// <summary>What a view of <paramref name="scene"/> is made of: the film of ash or snow, then the largest parts of the world without it.</summary>
        private static IEnumerable<string> Parts(Scene scene, Vector3 feet, float yaw)
        {
            string Part(Drawn d) => string.Join("/", scene.World.GetPathTo(d.Node).ToString().Split('/').Take(2));
            var seen = scene.InView(feet, yaw).ToList();
            var film = seen.Aggregate(default(Cost), (sum, d) => sum + d.Film);
            var parts = seen.GroupBy(Part).Select(g => (Name: g.Key, Draws: g.Sum(d => d.Colour.Draws - d.Film.Draws), Triangles: g.Sum(d => d.Colour.Triangles - d.Film.Triangles))).ToList();
            var wiped = scene.World.Stations.Where((s, i) => s != null && AshPlan.Clean(scene.Run.Game, i)).Select(s => s!.Root).ToList();
            var clean = seen.Where(d => wiped.Any(root => root.IsAncestorOf(d.Node))).Aggregate(default(Cost), (sum, d) => sum + d.Film);
            yield return $"part | the film on everything | {film.Draws} / {K(film.Triangles)}, of it on stations that are wiped clean {clean.Draws} / {K(clean.Triangles)}";
            foreach (var whole in parts.GroupBy(p => p.Name.Split('/')[0]).OrderByDescending(g => g.Sum(p => p.Draws)).Take(12))
            {
                yield return $"part | {whole.Key} | {whole.Sum(p => p.Draws)} / {K(whole.Sum(p => p.Triangles))}";
            }
            foreach (var part in parts.OrderByDescending(p => p.Draws).Take(12).Union(parts.OrderByDescending(p => p.Triangles).Take(10)))
            {
                yield return $"part of it | {part.Name} | {part.Draws} / {K(part.Triangles)}";
            }
            foreach (var one in seen.OrderByDescending(d => d.Colour.Triangles - d.Film.Triangles).Take(8))
            {
                yield return $"mesh | {scene.World.GetPathTo(one.Node)} | {one.Colour.Draws - one.Film.Draws} / {K(one.Colour.Triangles - one.Film.Triangles)}";
            }
        }

        [TestCase(Timeout = 300000)]
        public async Task TheTexturesAreCompressedAndFewMegabytes()
        {
            var pool = RuntimeWorld.Pool();
            var all = new Dictionary<string, (long Bytes, bool Compressed, bool Imported)>();
            foreach (var weather in new[] { "normal", "snow" })
            {
                var painted = 0L;
                foreach (var cases in Routes(pool))
                {
                    var scene = await Scene.Of(cases, pool.Emergencies[0], weather);
                    await scene.Show(QualityLevel.High); // with every map
                    var pictures = DrawCost.Textures(scene.World, scene.World.Environment.Sky.SkyMaterial);
                    foreach (var (name, picture) in pictures.Where(p => p.Value.Imported))
                    {
                        all[name] = picture;
                    }
                    painted = Math.Max(painted, pictures.Values.Where(p => !p.Imported).Sum(p => p.Bytes));
                    if (weather == "snow" && cases[0] == pool.Cases[0])
                    {
                        foreach (var (name, picture) in pictures.Where(p => !p.Value.Imported).OrderByDescending(p => p.Value.Bytes).Take(6))
                        {
                            Tell($"painted | {weather} | {name} | {picture.Bytes / 1024} KiB");
                        }
                    }
                    await scene.Leave();
                }
                Tell($"painted while the game starts, {weather}: {painted / 1048576.0:0.0} MiB");
            }
            foreach (var (name, picture) in all.OrderByDescending(p => p.Value.Bytes))
            {
                Tell($"texture | {name} | {picture.Bytes / 1024} KiB | {(picture.Compressed ? "compressed" : "plain")}");
            }
            Tell($"textures from files: {all.Values.Sum(p => p.Bytes) / 1048576.0:0.0} MiB");
            // The hazard stripes (512 x 512, with relief) and the toolbox (128 x 128) come from version 1's folder as they are; all others are compressed.
            AssertThat(all.Values.Count(p => p.Compressed)).IsGreater(15);
            AssertThat(all.Values.Where(p => !p.Compressed).Sum(p => p.Bytes)).IsLess(3L << 20);
        }

        [TestCase(Timeout = 1400000)]
        public async Task TheRendererDrawsWhatWasCounted()
        {
            if (!Renders)
            {
                Tell("not compared: no renderer"); // godot-draw-cost.yml runs it with one, and fails without the line at the end
                return;
            }
            RuntimeWorld.Tree.Root.Disable3D = true; // only the probes' pictures matter
            var pool = RuntimeWorld.Pool();
            var (draws, triangles, views, shadowed, low, scenes) = (0L, 0L, 0, 0, 0, 0);
            var all = default(Cost);
            var (off, wrong) = (new List<(int By, string View)>(), (Draws: 0.0, Triangles: 0.0));
            async Task<(int Draws, long Triangles)> Rendered(Camera3D camera)
            {
                var view = (SubViewport)camera.GetViewport();
                view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                await RuntimeWorld.PostDraw();
                var rid = view.GetViewportRid();
                int Info(RenderingServer.ViewportRenderInfoType type, RenderingServer.ViewportRenderInfo what) => RenderingServer.ViewportGetRenderInfo(rid, type, what);
                return (Info(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)
                    + Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame),
                    Info(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame)
                    + (long)Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame));
            }
            async Task Compare(Scene scene, string weather, QualityLevel level, string when, string name, Vector3 feet, float yaw)
            {
                foreach (var (heat, turn) in Enumerable.Range(0, CompareDirections).Select(i => (false, i * Mathf.Tau / CompareDirections)).Append((true, 0f)))
                {
                    var camera = heat ? scene.Heat : scene.Eyes;
                    camera.GlobalTransform = Scene.Pose(feet, yaw + turn, heat ? HandsM : EyesM);
                    scene.Count();
                    var counted = DrawCost.Seen(scene.All, camera, d => !d.Idle);
                    var drawn = await Rendered(camera);
                    var view = $"{weather} {level}, {when}, {name}{(heat ? " heat" : $" +{Mathf.RadToDeg(turn):0} deg")}";
                    if (scene.World.Sun.ShadowEnabled && !heat)
                    {
                        var most = counted + scene.Shadows(level);
                        Tell($"live shadows | {view} | counted {counted.Draws} + at most {most.Draws - counted.Draws} | drawn {drawn.Draws} | triangles at most {K(most.Triangles)}, drawn {K(drawn.Triangles)}");
                        AssertThat(drawn.Draws).IsLessEqual(most.Draws + 2);
                        shadowed++;
                        continue;
                    }
                    views++;
                    draws += drawn.Draws;
                    all += counted;
                    triangles += drawn.Triangles;
                    low += counted.Draws < drawn.Draws || counted.Triangles < drawn.Triangles ? 1 : 0;
                    if (counted.Draws != drawn.Draws || counted.Triangles != drawn.Triangles)
                    {
                        off.Add((Math.Abs(counted.Draws - drawn.Draws), $"{view}: counted {counted.Draws} / {counted.Triangles}, drawn {drawn.Draws} / {drawn.Triangles}"));
                    }
                    wrong = (Math.Max(wrong.Draws, Math.Abs(counted.Draws - drawn.Draws) / (double)drawn.Draws),
                        Math.Max(wrong.Triangles, Math.Abs(counted.Triangles - drawn.Triangles) / (double)drawn.Triangles));
                }
            }
            foreach (var weather in Weathers)
            {
                foreach (var cases in Routes(pool).Take(weather == "normal" ? 3 : 1))
                {
                    var scene = await Scene.Of(cases, pool.Emergencies[scenes % pool.Emergencies.Count], weather);
                    foreach (var when in new[] { "nothing done", "emergency", "all finished" })
                    {
                        await scene.PlayTo(when == "nothing done" ? 0 : when == "emergency" ? scene.Run.Game.EmergencyIndex : scene.Run.Game.Cases.Count);
                        foreach (var level in scenes == 0 && when == "all finished" ? new[] { QualityLevel.Low, QualityLevel.High, QualityLevel.Medium } : new[] { QualityLevel.Medium })
                        {
                            await scene.Show(level, drawn: true);
                            foreach (var (name, feet, yaw, _) in scene.Places())
                            {
                                await Compare(scene, weather, level, when, name, feet, yaw);
                            }
                        }
                    }
                    await scene.Leave();
                    scenes++;
                }
            }
            var own = await Scene.Of(pool.Cases.Take(5).ToList(), pool.Emergencies[0], "normal");
            await Boards(own);
            await own.Leave();
            Tell($"compared with the renderer ({RenderingServer.GetVideoAdapterName()}): {views} views, {draws} draw calls, {triangles} triangles; {off.Count} views differ, {low} of them counted too low, by at most {wrong.Draws:0.0 %} of the draw calls and {wrong.Triangles:0.0 %} of the triangles; "
                + $"{off.Count(o => o.By > 2)} by more than two draw calls; counted together {all.Draws} / {all.Triangles}");
            foreach (var (_, one) in off.OrderByDescending(o => o.By))
            {
                Tell($"differs | {one}");
            }
            // Seven routes in three states and once more at low and high, seven places each; every view counts, none may be left out silently.
            AssertThat(scenes).IsEqual(3 + Weathers.Length - 1);
            AssertThat(views).IsEqual((scenes * 3 + 1) * 7 * (CompareDirections + 1) + 7);
            AssertThat(shadowed).IsEqual(7 * CompareDirections);
            // Rain or smoke may start or end between the count and the picture: a few views may be off, all together must agree.
            AssertThat(off.Count(o => o.By > 2)).IsLessEqual(views / 100);
            AssertThat(Math.Abs(all.Draws - draws) / (double)draws).IsLess(0.01);
            AssertThat(Math.Abs(all.Triangles - triangles) / (double)triangles).IsLess(0.01);
        }

        /// <summary>
        /// In the running game, asked at the rendering server: the left hand's board and the camera's picture are never drawn in one frame, each comes
        /// every fourth, and a new warning is on the board at once, whatever was due. godot-draw-cost.yml runs it with a renderer too.
        /// </summary>
        [TestCase(Timeout = 400000)] // software draws the camera's picture slowly
        public async Task TheHandsBoardAndTheCamerasPictureTakeTurns()
        {
            RuntimeWorld.Tree.Root.Disable3D = true; // only the boards and the camera's picture matter
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var pool = RuntimeWorld.Pool();
            var scene = await Scene.Of(pool.Cases.Take(5).ToList(), pool.Emergencies[0], "normal");
            var (rig, screen, game) = (scene.World.Headset!, scene.Screen, scene.Run.Game);
            rig.Screen = screen;
            var left = new Transform3D(Basis.Identity, new Vector3(-0.2f, 1.2f, -0.3f)); // no hand is tracked here: the test places the boards as the rig does
            var picture = RuntimeWorld.All<SubViewport>(scene.World.Heat).Single(v => RuntimeWorld.All<Camera3D>(v).Count > 0);
            var hand = screen.Hand.GetNode<SubViewport>("View");
            rig.SetProcess(false);
            static bool Due(SubViewport view) => RenderingServer.ViewportGetUpdateMode(view.GetViewportRid()) != RenderingServer.ViewportUpdateMode.Disabled;
            async Task<(bool Hand, bool Picture)> Next(bool throws = false)
            {
                scene.Ui.Refresh(1 / 72.0); // the UI, the rig, the picture: the order of the game
                screen.Throwing = throws;
                screen.Place(1 / 72.0, rig.Camera.GlobalTransform, left, left, false);
                scene.World.Heat._Process(1 / 72.0);
                var due = (Due(hand), Due(picture));
                if (!Renders) // without a screen Godot never draws, so the server does not do this itself
                {
                    RenderingServer.ViewportSetUpdateMode(hand.GetViewportRid(), RenderingServer.ViewportUpdateMode.Disabled);
                    RenderingServer.ViewportSetUpdateMode(picture.GetViewportRid(), RenderingServer.ViewportUpdateMode.Disabled);
                    return due;
                }
                await RuntimeWorld.PostDraw();
                AssertThat(Due(hand) || Due(picture)).IsFalse(); // once is once
                return due;
            }
            scene.Ui.SetProcess(false);
            scene.World.Heat.SetProcess(false);
            for (var i = 0; i < 8; i++)
            {
                await Next();
            }
            if (Renders) // why XrBoard.Show never reads the mode back: the node still says "once", and to set it again draws the board again
            {
                hand.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                await RuntimeWorld.PostDraw();
                AssertThat((Due(hand), hand.RenderTargetUpdateMode)).IsEqual((false, SubViewport.UpdateMode.Once));
                hand.RenderTargetUpdateMode = hand.RenderTargetUpdateMode;
                AssertThat(Due(hand)).IsTrue();
                Tell("turns | a mode that is read back and set again draws the board again");
            }
            var (hands, pictures) = (0, 0);
            for (var i = 0; i < 40; i++)
            {
                var (h, p) = await Next();
                AssertThat(h && p).IsFalse();
                (hands, pictures) = (hands + (h ? 1 : 0), pictures + (p ? 1 : 0));
            }
            Tell($"turns | of 40 frames: the hand's board in {hands}, the camera's picture in {pictures}, never both");
            AssertThat((hands, pictures)).IsEqual((10, 10));
            for (var wait = 0; wait < 8; wait++) // a warning in every phase of the turns
            {
                for (var i = 0; i < wait; i++)
                {
                    await Next();
                }
                game.Lives += wait % 2 == 0 ? -1 : 1;
                var first = await Next();
                AssertThat(first).OverrideFailureMessage($"a warning after {wait} frames: {first}").IsEqual((true, false));
                var after = new[] { await Next(), await Next(), await Next(), await Next() };
                AssertThat(after.Any(d => d.Picture)).IsTrue();
                AssertThat(after.Any(d => d.Hand && d.Picture)).IsFalse();
            }
            Tell($"turns | a warning in each of eight phases was on the board in its own frame, after {clock.Elapsed.TotalSeconds:0} s");
            for (var wait = 0; wait < 4; wait++) // a board that comes into view never shows its old picture first
            {
                screen.Hand.Show(false, due: false);
                AssertThat(await Next()).IsEqual((true, false));
                for (var i = 0; i < 4 + wait; i++)
                {
                    await Next();
                }
            }
            var ways = 0;
            for (var i = 0; i < 140; i++) // the board makes way for the teleport and comes back
            {
                var (h, p) = await Next(throws: i < 20);
                AssertThat(h && p).IsFalse();
                AssertThat(h || !screen.Steady.Aside.Changed).IsTrue(); // drawn in the frame in which it changes
                ways += screen.Steady.Aside.Changed ? 1 : 0;
            }
            AssertThat(ways).IsEqual(2);
            Tell($"turns | the board made way and came back, after {clock.Elapsed.TotalSeconds:0} s");
            for (var wait = 0; wait < 4; wait++) // after a dialog the camera's board comes back with a new picture, never with the one from before
            {
                AssertThat(scene.Ui.Finder.Visible).IsTrue();
                scene.Ui.Command(UiKey.Inventory);
                for (var i = 0; i < 2 + wait; i++)
                {
                    await Next();
                    AssertThat(scene.Ui.Finder.Visible).IsFalse();
                }
                scene.Ui.Command(UiKey.Inventory);
                var (drawn, before) = (false, false);
                for (var i = 0; i < 8 && !scene.Ui.Finder.Visible; i++)
                {
                    before = drawn;
                    drawn |= (await Next()).Picture;
                }
                AssertThat((scene.Ui.Finder.Visible, before)).OverrideFailureMessage($"shown {scene.Ui.Finder.Visible}, new picture before that {before}, dialog of {2 + wait} frames").IsEqual((true, true));
            }
            await scene.Leave();
        }

        /// <summary>
        /// The film of ash and snow in the headset: gone from a station that is wiped clean, still there until then, and back when the rules want it
        /// again; the desktop's stays as it was.
        /// </summary>
        [TestCase("volcanic_ash", Timeout = 120000)]
        [TestCase("snow", Timeout = 120000)]
        public async Task TheFilmIsNotDrawnWhereNothingIsLeftOfIt(string weather)
        {
            var pool = RuntimeWorld.Pool();
            foreach (var headset in new[] { true, false })
            {
                var world = WorldRoot.Build(RunPlan.For(pool, pool.Cases.Take(5).ToList(), pool.Emergencies[0], 42, Selection.RunWeather(pool, 42, weather)), headset);
                await RuntimeWorld.Add(world);
                var (game, film) = (world.Run.Game, world.Film!);
                film.SetProcess(false);
                int On(int i) => RuntimeWorld.All<MeshInstance3D>(world.Stations[i]!.Root).Count(m => m.MaterialOverlay != null);
                // A first station without a question about the weather is clean from the start (docs/weather.md).
                var clean = AshPlan.Clean(game, 0);
                AssertThat(On(0) > 0).IsEqual(!headset || !clean);
                AssertThat(film.On(0)).IsEqual(clean ? 0 : 1);
                var all = Enumerable.Range(0, game.Cases.Count).Select(On).ToArray();
                var site = RuntimeWorld.All<MeshInstance3D>(world).Count(m => m.MaterialOverlay != null) - all.Sum();
                AssertThat(all.Skip(1).All(n => n > 0) && site > 0).IsTrue();

                game.CaseIndex = 3; // three stations are finished; the fourth is the current one
                film._Process(AshPlan.WipeS / 2);
                AssertThat(On(1)).IsEqual(all[1]); // half of it is left: it is seen, so it is drawn
                film._Process(AshPlan.WipeS);
                AssertThat((film.On(1), film.On(4))).IsEqual((0.0, 1.0));
                AssertThat((On(1), On(2), On(4))).IsEqual((headset ? 0 : all[1], headset ? 0 : all[2], all[4]));
                AssertThat(RuntimeWorld.All<MeshInstance3D>(world).Count(m => m.MaterialOverlay != null)).IsEqual(site + Enumerable.Range(0, all.Length).Sum(On));

                film.Shown = false;
                AssertThat(On(4)).IsEqual(0);
                film.Shown = true;
                AssertThat((On(1), On(4))).IsEqual((headset ? 0 : all[1], all[4]));

                game.CaseIndex = 0; // the others are not cleaned any more
                film._Process(0.1);
                AssertThat(film.On(1)).IsGreater(0.0);
                AssertThat((On(1), On(2))).IsEqual((all[1], all[2]));
                RuntimeWorld.Tree.Root.RemoveChild(world);
                world.QueueFree();
                await RuntimeWorld.Frames(1);
            }
        }

        /// <summary>What the 2D panels on the boards draw, as the renderer counts it.</summary>
        private static async Task Boards(Scene scene)
        {
            var (rig, screen) = (scene.World.Headset!, scene.Screen);
            rig.SetProcess(false); // it hides the boards of hands that are not tracked: the test places them
            var head = rig.Camera.GlobalTransform;
            var most = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var item in scene.Run.Game.Pool.Items) // the fullest belt there can be
            {
                scene.Run.Game.Equipped.Add(item.Id);
            }
            scene.Ui.Flow!.Say("Wait until the area is safe, then go to the next station and read the task there.", "warning", 60);
            foreach (var keys in new[] { Array.Empty<UiKey>(), new[] { UiKey.Inventory }, new[] { UiKey.Inventory, UiKey.Pause } }) // play; I opens; I closes, Esc opens
            {
                var open = keys.Length > 0;
                foreach (var key in keys)
                {
                    scene.Ui.Command(key);
                }
                for (var i = 0; i < 24; i++)
                {
                    screen.Place(1 / 72.0, head, head.Translated(new Vector3(-0.3f, -0.4f, -0.4f)), head.Translated(new Vector3(0.3f, -0.4f, -0.4f)), open);
                    await RuntimeWorld.PostDraw();
                    foreach (var board in new[] { screen.Dialogs, screen.View, screen.Hand, screen.Finder })
                    {
                        var calls = RenderingServer.ViewportGetRenderInfo(board.GetNode<SubViewport>("View").GetViewportRid(),
                            RenderingServer.ViewportRenderInfoType.Canvas, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
                        var name = open && board == screen.Dialogs ? $"Dialog {scene.Ui.Flow.Dialog}" : board.Name.ToString();
                        most[name] = Math.Max(most.GetValueOrDefault(name), calls);
                    }
                    await RuntimeWorld.Drawn(1);
                }
            }
            scene.Count();
            var hands = scene.Extras();
            AssertThat(hands.Draws).IsGreater(0);
            Tell($"hands and boards' faces with the renderer's meshes: {hands.Draws} / {K(hands.Triangles)}");
            Tell($"boards, draw calls each: {string.Join(", ", most.Select(m => $"{m.Key} {m.Value}"))}");
            AssertThat(most["Hand"] > 5 && most["Messages"] > 0 && most.Keys.Count(k => k.StartsWith("Dialog ", StringComparison.Ordinal)) == 2).IsTrue(); // they were drawn
            AssertThat(most["Hand"] + most["Messages"] + most["Finder"]).IsLessEqual(BoardDraws); // the small ones may be new in its frame
            AssertThat(most["Messages"] + most["Finder"]).IsLessEqual(SmallBoardDraws);
            // An open dialog comes on top, in every picture. The rules stand still then, so both together may reach the highest budget.
            AssertThat(most.Where(m => m.Key.StartsWith("Dialog ", StringComparison.Ordinal)).Max(m => m.Value)).IsLessEqual(HighestBudget - Budget);
        }
    }
}
