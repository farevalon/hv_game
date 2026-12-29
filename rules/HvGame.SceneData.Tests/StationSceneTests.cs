using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.SceneData.Tests
{
    /// <summary>
    /// T-415: the stations of scene.json give the rules what version 1 gives them, in every recorded trace, at the start and
    /// after every step, and the traces play the same on them.
    /// </summary>
    public class StationSceneTests
    {
        private static IEnumerable<string> Traces() => Trace.Names();

        private static StationScene StationOf(JToken recorded) =>
            StationScene.For(Scene, CaseOf((string)recorded["case"]!), SlotOf(recorded["slot"]!));

        [Test]
        public void TheTracesHaveEveryCase()
        {
            var ids = Trace.Names().SelectMany(n => Trace.Load(n).Json["stations"]!).Select(s => (string)s["case"]!).Distinct();
            Assert.That(ids, Is.EquivalentTo(AllCases.Select(c => c.Id)), "so the comparisons below leave nothing out");
        }

        [TestCaseSource(nameof(Traces))]
        public void TheStationDataEqualTheTraces(string name)
        {
            var stations = (JArray)Trace.Load(name).Json["stations"]!;
            Assert.That(stations, Has.Count.EqualTo(6), "five cases and the kiosk");
            foreach (var recorded in stations.Cast<JObject>())
            {
                AssertSame(Clean((JObject)recorded.DeepClone()), Json(StationOf(recorded).Data()), $"{recorded["case"]} at {recorded["slot"]}");
            }
        }

        [TestCaseSource(nameof(Traces))]
        public void TheBackgroundEqualsTheTraces(string name)
        {
            var json = Trace.Load(name).Json;
            var live = new JArray(new SiteScene(Scene).BackgroundLive().Select(l => Clean(JObject.FromObject(l))));
            AssertSame(json["background"]!, live, "background");
            Assert.That((Scene.Layout.Start.A, Scene.Layout.Start.B), Is.EqualTo(((double)json["start"]!["x"]!, (double)json["start"]!["z"]!)));
        }

        /// <summary>
        /// Every trace again, but with the stations, the background and the moved targets of scene.json instead of the recorded
        /// ones: the rules answer the same to every input.
        /// </summary>
        [TestCaseSource(nameof(Traces))]
        public void ARunPlaysTheSameOnTheScene(string name)
        {
            var trace = Trace.Load(name);
            var (cases, emergency) = Selection.SelectRun(GamePool, trace.Seed, trace.Release);
            var stations = trace.Json["stations"]!.Select(StationOf).ToList();
            var data = stations.Select(s => s.Data()).ToList();
            var kiosk = data[trace.EmergencyIndex];
            data.RemoveAt(trace.EmergencyIndex);
            var start = new FloorPoint(Scene.Layout.Start.A, Scene.Layout.Start.B);
            var game = new RulesGame(GamePool, cases, data, trace.Seed, start, new SiteScene(Scene).BackgroundLive(), emergency, kiosk,
                trace.Weather(GamePool), trace.FreeOrder);
            var moved = 0;
            game.Emitted += e =>
            {
                if (e.Name != "effect")
                {
                    return;
                }
                var index = Convert.ToInt32(e.Args[0]);
                stations[index].ApplyEffect((string)e.Args[1]!);
                foreach (var (target, now) in stations[index].Targets())
                {
                    game.Stations[index].Targets[target] = now;
                }
                moved++;
            };
            var replay = new Replay(game);
            for (var i = 0; i < trace.Ops.Count; i++)
            {
                var op = (JObject)trace.Ops[i].DeepClone();
                op.Remove("retarget");
                var actual = replay.Run(op);
                NameTheSameOfTwo(op, actual, game);
                foreach (var part in new[] { "events", "result", "state" })
                {
                    AssertSame(op[part]!, actual[part]!, $"{name} input {i} ({op["op"]}) {part}");
                }
            }
            Assert.That(moved, Is.EqualTo(trace.Ops.SelectMany(o => o["events"]!).Count(e => (string?)e[0] == "effect")));
        }

        /// <summary>
        /// In the middle between C07's two bays both are nearest, and the last digit decides which of them the rules name: take the
        /// recorded name if that part is as near.
        /// </summary>
        private static void NameTheSameOfTwo(JObject op, JObject actual, RulesGame game)
        {
            if (op.SelectToken("result.update.nearest") is not JObject want || actual.SelectToken("result.update.nearest") is not JObject got
                || (string?)want["label"] == (string?)got["label"])
            {
                return;
            }
            var near = game.Stations.SelectMany(s => s.Live).Where(l => l.Label == (string?)want["label"])
                .Min(l => game.DistanceTo((double)op["x"]!, (double)op["z"]!, l));
            Assert.That((double)got["distance"]!, Is.EqualTo(near).Within(1e-9), $"{want["label"]} and {got["label"]} are as near");
            got["label"] = want["label"];
        }

        /// <summary>Where an effect moved a target (C10), the scene has the point that the trace recorded, and nothing else moves.</summary>
        [TestCaseSource(nameof(Traces))]
        public void TargetsMovedByEffectsEqualTheTraces(string name)
        {
            var trace = Trace.Load(name);
            var stations = trace.Json["stations"]!.Select(StationOf).ToList();
            foreach (var op in trace.Ops)
            {
                var events = (JArray)op["events"]!;
                for (var i = 0; i < events.Count; i++)
                {
                    if ((string?)events[i][0] != "effect")
                    {
                        continue;
                    }
                    var station = stations[(int)events[i][1]!];
                    var where = $"{station.Case.Id} after {events[i][2]}";
                    var before = station.Targets();
                    station.ApplyEffect((string)events[i][2]!);
                    var recorded = op["retarget"]?.FirstOrDefault(r => (int)r["event"]! == i)?["targets"] as JObject;
                    foreach (var (target, now) in station.Targets())
                    {
                        var want = recorded?[target] ?? JObject.FromObject(before[target]);
                        var at = new Point3((double)want["x"]!, (double)want["y"]!, (double)want["z"]!);
                        AssertSame(at, new Point3(now.X, now.Y, now.Z), $"{where}: {target}");
                    }
                }
            }
        }

        [Test]
        public void EveryCaseStandsAtEverySlot()
        {
            foreach (var kase in AllCases)
            {
                foreach (var slot in GamePool.Layout.Slots.Append(GamePool.Layout.EmergencySlot))
                {
                    var station = StationScene.For(Scene, kase, slot);
                    var data = station.Data();
                    var a = slot.FacingDeg * Math.PI / 180;
                    AssertSame(new Point3(Math.Sin(a), 0, Math.Cos(a)), station.Pose.Turn.Apply(new Point3(0, 0, 1)), $"{kase.Id} front", 1e-12);
                    AssertSame(station.Slot.Pose.Turn, station.Pose.Turn, "the file's quaternion says the same");
                    foreach (var target in kase.Steps.Select(s => s is InteractStep i ? i.Target : (s as UseStep)?.Target).OfType<string>())
                    {
                        Assert.That(data.Targets, Contains.Key(target), kase.Id);
                    }
                }
            }
        }

        /// <summary>The obstacles of version 1 at every slot and after every effect (tests/parity/stations.json).</summary>
        [Test]
        public void ObstaclesEqualVersion1()
        {
            var checkedEffects = 0;
            foreach (var entry in JArray.Parse(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "stations.json"))))
            {
                var station = StationOf(entry);
                var want = entry["obstacles"]!;
                AssertObstacles(want, station, Near, $"{entry["case"]} at {entry["slot"]}");
                foreach (var effect in entry["effects"]!)
                {
                    var target = (string)effect["target"]!;
                    station.ApplyEffect(target);
                    want = effect["obstacles"] ?? want;
                    // Version 1 also counts the sign on C01's placed barrier, which stands 1 cm in front and higher.
                    AssertObstacles(want, station, target == "barrier" ? 0.0101 : Near, $"{entry["case"]} at {entry["slot"]} after {target}", target == "barrier" ? 1.0 : null);
                    checkedEffects++;
                }
            }
            Assert.That(checkedEffects, Is.GreaterThan(20));
        }

        private static void AssertObstacles(JToken want, StationScene station, double within, string where, double? barrierTop = null)
        {
            // Version 1 takes a group of parts as one box.
            var got = station.Obstacles().GroupBy(o => station.Part(o.Key).Group?.Id ?? o.Key)
                .Select(g => g.Select(o => Numbers(o.Value)).Aggregate((a, b) => a.Select((v, i) => i < 3 ? Math.Min(v, b[i]) : Math.Max(v, b[i])).ToArray())).ToList();
            var boxes = want.Select(w => w.Select(v => (double)v).ToArray()).ToList();
            foreach (var box in boxes.Where(b => barrierTop != null && b[4] > 1.4 && b[4] < 1.5))
            {
                box[4] = barrierTop!.Value;
            }
            Assert.That(got, Has.Count.EqualTo(boxes.Count), where);
            Assert.That(boxes.All(b => got.Any(g => Same(b, g, within))), Is.True, where);
        }

        /// <summary>The parts are where the rules' boxes say, before and after every step: what is seen is what counts.</summary>
        [Test]
        public void ThePartsStandWhereTheRulesCountThem()
        {
            foreach (var kase in AllCases)
            {
                var station = StationScene.For(Scene, kase, kase is Emergency ? GamePool.Layout.EmergencySlot : GamePool.Layout.Slots[1]);
                var data = station.Data();
                for (var i = 0; i < data.Live.Count; i++)
                {
                    var part = station.Part(station.Station.Live[i].Part);
                    var box = data.Live[i].Box;
                    var want = new[] { box.Min.X, box.Min.Y, box.Min.Z, box.Max.X, box.Max.Y, box.Max.Z };
                    Assert.That(Same(want, Numbers(part.Body()!.Bounds()), 3e-5), Is.True, $"{kase.Id} {part.Id}: the part");
                    Assert.That(Same(want, Numbers(part.AimBox()!.Bounds()), 3e-5), Is.True, $"{kase.Id} {part.Id}: the aim");
                    Assert.That(part.Source.Aim!.Index, Is.EqualTo(i));
                }
                foreach (var step in station.Entry.Steps.Select(s => s.Target).Prepend(""))
                {
                    if (step != "")
                    {
                        station.ApplyEffect(step);
                    }
                    foreach (var (id, box) in station.Obstacles())
                    {
                        Assert.That(Same(Numbers(box), Numbers(station.Part(id).Body()!.Bounds()), 3e-5), Is.True, $"{kase.Id} {id} after '{step}'");
                    }
                }
            }
        }

        [Test]
        public void TheAimFindsEveryStepTarget()
        {
            foreach (var kase in AllCases)
            {
                var station = StationScene.For(Scene, kase, GamePool.Layout.Slots[0]);
                var balls = station.AimBalls();
                var parts = station.Parts.Where(p => p.Source.Aim?.Kind == SceneAimKind.Target).ToList();
                Assert.That(balls.Select(b => b.Target).Concat(parts.Select(p => p.Source.Aim!.Target!)).Distinct(),
                    Is.SupersetOf(station.Station.Targets.Keys), kase.Id);
                var targets = station.Targets();
                foreach (var part in parts)
                {
                    var at = targets[part.Source.Aim!.Target!];
                    var box = Numbers(part.AimBox()!.Bounds());
                    var p = new[] { at.X, at.Y, at.Z };
                    Assert.That(Enumerable.Range(0, 3).All(i => p[i] >= box[i] - 0.01 && p[i] <= box[i + 3] + 0.01), Is.True, $"{kase.Id} {part.Id}");
                }
                foreach (var ball in balls)
                {
                    AssertSame(new Point3(targets[ball.Target].X, targets[ball.Target].Y, targets[ball.Target].Z), ball.At, $"{kase.Id} {ball.Target}");
                }
            }
        }

        [Test]
        public void EffectsShowTurnAndMove()
        {
            StationScene At(string id) => StationScene.For(Scene, CaseOf(id), GamePool.Layout.Slots[2]); // not turned

            var c01 = At("C01");
            Assert.That(c01.Part("Barrier sign").Shown, Is.False);
            Assert.That(c01.ApplyEffect("barrier"), Has.Count.EqualTo(3));
            Assert.That(c01.Part("Barrier sign").Shown, Is.True);
            Assert.That(c01.Part("Barrier rail").World.At.Z, Is.EqualTo(c01.Pose.At.Z + 2).Within(1e-9));
            Assert.That(c01.ApplyEffect("nothing"), Is.Empty);

            var c02 = At("C02");
            var blade = c02.Parts.Single(p => p.Group?.Id == "Blade" && p.Source is SceneStationPart { Kind: SceneStationPartKind.Live });
            var closed = blade.AimBox()!.Bounds();
            Assert.That(c02.Parts.Any(p => p.Group?.Id == "Earth leads" && p.Shown), Is.False);
            c02.ApplyEffect("handle");
            Assert.That(blade.AimBox()!.Bounds().High.Y, Is.GreaterThan(closed.High.Y + 0.3), "the blade swings up");
            c02.ApplyEffect("earth_point");
            Assert.That(c02.Parts.Where(p => p.Group?.Id == "Earth leads").All(p => p.Shown), Is.True);
            var ladder = c02.Ladders.Single();
            AssertSame(new Point3(c02.Pose.At.X + 0.3, 0, c02.Pose.At.Z + 0.95), ladder.Raised.At, "the ladder's foot");
            Assert.That(c02.Entry.Steps.Where(s => s.Target == "ladder").Select(s => s.Ladder), Is.EqualTo(new LadderMove?[] { LadderMove.Up, LadderMove.Down }));

            var c07 = At("C07");
            Assert.That(c07.Part("24 kV feeder conductors").Look, Is.Null);
            c07.ApplyEffect("earth_switch");
            Assert.That(Scene.Looks, Contains.Key(c07.Part("24 kV feeder conductors").Look!));

            var c10 = At("C10");
            Assert.That(c10.Part("casualty (still in contact)").AimBox(), Is.Not.Null);
            c10.ApplyEffect("isolator");
            Assert.That(c10.Part("casualty (still in contact)").AimBox(), Is.Null);
            Assert.That(c10.Part("victim").CasualtyPose, Is.EqualTo("down"));
            Assert.That(c10.Part("victim").AimBox()!.Size.Z, Is.EqualTo(1.75));
            c10.ApplyEffect("victim");
            Assert.That(c10.Part("victim").CasualtyPose, Is.EqualTo("airway"));
            Assert.That(c10.Part("victim").AimBox()!.Size.Z, Is.EqualTo(1.75), "the first aid does not move the casualty");
            c10.ApplyEffect("victim");
            Assert.That(c10.Part("victim").CasualtyPose, Is.EqualTo("recovery"));

            var kiosk = StationScene.For(Scene, CaseOf("E04"), GamePool.Layout.EmergencySlot);
            Assert.That(kiosk.Groups.Single(g => g.Id == "Smoke").Shown, Is.False);
            Assert.That(kiosk.ShowEmergencySmoke(true), Is.True);
            Assert.That(kiosk.Parts.Any(p => p.Group?.Id == "Smoke" && p.Shown), Is.True);
            kiosk.ApplyEffect("smoke_panel");
            Assert.That(kiosk.Groups.Single(g => g.Id == "Smoke").Shown, Is.False);
            Assert.That(c01.ShowEmergencySmoke(true), Is.False);
        }

        [Test]
        public void ConnectionsComeAndGoWithTheirSteps()
        {
            var some = 0;
            foreach (var kase in AllCases)
            {
                var station = StationScene.For(Scene, kase, GamePool.Layout.Slots[0]);
                Assert.That(station.ShownConnections().Any(c => c.After != null), Is.False, kase.Id);
                foreach (var target in station.Station.Connections.SelectMany(c => new[] { c.Until, c.After }).OfType<string>().Distinct().ToList())
                {
                    station.ApplyEffect(target);
                    Assert.That(station.ShownConnections().Any(c => c.Until == target), Is.False, kase.Id);
                    Assert.That(station.ShownConnections().Count(c => c.After == target), Is.EqualTo(station.Station.Connections.Count(c => c.After == target)));
                    some++;
                }
            }
            Assert.That(some, Is.GreaterThan(0));
        }

        [Test]
        public void TwoRunsDoNotShareTheirState()
        {
            var first = StationScene.For(Scene, CaseOf("C10"), GamePool.Layout.Slots[0]);
            first.ApplyEffect("isolator");
            var second = StationScene.For(Scene, CaseOf("C10"), GamePool.Layout.Slots[0]);
            Assert.That(second.Part("victim").Size!.Y, Is.EqualTo(1.8));
            Assert.That(second.Targets()["victim"].Y, Is.EqualTo(0.9).Within(1e-9));
        }

        [Test]
        public void BoxesStayBoxesInUnity()
        {
            foreach (var kase in AllCases)
            {
                foreach (var part in StationScene.For(Scene, kase, GamePool.Layout.Slots[3]).Parts)
                {
                    if (part.Body() is { } box)
                    {
                        var unity = SceneAxes.Box(box).Bounds();
                        Assert.That(Same(Numbers(unity), Numbers(SceneAxes.Extent(box.Bounds())), 1e-9), Is.True, $"{kase.Id} {part.Id}");
                        Assert.That(unity.Low.Z, Is.LessThanOrEqualTo(unity.High.Z));
                    }
                }
            }
        }

        [Test]
        public void AnotherPoolsSlotOrCaseIsAnError()
        {
            var slot = JObject.Parse("""{"x": 1, "z": 2, "facing_deg": 90}""").ToObject<Slot>()!;
            Assert.That(Assert.Throws<ArgumentException>(() => StationScene.For(Scene, CaseOf("C01"), slot))!.Message, Does.Contain("no slot at (1, 2) facing 90"));
            var kase = new Case();
            Assert.Throws<ArgumentException>(() => StationScene.For(Scene, kase, GamePool.Layout.Slots[0]));
        }

        [Test]
        public void TheSiteClosesTheSectionAndLeavesTheRouteFree()
        {
            var site = new SiteScene(Scene);
            var obstacles = site.Obstacles();
            // Every solid part but the ground, unless it hangs above a raised hand (T-436).
            Assert.That(obstacles.Keys, Is.EquivalentTo(site.Parts.Where(p => p.Collider != null && p.Source is not SceneSitePart { Kind: SceneSitePartKind.Ground }
                && p.Body()!.Bounds().Low.Y <= Zones.ReachHeightM).Select(p => p.Id)));
            double half = Scene.Layout.AreaM / 2, body = 0.25;
            bool Blocked(double x, double z) => obstacles.Values.Any(b =>
                x > b.Low.X - body && x < b.High.X + body && z > b.Low.Z - body && z < b.High.Z + body);
            for (var t = -half; t <= half; t += 0.1)
            {
                Assert.That(Blocked(t, -half) && Blocked(t, half) && Blocked(-half, t) && Blocked(half, t), Is.True, $"the fence is closed at {t}");
            }
            for (var i = 1; i < Scene.Site.Route.Count; i++)
            {
                Point2 a = Scene.Site.Route[i - 1], b = Scene.Site.Route[i];
                for (var t = 0.0; t <= 1; t += 0.02)
                {
                    Assert.That(Blocked(a.A + (b.A - a.A) * t, a.B + (b.B - a.B) * t), Is.False, $"leg {i} of the route is free");
                }
            }
        }
    }
}
