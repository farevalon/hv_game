#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using NUnit.Framework;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-295: the action layer drives the rules headless. Walking into a live zone emits <c>electrocuted</c> and then
    /// <c>respawn</c> at the station's approach; pause stops the clocks and the feet; the view toggle never reaches the
    /// rules; tool keys pick the tool in hand.
    /// </summary>
    public class GameActionsTests
    {
        /// <summary>Seed 42 in release v2.0: C06, C01, E04, C11, C05, C07 (tests/parity/traces/full-marks-seed-42.json).</summary>
        private static RunPlan Run() => RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");

        private static void Face(GameActions actions, double x, double z) =>
            actions.Yaw = PlayerMotion.YawTowards(actions.X, actions.Z, x, z);

        [Test]
        public void TheRunIsTheSeedsAndSpawnsAtTheStartFacingTheFirstApproach()
        {
            var run = Run();
            Assert.That(run.Game.Cases.Select(c => c.Id), Is.EqualTo(new[] { "C06", "C01", "E04", "C11", "C05", "C07" }));
            Assert.That(run.Unbuilt, Is.Empty, "release v2.0 is built completely");
            Assert.That(run.Kiosk!.Case.Id, Is.EqualTo("E04"));
            var actions = new GameActions(run);
            Assert.That((actions.X, actions.Z), Is.EqualTo((0.0, 8.5)));
            var (dx, dz) = PlayerMotion.Step(1, 0, actions.Yaw, false, 1);
            var approach = run.Game.Stations[0].Approach;
            double ax = approach.X - actions.X, az = approach.Z - actions.Z;
            var cos = (dx * ax + dz * az) / (Math.Sqrt(dx * dx + dz * dz) * Math.Sqrt(ax * ax + az * az));
            Assert.That(cos, Is.EqualTo(1).Within(1e-9), "forward leads to the first approach");
        }

        [Test]
        public void WalkingIntoALiveZoneElectrocutesAndRespawnsAtTheApproach()
        {
            var run = Run();
            var actions = new GameActions(run);
            var events = new List<GameEvent>();
            run.Game.Emitted += events.Add;
            // C01's open 24 kV cabinet (route index 1, slot 1): from its approach, walk straight at the open cell.
            var c01 = run.RouteStations[1]!;
            Assert.That(c01.Case.Id, Is.EqualTo("C01"));
            var approach = run.Game.Stations[1].Approach;
            (actions.Mover.X, actions.Mover.Z) = (approach.X, approach.Z);
            Face(actions, c01.Slot.X, c01.Slot.Z);
            var walk = new ActionFrame { Forward = 1 };
            for (var i = 0; i < 100 && !events.Any(e => e.Name == "electrocuted"); i++)
            {
                actions.Step(walk, 0.05, null);
            }
            var shock = events.FirstOrDefault(e => e.Name == "electrocuted");
            Assert.That(shock, Is.Not.Null, "walking into the live working zone is electrocution");
            Assert.That(shock!.Arg<ElectrocutionInfo>(0).Voltage, Is.EqualTo("24 kV"), "the level label");
            Assert.That(run.Game.Lives, Is.EqualTo(RulesGame.MaxLives - 1));
            Assert.That(run.Game.Dying, Is.True);
            // Frozen while dying: the feet do not move, whatever the input.
            var (x, z) = (actions.X, actions.Z);
            actions.Step(walk, 0.05, null);
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)));
            for (var i = 0; i < 400 && !events.Any(e => e.Name == "respawn"); i++)
            {
                actions.Step(walk, 0.1, null);
            }
            var respawn = events.FirstOrDefault(e => e.Name == "respawn");
            Assert.That(respawn, Is.Not.Null, "the death sequence ends with a respawn");
            // The rules' respawn point (the start: C06, the current case, was not reached yet), out of any zone.
            var (rx, rz) = (respawn!.Arg<double>(0), respawn.Arg<double>(1));
            Assert.That((rx, rz), Is.EqualTo((run.Game.Start.X, run.Game.Start.Z)));
            Assert.That(Math.Sqrt(Math.Pow(actions.X - rx, 2) + Math.Pow(actions.Z - rz, 2)), Is.LessThan(0.5),
                "the feet follow the respawn");
            Assert.That(run.Game.VerdictAt(actions.X, actions.Z), Is.Not.EqualTo(Verdict.ViolationLiveZone));
        }

        [Test]
        public void PauseStopsTheClockAndTheFeet()
        {
            var run = Run();
            var actions = new GameActions(run);
            var paused = new List<bool>();
            actions.PauseChanged += paused.Add;
            actions.Step(new ActionFrame { Pause = true }, 0.05, null);
            Assert.That(actions.Paused, Is.True);
            var time = run.Game.RouteTime;
            var (x, z) = (actions.X, actions.Z);
            actions.Step(new ActionFrame { Forward = 1 }, 0.1, null);
            Assert.That(run.Game.RouteTime, Is.EqualTo(time), "the route clock stands still");
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)));
            actions.Step(new ActionFrame { Pause = true, Forward = 1 }, 0.1, null);
            Assert.That(actions.Paused, Is.False);
            Assert.That(run.Game.RouteTime, Is.LessThan(time));
            Assert.That(paused, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void TheViewToggleAndLookStayOutOfTheRules()
        {
            var run = Run();
            var actions = new GameActions(run);
            var events = new List<string>();
            run.Game.Emitted += e => events.Add(e.Name);
            Assert.That(actions.View, Is.EqualTo(ViewMode.Third), "third person by default, as /play/");
            actions.Step(new ActionFrame { ToggleView = true, Pointer = (120, -40) }, 0.016, null);
            Assert.That(actions.View, Is.EqualTo(ViewMode.First));
            Assert.That(actions.Pitch, Is.GreaterThan(0));
            Assert.That(events, Is.Empty, "turning the camera emits nothing");
            actions.AllowThirdPerson = false;
            actions.Step(new ActionFrame { ToggleView = true }, 0.016, null);
            Assert.That(actions.View, Is.EqualTo(ViewMode.First), "VR stays in first person");
        }

        [Test]
        public void ToolKeysAndButtonsReachTheRules()
        {
            var run = Run();
            var actions = new GameActions(run);
            var asked = 0;
            actions.InventoryRequested += () => asked++;
            var game = run.Game;
            // Carry two tools (the inventory panel comes in PR 3), then pick them with 1-9 and Q.
            var tools = game.Pool.Items.Where(i => i.Kind == "tool").Take(2).Select(i => i.Id).ToList();
            Assert.That(tools, Has.Count.EqualTo(2));
            foreach (var id in tools)
            {
                game.ToggleItem(id);
            }
            actions.Step(new ActionFrame { Slot = 2 }, 0.016, null);
            var second = game.Held;
            actions.Step(new ActionFrame { NextTool = true }, 0.016, null);
            Assert.That(game.Held, Is.Not.EqualTo(second), "Q steps to the next carried tool");
            actions.Step(new ActionFrame { Inventory = true }, 0.016, null);
            Assert.That(asked, Is.EqualTo(1));
            actions.Step(new ActionFrame { Interact = true }, 0.016, null);
            Assert.That(actions.LastAction, Is.Not.Null, "E asks the rules even with nothing aimed at");
        }
    }
}
