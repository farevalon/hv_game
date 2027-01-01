#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-369: what the player aims at and what the view says about it, as main.js's <c>findAimed</c> and prompt: the
    /// 2.5 m reach, the current step's target first, the rules' own texts, and the cues in the scene.
    /// </summary>
    public class AimingTests
    {
        /// <summary>Seed 42 in release v2.0: C06, C01, E04, C11, C05, C07.</summary>
        private static RunPlan Run() => RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");

        private static (RulesGame Game, double X, double Z) AtFirstStation(RunPlan run)
        {
            var at = run.Game.Stations[0].Approach;
            run.Game.Update(0.02, at.X, at.Z);
            return (run.Game, at.X, at.Z);
        }

        /// <summary>Moves the current case to its first interact or use step, past questions and equipment.</summary>
        private static string FirstTarget(RulesGame game)
        {
            while (Aiming.TargetOf(game.Step) == null)
            {
                game.StepIndex++;
            }
            return Aiming.TargetOf(game.Step)!;
        }

        [Test]
        public void ReachIsV1sLimitAndLongerOnlyForTheCurrentStepsTarget()
        {
            Assert.That(Aiming.ReachM, Is.EqualTo(2.5));
            var (game, _, _) = AtFirstStation(Run());
            var target = FirstTarget(game);
            var step = new Hit(0, target, target);
            var max = game.Step is InteractStep i ? i.MaxM : ((UseStep)game.Step!).MaxM;
            Assert.That(Aiming.ReachFor(game, step), Is.EqualTo(Math.Max(2.5, max + 0.3)));
            Assert.That(Aiming.ReachFor(game, new Hit(1, target, target)), Is.EqualTo(2.5), "another station's part");
            var other = new Hit(1, null, "busbar") { Live = 0 };
            Assert.That(Aiming.InReach(game, other, 2.4, 0, 0, 0), Is.True);
            Assert.That(Aiming.InReach(game, other, 2.0, 2.0, 0, 0), Is.False, "2.83 m on the floor");
        }

        [Test]
        public void AStepThatWorksFromFartherReachesFarther()
        {
            // C12's scan works to 6.5 m: its joint may be aimed at from 6.8 m, everything else from 2.5 m only.
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var kase = pool.Cases.Single(c => c.Id == "C12");
            var game = RunPlan.For(pool, new[] { kase }, null, 1).Game;
            while (game.Step is not UseStep { MaxM: > 6 })
            {
                game.StepIndex++;
            }
            var use = (UseStep)game.Step;
            var joint = new Hit(0, use.Target, "joint");
            Assert.That(Aiming.InReach(game, joint, use.MaxM + 0.29, 0, 0, 0), Is.True);
            Assert.That(Aiming.InReach(game, joint, use.MaxM + 0.31, 0, 0, 0), Is.False);
            Assert.That(Aiming.InReach(game, new Hit(0, "other", "other"), 2.6, 0, 0, 0), Is.False);
        }

        [Test]
        public void TheCurrentStepsTargetWinsThenTheCamerasHitThenThePivots()
        {
            var (game, _, _) = AtFirstStation(Run());
            var target = FirstTarget(game);
            var step = new Hit(0, target, target);
            var a = new Hit(0, null, "a") { Live = 0 };
            var b = new Hit(0, null, "b") { Live = 0 };
            Assert.That(Aiming.IsStepTarget(game, step), Is.True);
            Assert.That(Aiming.PivotWins(game, step, a), Is.False);
            Assert.That(Aiming.PivotWins(game, a, step), Is.True);
            Assert.That(Aiming.PivotWins(game, a, b), Is.False);
            Assert.That(Aiming.PivotWins(game, null, b), Is.True);
            Assert.That(Aiming.PivotWins(game, a, null), Is.False);
            Assert.That(Aiming.PivotWins(game, null, null), Is.False);
        }

        [Test]
        public void EveryHitOfTheRunHasALabelAndAnInfo()
        {
            var game = Run().Game;
            for (var s = 0; s < game.Stations.Count; s++)
            {
                foreach (var name in game.Stations[s].Targets.Keys)
                {
                    var hit = Aiming.Describe(game, new Hit(s, name, "x"))!;
                    Assert.That((hit.Station, hit.Target, hit.Label), Is.EqualTo(((int?)s, name, name.Replace('_', ' '))));
                    Assert.That(hit.Info, Does.StartWith($"part of the station \"{game.Cases[s].Title}\"."));
                }
                for (var i = 0; i < game.Stations[s].Live.Count; i++)
                {
                    var hit = Aiming.Describe(game, new Hit(s, null, "x") { Live = i })!;
                    var level = game.Pool.Voltages[game.Stations[s].Live[i].Voltage];
                    Assert.That((hit.Station, hit.Live), Is.EqualTo(((int?)s, (int?)i)));
                    Assert.That(hit.Label, Does.Contain(level.Label));
                    Assert.That(hit.Info, Does.StartWith($"live at {level.Label}. Vicinity zone "));
                }
            }
            var background = Aiming.Describe(game, new Hit(null, null, "x") { Live = 0 })!;
            Assert.That(background.Info, Does.Contain("live working zone 0.22 m"));
            var screen = Aiming.Describe(game, new Hit(2, null, "x"), screen: true)!;
            Assert.That((screen.Station, screen.Label), Is.EqualTo(((int?)null, "SCADA screen")));
            Assert.That(Aiming.Describe(game, null), Is.Null);
        }

        [Test]
        public void EOnAnotherStationsPartOpensTheCurrentQuestionOrTellsWhatItIs()
        {
            var run = Run();
            var (game, x, z) = AtFirstStation(run);
            var other = Aiming.Describe(game, new Hit(4, game.Stations[4].Targets.Keys.First(), "x"));
            while (game.Step is not ChooseStep)
            {
                game.StepIndex++;
            }
            Assert.That(AimModel.Of(game, false, other, false, x, z).Prompt, Is.EqualTo($"E: decide — {game.Step.Text}"));
            var asked = 0;
            game.On("question", _ => asked++);
            new GameActions(run) { Mover = { X = x, Z = z } }.Step(new ActionFrame { Interact = true }, 0.02, other);
            Assert.That(asked, Is.EqualTo(1));

            var away = Run();
            string? said = null;
            away.Game.On("say", e => said = e.Args[0] as string);
            new GameActions(away).Step(new ActionFrame { Interact = true }, 0.02, other); // at the start, at no station
            Assert.That(said, Does.Contain($": {other!.Info} This is station ").And.EndWith($"is the current one: {game.Kase!.Title}. Go there first."));
        }

        [Test]
        public void ThePromptIsTheRulesTextAndHiddenBehindDialogsAndAfterwards()
        {
            var (game, x, z) = AtFirstStation(Run());
            var target = FirstTarget(game);
            var hit = Aiming.Describe(game, new Hit(0, target, target));
            var model = AimModel.Of(game, false, hit, false, x, z);
            Assert.That(model.Shown && model.Active, Is.True);
            Assert.That(new[] { game.ActionFor(hit, x, z).Prompt, game.UseAction(hit, x, z).Prompt }, Does.Contain(model.Prompt));
            Assert.That(model.Emphasised, Is.True, "the current step");
            Assert.That(AimModel.Of(game, true, hit, false, x, z), Is.SameAs(AimModel.Hidden), "a dialog or pause");
            var nothing = AimModel.Of(game, false, null, false, x, z);
            Assert.That((nothing.Shown, nothing.Prompt, nothing.Active), Is.EqualTo((true, "", false)), "the crosshair stays");
            var screen = AimModel.Of(game, false, null, true, x, z);
            Assert.That((screen.Prompt, screen.Emphasised), Is.EqualTo((AimModel.ScreenPrompt, true)));
            game.Electrocute(game.Background[0], game.Pool.Voltages["hv24"], x, z);
            Assert.That(AimModel.Of(game, false, hit, false, x, z).Shown, Is.False, "dying");
        }

        [Test]
        public void TheBeaconStandsAtTheNextStationAndTheConeAboveTheCurrentTarget()
        {
            var run = Run();
            var game = run.Game;
            var approach = game.Stations[0].Approach;
            Assert.That(RouteCues.Beacon(game, game.Start.X, game.Start.Z), Is.EqualTo((approach.X, 0.03, approach.Z)));
            Assert.That(RouteCues.Beacon(game, approach.X, approach.Z), Is.Null, "arrived");
            var target = game.Stations[0].Targets[FirstTarget(game)];
            var cone = RouteCues.Cone(game, approach.X, approach.Z, 0);
            Assert.That(cone, Is.EqualTo((target.X, target.Y + 0.45, target.Z)));
            Assert.That(RouteCues.Cone(game, game.Start.X, game.Start.Z, 0), Is.Null, "only at the station");
            game.CaseIndex = game.EmergencyIndex;
            var kiosk = game.Stations[game.EmergencyIndex].Approach;
            Assert.That(RouteCues.Beacon(game, 0, 0), Is.EqualTo((kiosk.X, 0.03, kiosk.Z)), "the emergency's blue beacon");
        }

        [Test]
        public void TheGuideMarkersFloatAboveTheirStations()
        {
            var run = Run();
            var spots = RouteCues.GuideSpots(run);
            Assert.That(spots, Has.Count.EqualTo(run.Game.Cases.Count));
            for (var i = 0; i < spots.Count; i++)
            {
                var (x, y, z) = spots[i];
                var plan = run.RouteStations[i]!;
                Assert.That(y, Is.GreaterThanOrEqualTo(RouteCues.GuideMinHeightM), plan.Case.Id);
                Assert.That(y, Is.GreaterThanOrEqualTo(plan.Obstacles().Max(b => b.Max.Y) + RouteCues.GuideLiftM - 1e-9), plan.Case.Id);
                Assert.That(Math.Sqrt(Math.Pow(x - plan.Slot.X, 2) + Math.Pow(z - plan.Slot.Z, 2)), Is.LessThan(1.5), plan.Case.Id);
            }
        }

        [Test]
        public void AGuideMarkerIsGoneAtItsStationAndGuidesFromAfar()
        {
            Assert.That(RouteCues.GuideShare(true, 5, 3), Is.EqualTo(0), "arrived");
            Assert.That(RouteCues.GuideShare(true, 5.2, 1), Is.GreaterThan(0), "still there before the player arrives, also from behind the station");
            Assert.That(RouteCues.GuideShare(true, 7, 7), Is.EqualTo(1));
            Assert.That(RouteCues.GuideShare(false, 12, 4.9), Is.EqualTo(0), "the eye is near another station");
            Assert.That(RouteCues.GuideShare(false, 12, 12), Is.EqualTo(1));
            for (var d = 0.0; d < 9; d += 0.1)
            {
                Assert.That(RouteCues.GuideShare(true, d + 0.1, 9), Is.InRange(RouteCues.GuideShare(true, d, 9), RouteCues.GuideShare(true, d, 9) + 0.1), "no jump");
            }
            var run = Run();
            var spots = RouteCues.GuideSpots(run);
            var game = run.Game;
            for (var i = 0; i < spots.Count; i++)
            {
                var a = game.Stations[i]!.Approach;
                Assert.That(RouteCues.GuideShare(true, 0, 0), Is.EqualTo(0));
                Assert.That(RouteCues.GuideShare(true, Math.Sqrt(Math.Pow(a.X - game.Start.X, 2) + Math.Pow(a.Z - game.Start.Z, 2)), 9),
                    i == game.EmergencyIndex ? Is.InRange(0, 1) : Is.EqualTo(1), $"station {i} from the gate");
            }
        }

        [Test]
        public void AnotherMarkerOverTheStationIsFaint()
        {
            var (eye, station) = ((0.0, 1.6, 0.0), (0.0, 4.7, -4.0)); // a station 4 m high, 4 m ahead
            Assert.That(RouteCues.GuideBeside(eye, (0.5, 4, -12), station), Is.EqualTo(RouteCues.GuideCovering), "behind it");
            Assert.That(RouteCues.GuideBeside(eye, (12, 4, -4), station), Is.EqualTo(1), "to the side");
            Assert.That(RouteCues.GuideBeside(eye, (0, 4, 12), station), Is.EqualTo(1), "behind the player");
            Assert.That(RouteCues.GuideBeside(eye, (0, 4.5, -5), (0, 2.7, -4)), Is.EqualTo(1), "above a low one");
        }

        /// <summary>T-532: in a headset at the ladders of C02 and C09 the bars were centimetres in front of the eyes.</summary>
        [Test]
        public void InAHeadsetTheOutlineOfANearTargetIsThin()
        {
            double At(double z) => BoxEdges.Thickness((0, 0, 0), (1, BoxEdges.EdgeM, BoxEdges.EdgeM), (0.2, 0, z));
            Assert.That(At(3), Is.EqualTo(BoxEdges.EdgeM), "as on the desktop");
            foreach (var z in new[] { 0.3, 0.6, 1.2 })
            {
                Assert.That(Math.Atan(At(z) / z) * 180 / Math.PI, Is.LessThanOrEqualTo(BoxEdges.MostDeg).And.GreaterThan(0.45), $"{z} m");
            }
            Assert.That(At(0), Is.EqualTo(BoxEdges.ThinnestM));
        }

        [Test]
        public void TheOutlineHasTwelveBarsOnTheEdges()
        {
            var bars = BoxEdges.Of(1, 2, 3, 0.1);
            Assert.That(bars.Distinct().Count(), Is.EqualTo(12));
            foreach (var (c, s) in bars)
            {
                Assert.That(Math.Abs(c.X) + s.X / 2, Is.EqualTo(0.55).Within(1e-9));
                Assert.That(Math.Abs(c.Y) + s.Y / 2, Is.EqualTo(1.05).Within(1e-9));
                Assert.That(Math.Abs(c.Z) + s.Z / 2, Is.EqualTo(1.55).Within(1e-9));
            }
        }
    }
}
