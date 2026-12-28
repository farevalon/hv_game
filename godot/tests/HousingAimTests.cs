#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-369 review: housings and other visible solids answer the aim as in main.js (the station, no target), so X works
    /// near a hidden target, E only inspects them, and they shield the live parts behind them. The aim ray is computed
    /// here on the plan's boxes with the rig's camera maths; <c>CueRuntimeTests</c> repeats it with Godot's physics.
    /// </summary>
    public class HousingAimTests
    {
        private static readonly Pool Pool = PoolLoader.LoadFile(RepoData.CasesJson);

        /// <summary>The run of one case at the first slot, with the feet at (x, z).</summary>
        private static RunPlan At(string id, double x, double z)
        {
            var run = RunPlan.For(Pool, new[] { Pool.Cases.Single(c => c.Id == id) }, null, 1);
            run.Game.Update(0.02, x, z);
            return run;
        }

        private static Hit Housing(RulesGame game, int station = 0) => Aiming.Describe(game, new Hit(station, null, "part"))!;

        private static void GoTo(RulesGame game, string target)
        {
            while (Aiming.TargetOf(game.Step) != target)
            {
                game.StepIndex++;
            }
        }

        [Test]
        public void TheExtinguisherWorksOnC11sHousingNearTheFire()
        {
            var game = At("C11", -5.2, 4.2).Game;
            GoTo(game, "fire_base");
            var use = (UseStep)game.Step!;
            game.Equipped.Add(use.Tool);
            game.Held = use.Tool;
            Assert.That(game.UseAction(null, -5.2, 4.2).Kind, Is.EqualTo("idle"), "aiming at nothing");
            var housing = Aimed(At("C11", -5.2, 4.2), -5.2, 4.2, 1.57, -0.3);
            Assert.That((housing?.Station, housing?.Target, housing?.Live), Is.EqualTo(((int?)0, (string?)null, (int?)null)));
            var hit = Aiming.Describe(game, housing)!;
            Assert.That(game.UseAction(hit, -5.2, 4.2).Kind, Is.EqualTo("use"));
            Assert.That(AimModel.Of(game, false, hit, false, -5.2, 4.2).Prompt, Does.StartWith("X: "), "the prompt says so");
            var before = game.StepIndex;
            game.UseHeldTool(hit, -5.2, 4.2);
            Assert.That(game.StepIndex, Is.EqualTo(before + 1), "the step is done");
        }

        [Test]
        public void C01sHousingSeenByTheCameraShieldsTheLivePartOnThePivotsRay()
        {
            const double x = -6.7, z = 3.0, yaw = 2.57, pitch = -0.8;
            var run = At("C01", x, z);
            GoTo(run.Game, run.Game.Cases[0].Steps.Select(Aiming.TargetOf).First(t => t != null)!);
            var (camera, pivot) = Rays(run, x, z, yaw, pitch);
            Assert.That(camera is { Station: 0, Target: null, Live: null }, Is.True, "the camera sees the housing");
            Assert.That(pivot?.Live, Is.Not.Null, "the pivot's ray meets a live part");
            Assert.That(run.Game.ActionFor(pivot, x, z).Kind, Is.EqualTo("touch"), "E on it would be fatal");
            Assert.That(Aiming.PivotWins(run.Game, camera, pivot), Is.False);

            var lives = run.Game.Lives;
            var hit = Aiming.Describe(run.Game, Aimed(run, x, z, yaw, pitch))!;
            var actions = new GameActions(run) { Mover = { X = x, Z = z } };
            actions.Step(new ActionFrame { Interact = true }, 0.02, hit);
            Assert.That(actions.LastAction!.Kind, Is.EqualTo("inspect"));
            Assert.That((run.Game.Lives, run.Game.Dying), Is.EqualTo((lives, false)));
        }

        [TestCase("C02")]
        [TestCase("C07")]
        [TestCase("C11")]
        public void EOnAHousingOutOfTheTargetsReachOnlyInspects(string id)
        {
            var run = RunPlan.For(Pool, new[] { Pool.Cases.Single(c => c.Id == id) }, null, 1);
            var game = run.Game;
            var at = game.Stations[0].Approach;
            game.Update(0.02, at.X, at.Z);
            while (game.Step is not InteractStep { ClimbToM: null } step || step.MaxM > 1.2)
            {
                game.StepIndex++;
            }
            string? said = null;
            game.On("say", e => said = e.Args[0] as string);
            var action = game.InteractWith(Housing(game), at.X, at.Z);
            Assert.That(action.Kind, Is.EqualTo("inspect"));
            Assert.That(game.Results[0].Events, Is.Empty, "no penalty");
            Assert.That(said, Does.EndWith(": " + game.Cases[0].Briefing));
            Assert.That(action.Prompt, Is.EqualTo($"E: inspect the {Aiming.EquipmentName(Pool, game.Cases[0])}"));
        }

        [Test]
        public void EveryStationHasSolidsWithAReadableName()
        {
            foreach (var kase in Pool.Cases.Cast<Case>().Concat(Pool.Emergencies))
            {
                var plan = StationPlan.For(kase, kase is Emergency ? Pool.Layout.EmergencySlot : Pool.Layout.Slots[0]);
                Assert.That(plan.Parts.Any(p => p.ColliderLayer == PhysicsLayers.Solid)
                    || plan.Parts.Any(p => p.Blocks || p.Kind == StationPartKind.Solid), Is.True, kase.Id);
                var name = Aiming.EquipmentName(Pool, kase);
                var expected = kase is Emergency ? "control kiosk" : Pool.Voltages[kase.Voltage].Label + " ";
                Assert.That(name, Does.StartWith(expected).And.Not.Contain("_"), kase.Id);
            }
        }

        [Test]
        public void TheEquipmentNamesAreThoseOfTheBrowserGame()
        {
            var js = File.ReadAllText(Path.Combine(RepoData.Root, "web", "js", "main.js"));
            var table = js[js.IndexOf("const EQUIPMENT = {", StringComparison.Ordinal)..];
            foreach (var kase in Pool.Cases)
            {
                var name = Aiming.EquipmentName(Pool, kase)[(Pool.Voltages[kase.Voltage].Label.Length + 1)..];
                Assert.That(table[..table.IndexOf('}')], Does.Contain($"{kase.Station}: \"{name}\""), kase.Id);
            }
            var run = At("C01", 0, 8.5);
            foreach (var label in new[] { SitePlan.FenceLabel, SitePlan.MastLabel })
            {
                Assert.That(js, Does.Contain($"label: \"{label}\", info: \"{Aiming.Describe(run.Game, new Hit(null, null, label))!.Info}\""));
            }
            Assert.That(js, Does.Contain($"label: \"{SitePlan.TankLabel}\""));
        }

        [Test]
        public void TheSitesSolidsHaveAHitWithoutAStationAndTheGroundHasNone()
        {
            var run = At("C01", 0, 8.5);
            foreach (var part in run.Site.Parts)
            {
                Assert.That(part.AimLabel != null, Is.EqualTo(part.Solid), part.Name);
                if (part.AimLabel != null)
                {
                    var hit = Aiming.Describe(run.Game, new Hit(null, null, part.AimLabel))!;
                    Assert.That((hit.Station, hit.Target, hit.Live), Is.EqualTo(((int?)null, (string?)null, (int?)null)));
                    Assert.That(hit.Info, Is.Not.Empty, part.Name);
                    Assert.That(run.Game.ActionFor(hit, 0, 8.5).Kind, Is.EqualTo("inspect"));
                }
            }
        }

        [Test]
        public void TheTankTellsItsAlarmDuringTheOverheatEmergency()
        {
            var overheat = Pool.Emergencies.First(e => e.Effect == "overheat");
            var game = RunPlan.For(Pool, new[] { Pool.Cases[0] }, overheat, 1).Game;
            var tank = new Hit(null, null, SitePlan.TankLabel);
            Assert.That(Aiming.Describe(game, tank)!.Info, Does.StartWith("oil-immersed, energised. The bushings on the cover are live at 24 kV"));
            game.CaseIndex = game.EmergencyIndex;
            Assert.That(Aiming.Describe(game, tank)!.Info, Does.StartWith("ALARM: top-oil temperature"));
        }

        [Test]
        public void ScriptedRunsKeepThePlayersOptionsOut()
        {
            foreach (var args in new[] { new[] { "--seed=1", "--playthrough" }, new[] { "--playthrough=x" }, new[] { "--benchmark" }, new[] { "--screenshot=a.png" } })
            {
                Assert.That(ScriptedRun.Is(args), Is.True);
                Assert.That(ScriptedRun.Store(args, () => throw new AssertionException("the player's file")), Is.TypeOf<MemorySettingsStore>());
            }
            var player = new MemorySettingsStore();
            foreach (var args in new[] { Array.Empty<string>(), new[] { "--seed=1", "--release=" }, new[] { "--smoke" } })
            {
                Assert.That(ScriptedRun.Is(args), Is.False);
                Assert.That(ScriptedRun.Store(args, () => player), Is.SameAs(player));
            }
        }

        // ---- the rig's third-person aim on the plan's boxes ----

        private static Hit? Aimed(RunPlan run, double x, double z, double yaw, double pitch)
        {
            var (camera, pivot) = Rays(run, x, z, yaw, pitch);
            return Aiming.PivotWins(run.Game, camera, pivot) ? pivot : camera;
        }

        private static (Hit? Camera, Hit? Pivot) Rays(RunPlan run, double x, double z, double yaw, double pitch)
        {
            var things = Things(run.RouteStations[0]!).ToList();
            (double X, double Y, double Z) Turned((double X, double Y, double Z) v) => // the rig's yaw about y
                (v.X * Math.Cos(yaw) + v.Z * Math.Sin(yaw), v.Y, -v.X * Math.Sin(yaw) + v.Z * Math.Cos(yaw));
            static (double, double, double) Along((double X, double Y, double Z) p, (double X, double Y, double Z) d, double k) =>
                (p.X + d.X * k, p.Y + d.Y * k, p.Z + d.Z * k);
            var pivot = (x, ThirdPersonCamera.PivotHeight, z);
            var back = Turned(ThirdPersonCamera.Direction(pitch));
            double? pull = null;
            foreach (var box in run.RouteStations[0]!.Obstacles())
            {
                if (Enter(box, pivot, back) is { } t && t <= ThirdPersonCamera.MaxDistance && t < (pull ?? double.MaxValue))
                {
                    pull = t;
                }
            }
            var distance = ThirdPersonCamera.Distance(pitch, pull);
            var camera = Along(pivot, back, distance);
            var forward = Turned(ThirdPersonCamera.PivotToRig(pitch, (0, 0, -1)));
            Hit? First((double, double, double) from)
            {
                var hits = things.Select(o => (o.Hit, T: Enter(o.Box, from, forward))).Where(o => o.T != null).OrderBy(o => o.T).ToList();
                if (hits.Count == 0)
                {
                    return null;
                }
                var (px, _, pz) = Along(from, forward, hits[0].T!.Value);
                return Aiming.InReach(run.Game, hits[0].Hit, px, pz, x, z) ? hits[0].Hit : null;
            }
            return (First(Along(camera, forward, ThirdPersonCamera.AimSkip(ViewMode.Third, distance))), First(pivot));
        }

        /// <summary>What the station builder gives the aim ray: visible solids, live parts, targets.</summary>
        private static IEnumerable<(Hit Hit, Box Box)> Things(StationPlan plan)
        {
            var live = 0;
            foreach (var part in plan.Parts)
            {
                if (part.ColliderLayer == PhysicsLayers.Solid)
                {
                    yield return (new Hit(0, null, part.Name), plan.WorldBox(part));
                }
                else if (part.Kind == StationPartKind.Live)
                {
                    yield return (new Hit(0, part.LiveTarget, part.Name) { Live = live++ }, plan.WorldBox(part));
                }
                else if (part.Kind == StationPartKind.Target && part.Rotation == (0, 0, 0))
                {
                    yield return (new Hit(0, part.Name, part.Name), plan.WorldBox(part));
                }
            }
            foreach (var t in plan.Targets.Where(t => t.Point3D))
            {
                var (x, y, z) = plan.ToWorld(t.Point.X, t.Point.Y, t.Point.Z);
                const double r = StationPlan.ProxyRadiusM;
                yield return (new Hit(0, t.Name, t.Name), new Box(new Vec3(x - r, y - r, z - r), new Vec3(x + r, y + r, z + r)));
            }
        }

        /// <summary>Where a ray enters a box (its parameter), or null; a ray starting inside does not hit it.</summary>
        private static double? Enter(Box box, (double X, double Y, double Z) p, (double X, double Y, double Z) d)
        {
            double near = double.MinValue, far = double.MaxValue;
            foreach (var (o, v, min, max) in new[] { (p.X, d.X, box.Min.X, box.Max.X), (p.Y, d.Y, box.Min.Y, box.Max.Y), (p.Z, d.Z, box.Min.Z, box.Max.Z) })
            {
                if (Math.Abs(v) < 1e-12)
                {
                    if (o < min || o > max)
                    {
                        return null;
                    }
                    continue;
                }
                var (a, b) = ((min - o) / v, (max - o) / v);
                near = Math.Max(near, Math.Min(a, b));
                far = Math.Min(far, Math.Max(a, b));
            }
            return near >= 0 && near <= far ? near : null;
        }
    }
}
