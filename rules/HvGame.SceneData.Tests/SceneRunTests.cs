using HvGame.Game;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using HvGame.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.SceneData.Tests
{
    /// <summary>
    /// T-416: a run on the scene data as the Unity game plays it, without Unity. The player stands, turns, walks and aims in
    /// Unity's axes; the rules get the pool's. <see cref="BodyRay"/> casts the aim ray at the same bodies that the builder makes
    /// colliders from.
    /// </summary>
    public class SceneRunTests
    {
        private static RunPlan PlanOf(IReadOnlyList<Case> cases, Emergency? emergency, long seed = 1, Weather? weather = null,
            bool freeOrder = false) =>
            RunPlan.For(GamePool, cases, emergency, seed, Scene, weather, freeOrder);

        private static IEnumerable<string> Traces() => Trace.Names();

        [Test]
        public void EveryStationIsBuiltAtEverySlot()
        {
            Assert.That(Scene.Stations, Has.Count.EqualTo(13));
            Assert.DoesNotThrow(() => SceneRun.Check(Scene, GamePool));
            for (long seed = 0; seed < 60; seed++)
            {
                foreach (var release in new[] { null, "v2.0" })
                {
                    var (cases, emergency) = Selection.SelectRun(GamePool, seed, release);
                    var plan = PlanOf(cases, emergency, seed);
                    Assert.That(plan.Unbuilt, Is.Empty);
                    Assert.That(plan.Scene!.Stations.Select(s => s.Case.Id), Is.EqualTo(plan.Game.Cases.Select(c => c.Id)));
                    Assert.That(plan.TransformerTank, Is.Not.Null);
                }
            }
        }

        [Test]
        public void TheTwoSourcesAreNeverMixed()
        {
            var (cases, emergency) = Selection.SelectRun(GamePool, 42, "v2.0");
            var scene = PlanOf(cases, emergency);
            Assert.That(scene.Axes, Is.SameAs(WorldAxes.Scene));
            Assert.Throws<InvalidOperationException>(() => _ = scene.Site);
            Assert.That(scene.RouteStations, Is.Empty);
            var templates = RunPlan.For(GamePool, cases, emergency, 42);
            Assert.That(templates.Scene, Is.Null);
            Assert.That(templates.Axes, Is.SameAs(WorldAxes.Pool));
            Assert.That(templates.Axes.Ground(1, 2), Is.EqualTo((1.0, 2.0)));
            Assert.That(templates.Axes.Heading(1), Is.EqualTo(1f));
        }

        /// <summary>The recorded runs, with every position taken through Unity's scene (single precision) and back.</summary>
        [TestCaseSource(nameof(Traces))]
        public void ARecordedRunPlaysTheSameThroughUnitysAxes(string name)
        {
            var trace = Trace.Load(name);
            var (cases, emergency) = Selection.SelectRun(GamePool, trace.Seed, trace.Release);
            var plan = PlanOf(cases, emergency, trace.Seed, trace.Weather(GamePool), trace.FreeOrder);
            plan.Game.Emitted += e =>
            {
                if (e.Name == "effect")
                {
                    plan.Scene!.ApplyEffect(Convert.ToInt32(e.Args[0]), (string)e.Args[1]!);
                }
            };
            var replay = new Replay(plan.Game);
            for (var i = 0; i < trace.Ops.Count; i++)
            {
                var op = (JObject)trace.Ops[i].DeepClone();
                op.Remove("retarget");
                if (op["x"] != null)
                {
                    var (x, z) = plan.Axes.Ground((double)op["x"]!, (double)op["z"]!);
                    (x, z) = plan.Axes.Ground((float)x, (float)z);
                    (op["x"], op["z"]) = (x, z);
                }
                var actual = replay.Run(op);
                Assert.That(actual["events"]!.Select(e => (string)e[0]!), Is.EqualTo(op["events"]!.Select(e => (string)e[0]!)), $"{name} input {i} ({op["op"]})");
                Assert.That(actual.SelectToken("result.update.verdict")?.ToString(), Is.EqualTo(op.SelectToken("result.update.verdict")?.ToString()), $"{name} input {i}");
            }
        }

        /// <summary>
        /// Version 1's player (a camera that looks along -z, turned about up) and Unity's go the same way: ahead, to the side
        /// and turning.
        /// </summary>
        [Test]
        public void WalkingAndTurningEqualVersion1()
        {
            var axes = WorldAxes.Scene;
            foreach (var v1Yaw in new[] { 0, 0.4, 1.7, 3.0, -2.2 })
            {
                var heading = axes.Heading(PlayerMotion.FromV1Yaw(v1Yaw));
                foreach (var (strafe, forward) in new[] { (0f, 1f), (1f, 0f), (-0.6f, 0.8f) })
                {
                    var (ux, uz) = PlayerMotion.Step(strafe, forward, heading, false, 1);
                    var (x, z) = axes.Ground(ux, uz);
                    double sin = Math.Sin(v1Yaw), cos = Math.Cos(v1Yaw);
                    Assert.That(x, Is.EqualTo((-sin * forward + cos * strafe) * PlayerMotion.WalkSpeed).Within(1e-5));
                    Assert.That(z, Is.EqualTo((-cos * forward - sin * strafe) * PlayerMotion.WalkSpeed).Within(1e-5));
                }
                // The mouse to the right turns to the right: in Unity a growing angle, in version 1 a falling one.
                var (turned, _) = PlayerMotion.Look(heading, 0, 100, 0, true, 0);
                var back = Math.IEEERemainder(axes.Heading(turned) - PlayerMotion.FromV1Yaw(v1Yaw), 2 * Math.PI);
                Assert.That(back, Is.EqualTo(-100 * PlayerMotion.MouseRadiansPerPixel).Within(1e-5));
                Assert.That(Math.IEEERemainder(axes.Heading(heading) - PlayerMotion.FromV1Yaw(v1Yaw), 2 * Math.PI), Is.EqualTo(0).Within(1e-5), "its own inverse");
            }
        }

        [Test]
        public void ThePlayerStartsFacingTheFirstStationAndCanWalkThere()
        {
            foreach (var start in Enumerable.Range(0, 12))
            {
                var plan = PlanOf(Five(start), null);
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
                var approach = plan.Game.Stations[0].Approach;
                for (var i = 0; i < 600 && !plan.Game.AtStation(player.X, player.Z); i++)
                {
                    player.Walk(0.02f);
                }
                Assert.That(plan.Game.AtStation(player.X, player.Z), $"walked to ({player.X}, {player.Z}), the approach is ({approach.X}, {approach.Z})");
            }
        }

        /// <summary>
        /// The fence is closed all around. The game's limit of the movement is a little inside its straight parts, so here the limit is far outside:
        /// only the fence can stop the player.
        /// </summary>
        [Test]
        public void TheFenceStopsThePlayer()
        {
            var plan = PlanOf(Five(0), null);
            var half = Scene.Layout.AreaM / 2;
            for (var i = 0; i < 80; i++)
            {
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast, limit: 3 * half) { MayBeStruck = true };
                var along = -half + 0.5 + (half - 0.5) * 2 * (i / 4) / 19;
                var (x, z, dx, dz) = (i % 4) switch
                {
                    0 => (along, half - 0.6, 0, 1),
                    1 => (along, -half + 0.6, 0, -1),
                    2 => (half - 0.6, along, 1, 0),
                    _ => (-half + 0.6, along, -1, 0),
                };
                player.Place(x, z);
                player.Heading = plan.Axes.Heading((float)Math.Atan2(dx, dz));
                for (var step = 0; step < 50; step++)
                {
                    player.Walk(0.05f);
                }
                Assert.That(player.Bumped, $"from ({x}, {z})");
                Assert.That(Math.Max(Math.Abs(player.X), Math.Abs(player.Z)), Is.LessThan(half), $"from ({x}, {z})");
            }
        }

        /// <summary>
        /// T-430: the player walks to the unfenced transformer. Directly behind the tank coming too close electrocutes before
        /// anything is touched; in front the tank stops the player and nothing happens.
        /// </summary>
        [Test]
        public void BehindTheTransformerComingTooCloseElectrocutesAndInFrontItDoesNot([Range(-0.9, 0.91, 0.15)] double x)
        {
            foreach (var behind in new[] { true, false })
            {
                var plan = PlanOf(Five(0), null);
                var warned = false;
                plan.Game.Emitted += e => warned |= e.Name == "vicinity";
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast) { MayBeStruck = behind };
                player.Place(x, behind ? -2.4 : 3.4); // behind: from outside the portal, under its beam (T-436)
                player.WalkTowards(x, 0.6, 3);
                Assert.That(warned, "the warning");
                Assert.That(player.Struck != null, Is.EqualTo(behind));
                Assert.That(player.Bumped, Is.EqualTo(!behind), "only the front of the tank is touched");
                Assert.That(player.Z, behind ? Is.InRange(-0.55, -0.4) : Is.EqualTo(1.55).Within(0.01));
                if (behind)
                {
                    Assert.That(player.Struck!.Text, Does.StartWith("you came within 0.22 m of the").And.EndWith("A flashover needs no contact."));
                }
            }
        }

        /// <summary>T-436: the masts stop the player, the beam above them only the camera and the aim.</summary>
        [Test]
        public void OnlyTheBeamOfThePortalIsWalkedUnder()
        {
            var plan = PlanOf(Five(0), null);
            var site = plan.Scene!.Site;
            var solid = Scene.Site.Parts.Where(p => p.Kind is SceneSitePartKind.Fence or SceneSitePartKind.Gate or SceneSitePartKind.Structure).Select(p => p.Id).ToList();
            Assert.That(solid.Except(site.Obstacles().Keys), Is.EqualTo(new[] { "Portal beam" }));
            Assert.That(site.Parts.Single(p => p.Id == "Portal beam").Source.Collider, Is.Not.Null);
            foreach (var x in new[] { -2.6, 2.6 })
            {
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
                player.Place(x, -2.4);
                player.Heading = plan.Axes.Heading(0);
                player.Walk(0.4f);
                Assert.That(player.Bumped, $"the mast at {x}");
                Assert.That(player.Z, Is.EqualTo(-1.775).Within(0.001));
            }
            foreach (var station in Enumerable.Range(0, 12).SelectMany(i => PlanOf(Five(i), GamePool.Emergencies[i % GamePool.Emergencies.Count]).Scene!.Stations))
            {
                Assert.That(station.Obstacles().Values.Select(b => b.Low.Y), Is.All.LessThan(Zones.ReachHeightM), station.Case.Id);
            }
        }

        /// <summary>
        /// Every leg of a run in its real order, walked straight with the obstacles in the way: the painted ones are outside both zones of the
        /// transformer, those to and from the kiosk (wherever it comes in the route) never live.
        /// </summary>
        [Test]
        public void TheWayToEveryStationIsOutsideTheTransformersZonesAndTheKiosksNeverLive([Range(0, 29)] int seed)
        {
            var (cases, emergency) = Selection.SelectRun(GamePool, seed, seed % 2 == 0 ? null : "v2.0");
            var plan = PlanOf(cases, emergency, seed);
            var (game, hv) = (plan.Game, GamePool.Voltages["hv24"]);
            var background = plan.Scene!.Site.BackgroundLive();
            var gate = new FloorPoint(GamePool.Layout.Start.X, GamePool.Layout.Start.Z);
            var kiosk = game.Stations[game.EmergencyIndex].Approach;
            var painted = game.Stations.Select(s => s.Approach).Where(p => p != kiosk).Prepend(gate).Append(gate).ToList();
            var legs = painted.Zip(painted.Skip(1)).Concat(painted.SelectMany(p => new[] { (p, kiosk), (kiosk, p) }));
            foreach (var (a, b) in legs)
            {
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
                player.Place(a.X, a.Z);
                var closest = double.PositiveInfinity;
                for (var i = 0; i < 2000 && Math.Abs(b.X - player.X) + Math.Abs(b.Z - player.Z) > 0.1; i++)
                {
                    player.Heading = plan.Axes.Heading((float)Math.Atan2(b.X - player.X, b.Z - player.Z));
                    player.Walk(0.02f);
                    closest = Math.Min(closest, background.Min(p => game.DistanceTo(player.X, player.Z, p)));
                }
                var where = $"from ({a.X}, {a.Z}) to ({b.X}, {b.Z})";
                Assert.That(Math.Abs(b.X - player.X) + Math.Abs(b.Z - player.Z), Is.LessThanOrEqualTo(0.1), $"{where}: arrived");
                Assert.That(closest, Is.GreaterThan(a == kiosk || b == kiosk ? hv.DlM : hv.DvM), where);
            }
        }

        /// <summary>The bodies of the site and of every station are obstacles of the run.</summary>
        [TestCaseSource(nameof(Starts))]
        public void ThePlayerCannotWalkThroughTheEquipment(int start)
        {
            var plan = PlanOf(Five(start), GamePool.Emergencies[start % GamePool.Emergencies.Count]);
            var things = plan.Scene!.Stations.SelectMany(s => s.Obstacles().Select(o => ($"{s.Case.Id} {o.Key}", o.Value.ToRules())))
                .Append(("tank", plan.Scene.Site.Obstacles()[RunPlan.TankName].ToRules())).ToList();
            foreach (var (name, box) in things)
            {
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
                var (cx, cz) = ((box.Min.X + box.Max.X) / 2, (box.Min.Z + box.Max.Z) / 2);
                for (var k = 0; k < 8; k++)
                {
                    var turn = k * Math.PI / 4;
                    var (dx, dz) = (Math.Sin(turn), Math.Cos(turn));
                    var far = (box.Max.X - box.Min.X + box.Max.Z - box.Min.Z) / 2 + 0.4;
                    player.Place(cx - dx * far, cz - dz * far);
                    player.Heading = plan.Axes.Heading((float)turn);
                    for (var step = 0; step < 100; step++)
                    {
                        player.Walk(0.02f);
                        var inside = player.X > box.Min.X && player.X < box.Max.X && player.Z > box.Min.Z && player.Z < box.Max.Z;
                        Assert.That(inside, Is.False, name);
                    }
                }
            }
        }

        /// <summary>
        /// The low-voltage live zone begins at the surface (DL 0 m), so in C05 and C10 only the contact rule electrocutes a player who
        /// walks into the open panel: it needs the obstacle that stops them and <c>Bumped</c>.
        /// </summary>
        [Test]
        public void WalkingIntoTheOpenPanelElectrocutes([Values("C05", "C10")] string id, [Values(0, 1, 2, 3, 4)] int slot)
        {
            var others = GamePool.Cases.Where(c => c.Id != id).Take(4).ToList();
            others.Insert(slot, GamePool.Cases.Single(c => c.Id == id));
            var plan = PlanOf(others, null);
            var index = plan.Game.Cases.Select((c, i) => (c, i)).Single(c => c.c.Id == id).i;
            var station = plan.Game.Stations[index];
            var player = new ScenePlayer(plan, new BodyRay(plan).Cast) { MayBeStruck = true };
            player.Place(station.Approach.X, station.Approach.Z);
            var box = station.Live[0].Box;
            player.WalkTowards((box.Min.X + box.Max.X) / 2, (box.Min.Z + box.Max.Z) / 2, 4);
            Assert.That(player.Struck, Is.Not.Null, $"stopped at ({player.X:0.00}, {player.Z:0.00}), bumped: {player.Bumped}");
            Assert.That(plan.Game.Dying);
            Assert.That(station.Live.Any(l => Within(player.Struck!.Point, l.Box)), "struck by a part of this station");
        }

        /// <summary>The aim names the very part it meets: the rules' live part at that index is where the ray's body is.</summary>
        [TestCaseSource(nameof(Starts))]
        public void EveryLivePartOfTheAimIsTheRulesPart(int start)
        {
            var plan = PlanOf(Five(start), null);
            var bodies = SceneBody.Of(plan.Scene!.Site).Select(b => (Body: b, What: SceneAiming.Of(b, null)))
                .Concat(plan.Scene.Stations.SelectMany((s, i) => SceneBody.Of(s).Select(b => (Body: b, What: SceneAiming.Of(b, i)))))
                .Where(b => b.What.Kind == AimKind.Live).ToList();
            Assert.That(bodies, Has.Count.EqualTo(plan.Game.Background.Count + plan.Game.Stations.Sum(s => s.Live.Count)));
            foreach (var (body, what) in bodies)
            {
                var parts = what.Station is { } i ? plan.Game.Stations[i].Live : plan.Game.Background;
                Assert.That(what.Live, Is.InRange(0, parts.Count - 1), body.Name);
                var (at, box) = (body.Box()!.Pose.At, parts[what.Live].Box);
                var middle = new Point3((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2, (box.Min.Z + box.Max.Z) / 2);
                Assert.That(Math.Abs(at.X - middle.X) + Math.Abs(at.Y - middle.Y) + Math.Abs(at.Z - middle.Z), Is.LessThan(0.03), $"{body.Name} is not {parts[what.Live].Label}");
            }
        }

        [Test]
        public void EOnALivePartOfAStationElectrocutes()
        {
            for (var i = 0; i < 3; i++)
            {
                var plan = PlanOf(new[] { GamePool.Cases.Single(c => c.Id == "C05") }.Concat(GamePool.Cases.Where(c => c.Id != "C05").Take(4)).ToList(), null);
                Assert.That(plan.Game.Stations[0].Live, Has.Count.EqualTo(3));
                Touch(plan, plan.Game.Stations[0].Live[i], firstSteps: 1); // before the decision, E at a station is the question
            }
        }

        /// <summary>The transformer has no fence: from behind the tank its terminals can be touched.</summary>
        [Test]
        public void EOnATerminalOfTheTransformerElectrocutes()
        {
            for (var i = 0; i < 3; i++)
            {
                var plan = PlanOf(Five(0), null);
                var terminals = plan.Game.Background.Where(p => p.Label.Contains("bushing")).ToList();
                Assert.That(terminals, Has.Count.EqualTo(3));
                Touch(plan, terminals[i]);
            }
        }

        private static bool Within(Vec3 p, Box b) => p.X >= b.Min.X - 1e-6 && p.X <= b.Max.X + 1e-6 && p.Y >= b.Min.Y - 1e-6 && p.Y <= b.Max.Y + 1e-6
            && p.Z >= b.Min.Z - 1e-6 && p.Z <= b.Max.Z + 1e-6;

        // Stands where the ray reaches the part and presses E; the part that struck must be this one.
        private static void Touch(RunPlan plan, LivePart part, int firstSteps = 0)
        {
            var player = new ScenePlayer(plan, new BodyRay(plan).Cast) { MayBeStruck = true };
            for (var i = 0; i < firstSteps; i++)
            {
                player.DoStep();
            }
            var box = part.Box;
            var at = new Point3((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2, (box.Min.Z + box.Max.Z) / 2);
            foreach (var spot in player.FreeAround(at.X, at.Z))
            {
                player.Place(spot.X, spot.Z);
                if (player.ActionAt(at) is { Kind: "touch" } action && ReferenceEquals(action.Part, part))
                {
                    player.PressEAt(at);
                    Assert.That(player.Struck, Is.Not.Null, part.Label);
                    Assert.That(Within(player.Struck!.Point, box), $"struck by the {part.Label}");
                    return;
                }
            }
            Assert.Fail($"no free place from which E touches the {part.Label}");
        }

        /// <summary>An effect can move a target; the rules must then have the new place.</summary>
        [Test]
        public void TheRulesGetTheTargetsThatAnEffectMoved()
        {
            var moved = new List<string>();
            foreach (var kase in AllCases)
            {
                var emergency = kase as Emergency;
                var plan = PlanOf(emergency != null ? Five(0) : new[] { kase }.Concat(GamePool.Cases.Where(c => c.Id != kase.Id).Take(4)).ToList(), emergency);
                var index = emergency != null ? plan.Game.EmergencyIndex : 0;
                var station = plan.Scene!.Stations[index];
                foreach (var effect in station.Station.Effects.Select(e => e.Target).ToList())
                {
                    var before = station.Targets().ToDictionary(t => t.Key, t => (t.Value.X, t.Value.Z));
                    plan.Scene.ApplyEffect(index, effect);
                    foreach (var (name, now) in station.Targets())
                    {
                        var rules = plan.Game.Stations[index].Targets[name];
                        Assert.That((rules.X, rules.Z), Is.EqualTo((now.X, now.Z)), $"{kase.Id} {name} after {effect}");
                        if (before.TryGetValue(name, out var then) && then != (now.X, now.Z))
                        {
                            moved.Add($"{kase.Id} {name}");
                        }
                    }
                }
            }
            Assert.That(moved, Does.Contain("C10 victim"), string.Join(", ", moved));
        }

        private static IEnumerable<int> Starts() => Enumerable.Range(0, 12);

        /// <summary>
        /// Twelve runs with every case once at every slot and every emergency three times, played to a passed report: at each step the
        /// player finds a place outside the zones from which the aim ray reaches the target, and E or X does the step.
        /// </summary>
        [TestCaseSource(nameof(Starts))]
        public void EveryStepOfEveryStationIsReachedByTheAimRay(int start)
        {
            var emergency = GamePool.Emergencies[start % GamePool.Emergencies.Count];
            var plan = PlanOf(Five(start), emergency);
            var game = plan.Game;
            var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
            var steps = 0;
            while (!game.Finished)
            {
                Assert.That(steps++, Is.LessThan(200));
                if (game.Step == null || game.Paused)
                {
                    game.NextCase();
                    continue;
                }
                player.DoStep();
            }
            var report = game.Report();
            Assert.That(report.Passed, $"{report.Percent} %");
            Assert.That(report.Percent, Is.EqualTo(100));
            Assert.That(report.Completed, Is.EqualTo(6));
            Assert.That(report.Lives, Is.EqualTo(report.MaxLives));
        }

        private static List<Case> Five(int start) =>
            Enumerable.Range(start, 5).Select(i => GamePool.Cases[i % GamePool.Cases.Count]).ToList();
    }
}
