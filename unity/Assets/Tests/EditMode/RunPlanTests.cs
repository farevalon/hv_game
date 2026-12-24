using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-252 without a scene: the run's world as data (stations in Game.Cases order with the kiosk at
    /// EmergencyIndex, the rules get the builders' StationData and the site's background, the spawn pose faces the
    /// first station), the event hub, the panel registry and host, and the hand-over being consumed.
    /// </summary>
    public class RunPlanTests
    {
        private static string PoolJson =>
            File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json"));

        private static BootResult Slice() =>
            BootResult.Create(PoolJson, new RunOptions(7, RunOptions.DefaultRelease, true, releaseFromAddress: false));

        private static RunPlan PlanOf(BootResult run) =>
            RunPlan.For(run.Pool, run.Cases, run.Emergency, run.Options.Seed);

        [TearDown]
        public void Clean() => RunContext.Clear();

        [Test]
        public void SliceRouteIsC01ThenTheKiosk()
        {
            var run = Slice();
            Assert.AreEqual(BootStatus.Ready, run.Status, run.Message);
            var plan = PlanOf(run);
            var game = plan.Game;
            CollectionAssert.AreEqual(new[] { "C01", "E04" }, game.Cases.Select(c => c.Id).ToArray());
            Assert.AreEqual(1, game.EmergencyIndex);
            Assert.AreEqual(7, game.Seed);
            CollectionAssert.AreEqual(new[] { "C01", "E04" }, plan.RouteStations.Select(s => s.Case.Id).ToArray());
            Assert.AreSame(plan.Kiosk, plan.RouteStations[game.EmergencyIndex]);
            Assert.AreSame(run.Pool.Layout.Slots[0], plan.RouteStations[0].Slot, "cases take layout.slots in route order");
            Assert.AreSame(run.Pool.Layout.EmergencySlot, plan.Kiosk.Slot, "the kiosk stands at emergency_slot");
            Assert.IsEmpty(plan.Unbuilt);
        }

        [Test]
        public void TheRulesGetTheBuildersStationData()
        {
            var plan = PlanOf(Slice());
            var game = plan.Game;
            Assert.AreEqual(plan.RouteStations.Count, game.Stations.Count);
            for (var i = 0; i < game.Stations.Count; i++)
            {
                var expected = plan.RouteStations[i].Data();
                var actual = game.Stations[i];
                Assert.AreEqual(expected.Approach.X, actual.Approach.X, 1e-9, $"station {i} approach x");
                Assert.AreEqual(expected.Approach.Z, actual.Approach.Z, 1e-9, $"station {i} approach z");
                CollectionAssert.AreEquivalent(expected.Targets.Keys, actual.Targets.Keys, $"station {i} targets");
                CollectionAssert.AreEqual(expected.Live.Select(p => p.Label), actual.Live.Select(p => p.Label));
                Assert.IsTrue(actual.Live.All(p => p.StationIndex == i), "live parts know their route index");
            }
            Assert.Greater(game.Stations[0].Live.Count, 0, "C01's cable terminations are live");
            CollectionAssert.AreEqual(plan.Site.BackgroundLive().Select(p => p.Label), game.Background.Select(p => p.Label));
            Assert.Greater(game.Background.Count, 0);
        }

        [Test]
        public void RouteLineSkipsTheKiosk()
        {
            var run = Slice();
            var plan = PlanOf(run);
            var layout = run.Pool.Layout;
            var expected = new List<(double, double)>
            {
                (layout.Start.X, layout.Start.Z), SitePlan.Approach(layout.Slots[0]), (layout.Start.X, layout.Start.Z),
            };
            CollectionAssert.AreEqual(expected, plan.Site.Route, "main.js buildRoute: start, case approaches, start");
        }

        [Test]
        public void PlayerStartsAtTheStartFacingTheFirstStation()
        {
            var run = Slice();
            var plan = PlanOf(run);
            var start = run.Pool.Layout.Start;
            Assert.AreEqual(start.X, plan.Spawn.X, 1e-6);
            Assert.AreEqual(start.Z, plan.Spawn.Z, 1e-6);
            var (ax, az) = plan.RouteStations[0].Approach;
            var (dx, dz) = PlayerMotion.Step(0f, 1f, plan.Spawn.Yaw, false, 1f);
            var length = Math.Sqrt((ax - start.X) * (ax - start.X) + (az - start.Z) * (az - start.Z));
            Assert.AreEqual((ax - start.X) / length, dx / PlayerMotion.WalkSpeed, 1e-4, "walks towards approach x");
            Assert.AreEqual((az - start.Z) / length, dz / PlayerMotion.WalkSpeed, 1e-4, "walks towards approach z");
        }

        [Test]
        public void SpawnYawFacesTheFirstApproachAndIntoTheSite()
        {
            // T-261: main.js teleports to layout.start and calls controls.lookAt(approaches[0]); the gate is in the
            // fence, so facing away from the site (a three.js yaw copied without the half turn) would face the fence.
            var run = Slice();
            var plan = PlanOf(run);
            var start = run.Pool.Layout.Start;
            var (ax, az) = SitePlan.Approach(run.Pool.Layout.Slots[0]);
            var expected = Math.Atan2(ax - start.X, az - start.Z);
            var diff = Math.Abs(Math.IEEERemainder(plan.Spawn.Yaw - expected, 2 * Math.PI));
            Assert.Less(diff * 180 / Math.PI, 10.0, $"spawn yaw {plan.Spawn.Yaw} vs towards the first approach {expected}");
            var (dx, dz) = PlayerMotion.Step(0f, 1f, plan.Spawn.Yaw, false, 1f);
            Assert.Less(dx * start.X + dz * start.Z, 0.0, "forward points into the site (towards its centre)");
        }

        [Test]
        public void PlayerLinesAreInvariant()
        {
            Assert.AreEqual("[Player] spawn x=0.00 z=8.50 yaw=-126.9",
                GameRunner.SpawnLine(0f, 8.5f, (float)Math.Atan2(-4, -3)));
            Assert.AreEqual("[Player] pos x=-1.25 z=7.00", GameRunner.PositionLine(-1.25f, 7f));
            Assert.AreEqual("[Player] look yaw=-126.9 pitch=10.0",
                GameRunner.LookLine((float)Math.Atan2(-4, -3), (float)(10 * Math.PI / 180)));
            Assert.AreEqual("[Player] pointer lock on", GameRunner.LockLine(true));
            Assert.AreEqual("[Player] pointer lock off", GameRunner.LockLine(false));
            Assert.AreEqual(20f, GameRunner.HeadingDifferenceDegrees((float)(170 * Math.PI / 180),
                (float)(-170 * Math.PI / 180)), 1e-3, "the short way round");
        }

        [Test]
        public void PositionLineIsDueAfterASecondAndFiveCentimetres()
        {
            // T-262: a 0.05 m step, so the line after the feet stop is at most 0.05 m short of where they stopped.
            Assert.AreEqual(0.05f, GameRunner.PositionLogMinMetres);
            Assert.AreEqual(1f, GameRunner.PositionLogMinSeconds);
            Assert.IsTrue(GameRunner.PositionLogDue(0f, 8.5f, 10f, 0f, 8.44f, 11f), "0.06 m after 1 s");
            Assert.IsTrue(GameRunner.PositionLogDue(0f, 8.5f, 10f, -3f, 6f, 12.5f), "far after 2.5 s");
            Assert.IsFalse(GameRunner.PositionLogDue(0f, 8.5f, 10f, -3f, 6f, 10.9f), "at most once a second");
            Assert.IsFalse(GameRunner.PositionLogDue(0f, 8.5f, 10f, 0.03f, 8.47f, 20f), "under 0.05 m: standing still");
        }

        [Test]
        public void ReleaseDrawKeepsTheRouteOrderWithBareStations()
        {
            var run = BootResult.Create(PoolJson, new RunOptions(42, "v2.0", true));
            Assert.AreEqual(BootStatus.Ready, run.Status, run.Message);
            var plan = PlanOf(run);
            var game = plan.Game;
            Assert.AreEqual(6, game.Cases.Count);
            Assert.AreEqual(game.Cases.Count, plan.RouteStations.Count);
            for (var i = 0; i < game.Cases.Count; i++)
            {
                var station = plan.RouteStations[i];
                if (station == null)
                {
                    CollectionAssert.Contains(plan.Unbuilt, game.Cases[i].Id);
                    Assert.IsEmpty(game.Stations[i].Live, "a bare station has no live parts");
                }
                else
                {
                    Assert.AreEqual(game.Cases[i].Id, station.Case.Id, $"route index {i}");
                }
            }
            Assert.AreEqual(run.Emergency.Id, game.Cases[game.EmergencyIndex].Id);
        }

        [Test]
        public void VicinityOfC01WithoutPpeReachesTheHub()
        {
            var plan = PlanOf(Slice());
            var game = plan.Game;
            var hub = new GameEventHub();
            game.Emitted += hub.Raise;
            var seen = new List<GameEvent>();
            using (hub.On(GameEventNames.Vicinity, seen.Add))
            {
                var (x, z) = VicinityPoint(game, 0);
                game.Update(0.1, x, z);
            }
            Assert.AreEqual(1, seen.Count, "one vicinity warning");
            Assert.IsTrue(seen[0].Arg<bool>(1), "without the 24 kV PPE");
            Assert.Less(game.RouteTime, game.RouteTimeTotal, "the route clock ran");
        }

        /// <summary>
        /// A feet position in front of the first live part of route station <paramref name="index"/>, halfway between
        /// the level's DL and DV from the body surface (towards the station's approach).
        /// </summary>
        internal static (double X, double Z) VicinityPoint(HvGame.Rules.Game game, int index)
        {
            var station = game.Stations[index];
            var part = station.Live[0];
            var level = game.Pool.Voltages[part.Voltage];
            var box = part.Box;
            double cx = (box.Min.X + box.Max.X) / 2, cz = (box.Min.Z + box.Max.Z) / 2;
            double vx = station.Approach.X - cx, vz = station.Approach.Z - cz;
            var length = Math.Sqrt(vx * vx + vz * vz);
            vx /= length;
            vz /= length;
            var half = Math.Abs(vx) * (box.Max.X - box.Min.X) / 2 + Math.Abs(vz) * (box.Max.Z - box.Min.Z) / 2;
            var reach = half + FirstPersonPlayer.BodyRadius + (level.DlM + level.DvM) / 2;
            return (cx + vx * reach, cz + vz * reach);
        }

        [Test]
        public void HubRaisesToAllThenNamedHandlersAndSurvivesAThrowingOne()
        {
            var hub = new GameEventHub();
            var errors = new List<Exception>();
            hub.OnError = errors.Add;
            var calls = new List<string>();
            hub.Emitted += e => calls.Add("all:" + e.Name);
            hub.Emitted += _ => throw new InvalidOperationException("broken panel");
            var sub = hub.On("say", e => calls.Add("say:" + e.Arg<string>(0)));
            hub.On("lives", _ => calls.Add("lives"));
            hub.Raise(new GameEvent("say", new object[] { "hello", "info", 3.0 }));
            sub.Dispose();
            sub.Dispose(); // twice is harmless
            hub.Raise(new GameEvent("say", new object[] { "again", "info", 3.0 }));
            CollectionAssert.AreEqual(new[] { "all:say", "say:hello", "all:say" }, calls);
            Assert.AreEqual(2, errors.Count);
        }

        [Test]
        public void EventNamesAreTheOnesTheRulesEmit()
        {
            var rules = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "rules", "HvGame.Rules", "Runtime"));
            var emitted = new HashSet<string>();
            foreach (var file in Directory.GetFiles(rules, "Game*.cs"))
            {
                foreach (Match m in Regex.Matches(File.ReadAllText(file), "Emit\\(\"([a-zA-Z]+)\""))
                {
                    emitted.Add(m.Groups[1].Value);
                }
            }
            emitted.Add(GameEventNames.Say); // via Say()
            emitted.Add(GameEventNames.Sound); // via Sound()
            CollectionAssert.AreEquivalent(emitted, GameEventNames.All);
        }

        [Test]
        public void RegistryNamesKnownSlotsAndEachPanelOnce()
        {
            // Several panels may share a slot (the HUD and the aim prompt both live in "hud"), but each panel type is
            // registered once and every slot is a known container in Game.uxml.
            var slots = GamePanelRegistry.Panels.Select(p => p.Slot).ToList();
            CollectionAssert.IsSubsetOf(slots.Distinct().ToList(), GamePanelSlots.All);
            var types = GamePanelRegistry.Panels.Select(p => p.Create().GetType()).ToList();
            CollectionAssert.AllItemsAreUnique(types);
        }

        [Test]
        public void GameUxmlHasOneContainerPerSlot()
        {
            var uxml = File.ReadAllText(Path.Combine(Application.dataPath, "UI", "Screens", "Game.uxml"));
            var names = Regex.Matches(uxml, "class=\"panel-slot\"").Count;
            Assert.AreEqual(GamePanelSlots.All.Count, names);
            foreach (var slot in GamePanelSlots.All)
            {
                StringAssert.Contains($"name=\"{slot}\" class=\"panel-slot\"", uxml);
            }
        }

        [Test]
        public void HostAttachesTicksAndDetachesPanels()
        {
            var root = GamePanelHost.BuildContainers();
            var hud = new FakePanel();
            var pause = new FakePanel();
            var host = new GamePanelHost();
            host.Attach(null, root, new[]
            {
                new GamePanelEntry(GamePanelSlots.Hud, () => hud),
                new GamePanelEntry(GamePanelSlots.Pause, () => pause),
            });
            Assert.AreSame(root.Q<VisualElement>("hud"), hud.Container);
            Assert.AreSame(root.Q<VisualElement>("pause"), pause.Container);
            Assert.IsFalse(host.AnyOpen);
            pause.Open = true;
            Assert.IsTrue(host.AnyOpen, "an open overlay stops play");
            host.Tick(0.5f);
            Assert.AreEqual(0.5f, hud.Ticked);
            host.Detach();
            Assert.IsTrue(hud.Detached && pause.Detached);
            Assert.IsEmpty(host.Panels);
        }

        [Test]
        public void HostIsolatesPanelsThatThrow()
        {
            var root = GamePanelHost.BuildContainers();
            var errors = new List<Exception>();
            var host = new GamePanelHost { OnError = errors.Add };
            var broken = new FakePanel { ThrowOnAttach = true };
            var hud = new FakePanel();
            var pause = new FakePanel();
            host.Attach(null, root, new[]
            {
                new GamePanelEntry(GamePanelSlots.Inventory, () => broken),
                new GamePanelEntry("nope", () => new FakePanel()),
                new GamePanelEntry(GamePanelSlots.Question, () => throw new InvalidOperationException("ctor")),
                new GamePanelEntry(GamePanelSlots.Hud, () => hud),
                new GamePanelEntry(GamePanelSlots.Pause, () => pause),
            });
            Assert.AreEqual(3, errors.Count, "a throwing Attach, a missing slot and a throwing constructor");
            Assert.IsInstanceOf<ArgumentException>(errors[1], "the missing slot is named");
            CollectionAssert.AreEqual(new[] { hud, pause }, host.Panels, "the later panels still attach");
            Assert.AreSame(root.Q<VisualElement>("hud"), hud.Container);

            errors.Clear();
            hud.ThrowOnTick = true;
            hud.ThrowOnOpen = true;
            host.Tick(0.25f);
            Assert.AreEqual(0.25f, pause.Ticked, "a throwing Tick does not stop the next panel");
            Assert.IsFalse(host.AnyOpen, "a throwing Open counts as closed");
            pause.Open = true;
            Assert.IsTrue(host.AnyOpen, "the next panel is still asked");
            hud.ThrowOnDetach = true;
            host.Detach();
            Assert.IsTrue(pause.Detached, "a throwing Detach does not stop the next panel");
            Assert.IsEmpty(host.Panels);
            Assert.AreEqual(4, errors.Count, "Tick, Open twice, Detach");
        }

        [Test]
        public void RunContextIsConsumed()
        {
            var run = Slice();
            RunContext.Set(run);
            Assert.AreSame(run, RunContext.Take());
            Assert.IsNull(RunContext.Current);
            Assert.IsNull(RunContext.Take());
        }

        private sealed class FakePanel : IGamePanel
        {
            private bool _open;

            public bool Open
            {
                get => ThrowOnOpen ? throw new InvalidOperationException("open") : _open;
                set => _open = value;
            }

            public VisualElement Container;

            public float Ticked;

            public bool Detached;

            public bool ThrowOnAttach;

            public bool ThrowOnTick;

            public bool ThrowOnOpen;

            public bool ThrowOnDetach;

            public void Attach(GameRunner runner, VisualElement container)
            {
                if (ThrowOnAttach)
                {
                    throw new InvalidOperationException("attach");
                }
                Container = container;
            }

            public void Tick(float dt)
            {
                if (ThrowOnTick)
                {
                    throw new InvalidOperationException("tick");
                }
                Ticked += dt;
            }

            public void Detach()
            {
                if (ThrowOnDetach)
                {
                    throw new InvalidOperationException("detach");
                }
                Detached = true;
            }
        }
    }
}
