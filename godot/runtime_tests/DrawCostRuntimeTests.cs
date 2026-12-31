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
    /// (<see cref="DrawCost"/>), and that it stays inside Meta's limits (docs/godot-v3-vr.md, The picture). Where CI has a renderer
    /// (godot-draw-cost.yml) the counts are compared with the renderer's own. Nothing here measures time: only the headset can.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class DrawCostRuntimeTests
    {
        /// <summary>
        /// Draw calls of one picture, all included. Meta's ranges for the Quest 3 are 700-1000 for a light, 400-600 for a medium and 200-300 for a
        /// busy simulation (developers.meta.com/horizon/documentation/unity/unity-perf). This game has rules, a few rays and no moving bodies: a medium
        /// one at most. The lower end of that range leaves room for what a count cannot see.
        /// </summary>
        private const int MostDraws = 400;

        /// <summary>Triangles of one picture: the lower end of Meta's 1.3 to 1.8 million on the same page.</summary>
        private const long MostTriangles = 1_300_000;

        /// <summary>High is the player's own choice, with live shadows: the upper ends of the same ranges.</summary>
        private const int MostDrawsOnHigh = 600;
        private const long MostTrianglesOnHigh = 1_800_000;

        /// <summary>
        /// What the largest board of play draws when it is due (<see cref="XrBoards.PlayFrames"/>), as the renderer counted it. The panels are 2D and
        /// cannot be counted without a renderer: <see cref="TheRendererDrawsWhatWasCounted"/> checks that they stay below.
        /// </summary>
        private const int BoardDraws = 100;

        private const int Directions = 16;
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
                scene.Ui.Flow!.Start();
                if (scene.World.Storm != null)
                {
                    scene.Ui.ShowStorm("near", 90); // rain, dark clouds and the van
                }
                run.Game.Equipped.Add(ViewfinderModel.Tool);
                run.Game.Held = ViewfinderModel.Tool;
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
                return DrawCost.Seen(All, Eyes, d => !_extras.Contains(d.Node));
            }

            public Cost HeatView(Vector3 feet, float yaw)
            {
                Heat.GlobalTransform = Pose(feet, yaw, HandsM);
                return DrawCost.Seen(All, Heat);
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

        /// <summary>Three routes with all twelve cases, and one with the five that <paramref name="heavy"/> names.</summary>
        private static IEnumerable<IReadOnlyList<Case>> Routes(Pool pool, IReadOnlyList<string>? heavy)
        {
            yield return pool.Cases.Take(5).ToList();
            yield return pool.Cases.Skip(5).Take(5).ToList();
            yield return pool.Cases.Skip(10).Concat(pool.Cases.Take(3)).ToList();
            if (heavy != null)
            {
                yield return heavy.Select(id => pool.Cases.Single(c => c.Id == id)).ToList();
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

        [TestCase(Timeout = 540000)]
        public async Task EveryViewStaysInsideMetasLimits()
        {
            var pool = RuntimeWorld.Pool();
            var (weight, tooMuch, judged, highest) = (new Dictionary<string, int>(), new List<string>(), 0, 0);
            List<string>? heavy = null;
            foreach (var weather in Weathers)
            {
                var rows = new SortedDictionary<string, Dictionary<QualityLevel, (Cost At, Cost Worst, Cost Heat, Cost Added)>>(StringComparer.Ordinal);
                var route = 0;
                foreach (var cases in Routes(pool, null).Append(null!))
                {
                    heavy ??= cases == null ? weight.OrderByDescending(w => w.Value).ThenBy(w => w.Key, StringComparer.Ordinal).Take(5).Select(w => w.Key).ToList() : null;
                    var scene = await Scene.Of(cases ?? Routes(pool, heavy).Last(), pool.Emergencies[route++ % pool.Emergencies.Count], weather);
                    var game = scene.Run.Game;
                    foreach (var emergency in new[] { false, true })
                    {
                        if (emergency)
                        {
                            game.CaseIndex = game.EmergencyIndex - 1;
                            game.NextCase();
                            await RuntimeWorld.Frames(3);
                        }
                        foreach (var level in new[] { QualityLevel.Medium, QualityLevel.Low, QualityLevel.High })
                        {
                            await scene.Show(level);
                            var added = scene.Extras() + scene.Shadows(level);
                            foreach (var (name, feet, yaw, plan) in scene.Places().Where(p => p.Name.StartsWith("kiosk", StringComparison.Ordinal) == emergency))
                            {
                                var turns = Enumerable.Range(0, Directions).Select(i => scene.View(feet, yaw + Turned(i))).ToList();
                                var heat = Enumerable.Range(0, Directions).Select(i => scene.HeatView(feet, yaw + Turned(i))).MaxBy(c => c.Draws);
                                var worst = turns.MaxBy(c => c.Draws) with { Triangles = turns.Max(c => c.Triangles) };
                                if (!rows.TryGetValue(name, out var row))
                                {
                                    rows[name] = row = new Dictionary<QualityLevel, (Cost, Cost, Cost, Cost)>();
                                }
                                var old = row.GetValueOrDefault(level);
                                row[level] = (old.At.Draws > turns[0].Draws ? old.At : turns[0], old.Worst.Draws > worst.Draws ? old.Worst : worst,
                                    old.Heat.Draws > heat.Draws ? old.Heat : heat, added);
                                if (plan != null && !emergency && cases != null && weather == Weathers[0] && level == QualityLevel.Medium)
                                {
                                    var root = scene.World.Stations[scene.Run.RouteStations.ToList().IndexOf(plan)]!.Root;
                                    weight[name.Split(' ')[0]] = scene.All.Where(d => d.Shown && (d.Layers & scene.Eyes.CullMask) != 0 && root.IsAncestorOf(d.Node)).Sum(d => d.Colour.Draws);
                                }
                                // The most one picture can take: the hands and boards, the largest board drawn anew and the camera's picture in the same frame.
                                var all = worst + added + heat;
                                var (draws, triangles) = (all.Draws + BoardDraws, all.Triangles);
                                var (most, mostTriangles) = level == QualityLevel.High ? (MostDrawsOnHigh, MostTrianglesOnHigh) : (MostDraws, MostTriangles);
                                judged++;
                                highest = level == QualityLevel.High ? highest : Math.Max(highest, draws);
                                if (draws > most || triangles > mostTriangles)
                                {
                                    tooMuch.Add($"{weather} {level} {name}: {draws} draw calls, {triangles} triangles");
                                }
                            }
                            if (emergency && route == 1)
                            {
                                Largest(scene, weather, level);
                            }
                        }
                    }
                    await scene.Leave();
                }
                foreach (var (name, row) in rows)
                {
                    foreach (var (level, (at, worst, heat, added)) in row)
                    {
                        Tell($"{weather} | {level} | {name} | at {at.Draws} / {K(at.Triangles)} | worst {worst.Draws} / {K(worst.Triangles)}, see-through {worst.SeeThrough} / {K(worst.SeeThroughTriangles)}, cut {worst.Cut}"
                            + $" | heat {heat.Draws} / {K(heat.Triangles)} | hands, boards, shadows {added.Draws} / {K(added.Triangles)}"
                            + $" | all {(worst + heat + added).Draws + BoardDraws} / {K((worst + heat + added).Triangles)}");
                    }
                }
            }
            Tell($"the heaviest five: {string.Join(" ", heavy!)}");
            AssertThat(judged).IsEqual(Weathers.Length * 3 * 4 * 7); // three qualities, four routes, the start and six stations
            AssertThat(highest).IsGreater(MostDraws / 2); // something was counted
            AssertThat(tooMuch.Count).OverrideFailureMessage($"{tooMuch.Count} views above the limit: {string.Join("; ", tooMuch.Take(12))}").IsEqual(0);
        }

        /// <summary>Tells what costs most in the whole world of <paramref name="scene"/>, by its parts.</summary>
        private static void Largest(Scene scene, string weather, QualityLevel level)
        {
            string Part(Drawn d)
            {
                var path = scene.World.IsAncestorOf(d.Node) ? scene.World.GetPathTo(d.Node).ToString() : "XrScreen/" + d.Node.Name;
                return string.Join("/", path.Split('/').Take(2));
            }
            foreach (var part in scene.All.Where(d => d.Shown && (d.Layers & scene.Eyes.CullMask) != 0).GroupBy(Part)
                .Select(g => (g.Key, Cost: g.Aggregate(default(Cost), (sum, d) => sum + d.Colour))).OrderByDescending(p => p.Cost.Draws).ThenByDescending(p => p.Cost.Triangles).Take(24))
            {
                Tell($"part | {weather} | {level} | {part.Key} | {part.Cost.Draws} / {K(part.Cost.Triangles)}");
            }
            foreach (var one in scene.All.Where(d => d.Shown && (d.Layers & scene.Eyes.CullMask) != 0).OrderByDescending(d => d.Colour.Triangles).Take(8))
            {
                Tell($"mesh | {weather} | {level} | {scene.World.GetPathTo(one.Node)} | {one.Colour.Draws} / {K(one.Colour.Triangles)}");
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
                foreach (var cases in Routes(pool, null))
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
                return; // godot-draw-cost.yml runs it with a renderer
            }
            RuntimeWorld.Tree.Root.Disable3D = true; // only the probes' pictures matter
            var pool = RuntimeWorld.Pool();
            var (draws, triangles, views, off, wrong) = (0L, 0L, 0, new List<string>(), (Draws: 0.0, Triangles: 0.0));
            async Task<(int Draws, long Triangles)> Rendered(Camera3D camera)
            {
                var view = (SubViewport)camera.GetViewport();
                view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
                await RuntimeWorld.Tree.ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                var rid = view.GetViewportRid();
                int Info(RenderingServer.ViewportRenderInfoType type, RenderingServer.ViewportRenderInfo what) => RenderingServer.ViewportGetRenderInfo(rid, type, what);
                return (Info(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame)
                    + Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.DrawCallsInFrame),
                    Info(RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame)
                    + (long)Info(RenderingServer.ViewportRenderInfoType.Shadow, RenderingServer.ViewportRenderInfo.PrimitivesInFrame));
            }
            foreach (var weather in Weathers)
            {
                foreach (var cases in Routes(pool, null).Take(weather == "normal" ? 3 : 1))
                {
                    var scene = await Scene.Of(cases, pool.Emergencies[0], weather);
                    foreach (var level in weather == "normal" && views == 0 ? new[] { QualityLevel.Low, QualityLevel.High, QualityLevel.Medium } : new[] { QualityLevel.Medium })
                    {
                        await scene.Show(level, drawn: true);
                        foreach (var (name, feet, yaw, _) in scene.Places())
                        {
                            foreach (var (heat, turn) in new[] { (false, 0f), (false, Mathf.Pi), (true, 0f) })
                            {
                                var camera = heat ? scene.Heat : scene.Eyes;
                                camera.GlobalTransform = Scene.Pose(feet, yaw + turn, heat ? HandsM : EyesM);
                                scene.Count();
                                var counted = DrawCost.Seen(scene.All, camera, d => !d.Idle);
                                var drawn = await Rendered(camera);
                                if (scene.World.Sun.ShadowEnabled && !heat)
                                {
                                    var most = counted + scene.Shadows(level);
                                    Tell($"live shadows | {name} | counted {counted.Draws} + at most {most.Draws - counted.Draws} | drawn {drawn.Draws} | triangles at most {K(most.Triangles)}, drawn {K(drawn.Triangles)}");
                                    AssertThat(drawn.Draws).IsLessEqual(most.Draws + 2);
                                    continue;
                                }
                                views++;
                                draws += drawn.Draws;
                                triangles += drawn.Triangles;
                                if (counted.Draws != drawn.Draws || counted.Triangles != drawn.Triangles)
                                {
                                    off.Add($"{weather} {level} {name}{(heat ? " heat" : turn > 0 ? " behind" : "")}: counted {counted.Draws} / {counted.Triangles}, drawn {drawn.Draws} / {drawn.Triangles}");
                                }
                                wrong = (Math.Max(wrong.Draws, Math.Abs(counted.Draws - drawn.Draws) / (double)drawn.Draws),
                                    Math.Max(wrong.Triangles, Math.Abs(counted.Triangles - drawn.Triangles) / (double)drawn.Triangles));
                            }
                        }
                    }
                    if (weather == "normal" && cases[0] == pool.Cases[0])
                    {
                        await Boards(scene);
                    }
                    await scene.Leave();
                }
            }
            Tell($"compared with the renderer ({RenderingServer.GetVideoAdapterName()}): {views} views, {draws} draw calls, {triangles} triangles; {off.Count} views differ, by at most {wrong.Draws:0.0 %} of the draw calls and {wrong.Triangles:0.0 %} of the triangles");
            foreach (var one in off.Take(40))
            {
                Tell($"differs | {one}");
            }
            AssertThat(wrong.Draws).IsLess(0.03);
            AssertThat(wrong.Triangles).IsLess(0.03);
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
                    await RuntimeWorld.Tree.ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
                    foreach (var board in new[] { screen.Dialogs, screen.View, screen.Hand, screen.Finder })
                    {
                        var calls = RenderingServer.ViewportGetRenderInfo(board.GetNode<SubViewport>("View").GetViewportRid(),
                            RenderingServer.ViewportRenderInfoType.Canvas, RenderingServer.ViewportRenderInfo.DrawCallsInFrame);
                        var name = open && board == screen.Dialogs ? $"Dialog {scene.Ui.Flow.Dialog}" : board.Name.ToString();
                        most[name] = Math.Max(most.GetValueOrDefault(name), calls);
                    }
                    await RuntimeWorld.Tree.ToSignal(RuntimeWorld.Tree, SceneTree.SignalName.ProcessFrame);
                }
            }
            var hands = scene.Extras();
            Tell($"hands and boards' faces with the renderer's meshes: {hands.Draws} / {K(hands.Triangles)}");
            Tell($"boards, draw calls each: {string.Join(", ", most.Select(m => $"{m.Key} {m.Value}"))}");
            AssertThat(most["Hand"] > 5 && most["Messages"] > 0 && most.Keys.Count(k => k.StartsWith("Dialog ", StringComparison.Ordinal)) == 2).IsTrue(); // they were drawn
            foreach (var name in new[] { "Hand", "Messages", "Finder" })
            {
                AssertThat(most[name]).OverrideFailureMessage($"{name}: {most[name]}").IsLessEqual(BoardDraws);
            }
            // An open dialog comes on top, in every picture. The rules stand still then, so both together may reach the upper end of Meta's medium range.
            AssertThat(most.Where(m => m.Key.StartsWith("Dialog ", StringComparison.Ordinal)).Max(m => m.Value)).IsLessEqual(MostDrawsOnHigh - MostDraws);
        }
    }
}
