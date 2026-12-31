#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-372 and T-378, in the Godot runtime: the looks that need the engine's nodes (rigged worker, effects, kiosk screen).</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class LookRuntimeTests
    {
        private static async Task<(DesktopRig Rig, GameActions Actions)> Worker()
        {
            var actions = new GameActions(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease));
            var rig = AutoFree(DesktopRig.Attach(actions))!;
            await RuntimeWorld.Add(rig);
            return (rig, actions);
        }

        private static Color Colour(WorkerRig rig, string material) => RuntimeWorld.All<MeshInstance3D>(rig.Root)
            .Where(m => m.Mesh != null && !m.Name.ToString().Contains("Head"))
            .SelectMany(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount())
                .Where(i => m.Mesh.SurfaceGetMaterial(i)?.ResourceName == material)
                .Select(i => ((StandardMaterial3D)m.GetSurfaceOverrideMaterial(i)).AlbedoColor))
            .Last();

        [TestCase]
        public async Task TheWorkerWearsTheEquipmentAndHoldsTheTool()
        {
            var (rig, actions) = await Worker();
            var worker = rig.Worker;
            AssertThat(worker.Loaded).IsTrue();
            AssertThat(worker.Visor!.Visible).IsFalse();
            AssertThat(worker.Tool).IsNull();
            AssertThat(Colour(worker.Rig!, "LightBrown").ToHtml(false)).IsEqual("4a6fa5"); // blue sleeves
            foreach (var id in new[] { "face_shield", "gloves_class0", "lv_tester" })
            {
                actions.Game.Equipped.Add(id);
            }
            actions.Game.Held = "lv_tester";
            await RuntimeWorld.PhysicsFrames(20); // the hand has come up
            AssertThat(worker.Visor!.Visible).IsTrue();
            if (worker.Rig!.HandsSplit) // not headless: meshes cannot be read back
            {
                AssertThat(Colour(worker.Rig, "Skin").ToHtml(false)).IsEqual("c62828"); // the last Skin surface: the hands
            }
            // In the rig's frame: the shield in front of the face, the tool at the hip on the right, upright.
            Vector3 Local(Node3D n) => rig.ToLocal(n.GlobalPosition);
            // The middle of the shield itself: its node sits at the head's joint, which sways by millimetres around 0.
            var visor = rig.ToLocal(worker.Visor.GlobalTransform * worker.Visor.Mesh.GetAabb().GetCenter());
            AssertThat(visor.Y > 1.4f && visor.Y < 1.7f && visor.Z < -0.05f).OverrideFailureMessage($"visor {visor}").IsTrue();
            var tool = Local(worker.Tool!);
            AssertThat(tool.X > 0.1f && tool.Y > 0.5f && tool.Y < 1.2f).OverrideFailureMessage($"tool {tool}").IsTrue();
            AssertThat(tool.Z < -0.2f).OverrideFailureMessage($"tool {tool}: the forearm forwards").IsTrue();
            AssertThat((double)worker.Tool!.GlobalBasis.Y.Normalized().Dot(Vector3.Up)).IsGreater(0.8);
            AssertThat((double)worker.Tool.GlobalBasis.Scale.X).IsEqualApprox(1, 0.05); // metres on the scaled skeleton
        }

        [TestCase]
        public async Task TheAimStartsFromTheExactPoseNotTheDrawnOne()
        {
            var (rig, actions) = await Worker();
            await RuntimeWorld.PhysicsFrames(2);
            for (var i = 0; i < 5; i++)
            {
                actions.Mover.X += 0.06; // a runner's way in one physics frame
                rig._PhysicsProcess(1 / 60.0);
                rig._Process(1 / 60.0); // draws on the way there
                var feet = (actions.X, actions.Z);
                rig._PhysicsProcess(1 / 60.0);
                AssertThat((double)rig.AimedFrom.X).IsEqualApprox(feet.X, 0.001);
                AssertThat((double)rig.AimedFrom.Z).IsEqualApprox(feet.Z, 0.001);
            }
        }

        [TestCase]
        public async Task TheViewModelShowsInFirstPersonWithATool()
        {
            var (rig, actions) = await Worker();
            actions.View = ViewMode.First;
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.ViewModel.Visible).IsFalse(); // nothing in the hand
            actions.Game.Equipped.Add("lv_tester");
            actions.Game.Held = "lv_tester";
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.ViewModel.Visible).IsTrue();
            AssertThat(rig.Worker.Visible).IsFalse();
            actions.View = ViewMode.Third;
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.ViewModel.Visible).IsFalse();
        }

        /// <summary>T-393: after the first frames even the first change of the tool makes no mesh, no material and no node.</summary>
        [TestCase]
        public async Task AChangeOfTheToolMakesNothingNew()
        {
            var (rig, actions) = await Worker();
            var tools = new[] { "hv_detector", "lv_tester", "wooden_broom" };
            foreach (var id in tools)
            {
                actions.Game.Equipped.Add(id);
            }
            await RuntimeWorld.PhysicsFrames(30);
            AssertThat(rig.Camera.GetChildren().OfType<ToolWarmUp>().Any()).IsFalse(); // it has drawn everything and is gone
            async Task Round()
            {
                foreach (var id in tools)
                {
                    actions.Game.Held = id;
                    await RuntimeWorld.PhysicsFrames(1);
                    AssertThat(actions.Game.Held).IsEqual(id); // the rules do not wait
                    await RuntimeWorld.PhysicsFrames(20);
                    AssertThat(rig.Swap.Shown).IsEqual(id);
                    AssertThat(rig.Swap.Low).IsEqual(0.0);
                    AssertThat(ReferenceEquals(rig.Worker.Tool!.Mesh, ToolNodes.Tool(id).Mesh) && ReferenceEquals(rig.ViewModel.ToolShown, rig.Worker.Tool.Mesh)).IsTrue();
                    AssertThat(ReferenceEquals(rig.Worker.Tool.MaterialOverride, ToolNodes.Material)).IsTrue();
                }
            }
            double Count(Performance.Monitor what) => Performance.GetMonitor(what);
            var (resources, nodes) = (Count(Performance.Monitor.ObjectResourceCount), Count(Performance.Monitor.ObjectNodeCount));
            await Round();
            AssertThat(Count(Performance.Monitor.ObjectResourceCount)).IsLessEqual(resources);
            AssertThat(Count(Performance.Monitor.ObjectNodeCount)).IsLessEqual(nodes);
            // Nor do other clothes: every sleeve and glove was made before.
            foreach (var id in new[] { "arc_suit", "gloves_class0" })
            {
                actions.Game.Equipped.Add(id);
                await RuntimeWorld.PhysicsFrames(3);
            }
            AssertThat(Count(Performance.Monitor.ObjectResourceCount)).IsLessEqual(resources);
        }

        /// <summary>T-399: the materials of fire, arc and lamps are drawn before anything happens, and the warm-up goes away.</summary>
        [TestCase]
        public async Task TheWarmUpDrawsEveryMaterialAndLeaves()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var camera = main.World!.Rig.Camera;
            WarmUp? Now() => camera.GetChildren().OfType<WarmUp>().FirstOrDefault(w => !w.IsQueuedForDeletion());
            AssertThat(Now()).IsNotNull();
            AssertThat(Now()!.Count).IsGreater(20);
            for (var i = 0; i < 600 && Now() != null; i++)
            {
                foreach (var one in RuntimeWorld.All<GeometryInstance3D>(Now()!)) // T-456: sparks that turn to the camera ignore the scale, and once were a white ball
                {
                    var mesh = one is MultiMeshInstance3D many ? many.Multimesh.Mesh : ((MeshInstance3D)one).Mesh;
                    AssertThat((double)((QuadMesh)mesh).Size.X).IsLess(0.001);
                    AssertThat((double)one.Scale.X).IsLess(0.001);
                }
                await RuntimeWorld.PhysicsFrames(1);
            }
            AssertThat(Now()).IsNull();
        }

        private static void Strike(WorldRoot world)
        {
            var game = world.Run.Game;
            var (x, z) = (world.Actions.X, world.Actions.Z);
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = x - 0.1, Y = 2, Z = z - 1.1 }, new Vec3 { X = x + 0.1, Y = 2.2, Z = z - 0.9 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], x, z);
        }

        private static async Task<WorldRoot> Playing(Main main)
        {
            main.Ui.Flow!.Start();
            await RuntimeWorld.PhysicsFrames(5);
            return main.World!;
        }

        private static float HeadHeight(WorldRoot world)
        {
            var rig = world.Rig.Worker.Rig!;
            return (rig.InFrame(world) * rig.Skeleton.GetBoneGlobalPose(rig.Bone("Head"))).Origin.Y;
        }

        /// <summary>True if the tool's hand, which follows the final pose, is within 0.35 m of the face shield's holder.</summary>
        private static bool HandsAtTheFace(WorldRoot world)
        {
            var hand = (Node3D)world.Rig.Worker.FindChild("Hand", true, false);
            return hand.GlobalPosition.DistanceTo(world.Rig.Worker.Visor!.GetParent<Node3D>().GlobalPosition) < 0.35f;
        }

        /// <summary>Waits until <paramref name="seconds"/> into the electrocution (at most 10 s).</summary>
        private static async Task Until(WorldRoot world, double seconds)
        {
            for (var i = 0; i < 600 && world.Rig.Struck.Elapsed < seconds; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
            }
            await RuntimeWorld.PhysicsFrames(2);
        }

        [TestCase]
        public async Task TheElectrocutedWorkerFallsStaysDownAndStandsAgainAfterTheRespawn()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = await Playing(main);
            var game = world.Run.Game;
            AssertThat((double)HeadHeight(world)).IsGreater(1.4);
            Strike(world);
            var (arcs, brightest) = (0, 0f);
            for (var i = 0; i < 40; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
                arcs += world.Effects.Electrocution.Arc.Visible ? 1 : 0;
                brightest = Mathf.Max(brightest, world.Effects.Electrocution.Light.Visible ? world.Effects.Electrocution.Light.LightEnergy : 0);
            }
            AssertThat(arcs).IsGreater(5);
            AssertThat(brightest).IsGreater(0.3f);
            await Until(world, ElectrocutionLook.DownSeconds);
            AssertThat(world.Effects.Electrocution.Arc.Visible).IsFalse();
            AssertThat(world.Effects.Electrocution.Light.Visible).IsFalse();
            AssertThat(game.Dying).IsTrue();
            AssertThat((double)HeadHeight(world)).OverrideFailureMessage($"head at {HeadHeight(world)} m").IsLess(0.5);
            // The camera looks at the body from above: it is in the middle of the view.
            var camera = main.GetViewport().GetCamera3D();
            var (mx, mz) = world.Rig.Fall!.Middle;
            var middle = world.Rig.ToGlobal(new Vector3((float)mx, 0.2f, (float)mz));
            AssertThat((double)(middle - camera.GlobalPosition).Normalized().Dot(-camera.GlobalBasis.Z)).IsGreater(0.9);
            AssertThat((double)camera.GlobalPosition.Y).IsGreater(1);
            await Until(world, 2.9);
            AssertThat((double)HeadHeight(world)).IsLess(0.5); // still down shortly before the respawn
            for (var i = 0; i < 120 && game.Dying; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
            }
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(game.Dying).IsFalse();
            AssertThat((double)HeadHeight(world)).IsGreater(1.4);
            AssertThat((double)world.Rig.Worker.Body.Position.Length()).IsLess(0.01);
        }

        [TestCase]
        public async Task BurningClothesFlameWhileTheWorkerRollsAndGoOut()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = await Playing(main); // seed 42 of v2.0 has C11
            var (game, actions) = (world.Run.Game, world.Actions);
            var index = world.Stations.ToList().FindIndex(s => s?.Fire != null);
            var built = world.Stations[index]!;
            // At rest the visible flames fill the box of the heat rule.
            main.Ui.Settings.ReduceFlash = true;
            await RuntimeWorld.PhysicsFrames(5);
            var box = game.Stations[index]!.Fire!.Box;
            // A flame is a card that turns towards the camera: it reaches as far to every side as it is wide.
            var seen = RuntimeWorld.All<MeshInstance3D>(built.Fire!.Flames).Select(m =>
            {
                var card = m.GetAabb() with { Size = m.GetAabb().Size with { Z = m.GetAabb().Size.X } };
                return m.GlobalTransform * (card with { Position = card.Position with { Z = card.Position.X } });
            }).Aggregate((a, b) => a.Merge(b));
            AssertThat((seen.Position - new Vector3((float)box.Min.X, (float)box.Min.Y, (float)box.Min.Z)).Length()).IsLess(0.03f);
            AssertThat((seen.End - new Vector3((float)box.Max.X, (float)box.Max.Y, (float)box.Max.Z)).Length()).IsLess(0.03f);

            var from = built.Root.ToGlobal(new Vector3(0, 0, 0.72f)); // about 5 cm from the flames
            (actions.Mover.X, actions.Mover.Z) = (from.X, from.Z);
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(game.Burning && game.Dying).IsTrue();
            await Until(world, 0.5);
            var burn = world.Effects.Burn;
            AssertThat(burn.Flames.Visible && burn.Light.Visible).IsTrue();
            foreach (var p in burn.Points) // on the body, not beside it
            {
                var line = world.Rig.ToLocal(p);
                AssertThat(new Vector2(line.X, line.Z).Length() < 1.2f && p.Y > -0.05f && p.Y < 1.5f).OverrideFailureMessage($"flame at {line}").IsTrue();
            }
            AssertThat(world.Effects.Electrocution.Arc.Visible || world.Effects.Electrocution.Light.Visible).IsFalse();
            AssertThat(main.Ui.Flash.Last.Flash).IsEqual(0.0);
            AssertThat(main.Ui.Flash.Edge).IsGreater(0.2);
            var (low, high, turned, covered) = (9f, -9f, false, false);
            await Until(world, BurnLook.GroundAt);
            var left = 3000; // physics frames, far more than he needs
            while (world.Rig.Struck.Elapsed is >= 0 and < BurnLook.RolledAt)
            {
                AssertThat(--left).OverrideFailureMessage($"he does not roll on: {world.Rig.Struck.Elapsed} s").IsGreater(0);
                await RuntimeWorld.PhysicsFrames(1);
                (low, high) = (Mathf.Min(low, HeadHeight(world)), Mathf.Max(high, HeadHeight(world)));
                covered |= HandsAtTheFace(world);
                turned |= world.Rig.Worker.Body.GlobalBasis.Y.Y < -0.8f;
            }
            AssertThat(turned).IsTrue(); // all the way around
            AssertThat(covered).IsTrue();
            AssertThat(low > -0.05f && high < 0.6f).OverrideFailureMessage($"head {low} to {high} m").IsTrue();
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(burn.Flames.Visible || burn.Light.Visible).IsFalse(); // out
            for (var i = 0; i < 180 && game.Dying; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
            }
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(game.Dying).IsFalse();
            AssertThat((double)HeadHeight(world)).IsGreater(1.4);
            AssertThat(world.Rig.Worker.Body.Basis.IsEqualApprox(Basis.Identity)).IsTrue();
        }

        [TestCase]
        public async Task FromALadderTheWorkerEndsOnTheGround()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = await Playing(main);
            world.Run.Game.Elevation = 1.5;
            Strike(world);
            await Until(world, ElectrocutionLook.DownSeconds);
            AssertThat((double)world.Rig.GlobalPosition.Y).IsEqualApprox(1.5, 1e-3); // the rules' height is unchanged
            AssertThat((double)HeadHeight(world)).OverrideFailureMessage($"head at {HeadHeight(world)} m").IsLess(0.5);
        }

        [TestCase]
        public async Task AfterTheLastLifeTheWorkerStaysDownAndARestartStandsUp()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = await Playing(main);
            world.Run.Game.Lives = 1;
            Strike(world);
            AssertThat(world.Run.Game.GameOver).IsTrue();
            await RuntimeWorld.PhysicsFrames(270); // past the sequence: the report is open
            AssertThat((double)HeadHeight(world)).OverrideFailureMessage($"head at {HeadHeight(world)} m").IsLess(0.5);
            main.StartRun(42);
            world = await Playing(main);
            Strike(world);
            await Until(world, 1);
            main.StartRun(42); // in the middle of the fall
            world = await Playing(main);
            AssertThat(world.Rig.Struck.Elapsed).IsLess(0.0);
            AssertThat((double)HeadHeight(world)).IsGreater(1.4);
        }

        [TestCase]
        public async Task AnOutageDarkensTheSectionOnce()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = main.World!;
            var sun = RuntimeWorld.All<DirectionalLight3D>(world).First();
            var before = sun.LightEnergy;
            world.Effects.Outage.Start(world);
            await RuntimeWorld.PhysicsFrames(90);
            AssertThat((double)sun.LightEnergy).IsEqualApprox(before * OutageDim.Left, 0.01 + before * 0.01);
        }

        [TestCase]
        public async Task TheKioskScreenIsDrawnOnlyWhenItChangesAndTheLampBlinksInTheEmergency()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var kiosk = main.World!.Effects.Kiosk!;
            await RuntimeWorld.PhysicsFrames(30);
            AssertThat(kiosk.Drawn).IsEqual(1); // the start screen holds the clocks
            AssertThat(kiosk.LampLit).IsFalse();
            AssertThat(((StandardMaterial3D)kiosk.LampOn).EmissionTexture != null && Materials.IsPainted(kiosk.LampOff)).IsTrue(); // only the lens lights up
            var game = main.World!.Run.Game;
            game.CaseIndex = game.EmergencyIndex - 1;
            game.NextCase();
            AssertThat(kiosk.Alarm).IsTrue();
            var (lit, dark, changes, last) = (0, 0, 0, kiosk.LampLit);
            for (var i = 0; i < 120; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
                (lit, dark) = kiosk.LampLit ? (lit + 1, dark) : (lit, dark + 1);
                changes += kiosk.LampLit != last ? 1 : 0;
                last = kiosk.LampLit;
            }
            AssertThat(lit > 10 && dark > 10).IsTrue();
            AssertThat(changes).IsLessEqual(5); // 2 s at one blink a second
            AssertThat(kiosk.Drawn).IsGreater(1);
            main.Ui.Settings.ReduceFlash = true;
            await RuntimeWorld.PhysicsFrames(5);
            for (var i = 0; i < 60; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
                AssertThat(kiosk.LampLit).IsTrue(); // steady
            }
        }

        /// <summary>T-428: the lamp stands still while the red flash of a violation shows, or both together flash too often.</summary>
        [TestCase]
        public async Task TheAlarmLampWaitsForTheViolationFlash()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = await Playing(main);
            var (game, mover, kiosk) = (world.Run.Game, world.Actions.Mover, world.Effects.Kiosk!);
            game.CaseIndex = game.EmergencyIndex - 1;
            game.NextCase();
            AssertThat(kiosk.Alarm).IsTrue();
            AssertThat(await RuntimeWorld.Until(() => kiosk.LampLit)).IsTrue();
            var lastLit = 0UL; // it went dark after this
            AssertThat(await RuntimeWorld.Until(() =>
            {
                lastLit = kiosk.LampLit ? Time.GetTicksMsec() : lastLit;
                return !kiosk.LampLit;
            })).IsTrue(); // the worst moment: it just went dark
            (mover.X, mover.Z) = (0, -0.9); // behind the central transformer without PPE, outside its live working zone
            AssertThat(await RuntimeWorld.Until(() => main.Ui.Flash.Violation > 0)).IsTrue();
            AssertThat((Time.GetTicksMsec() - lastLit) / 1000.0).IsGreaterEqual(AlarmBlink.SettleSeconds - 0.002); // the flash waited; whole milliseconds
            var lit = kiosk.LampLit;
            var seen = 0;
            while (main.Ui.Flash.Violation > 0)
            {
                AssertThat(seen).OverrideFailureMessage("the flash does not end").IsLess(2000);
                AssertThat(kiosk.LampLit).IsEqual(lit);
                seen++;
                await RuntimeWorld.Frames(1);
            }
            AssertThat(seen).IsGreater(3);
            AssertThat(await RuntimeWorld.Until(() => kiosk.LampLit != lit)).IsTrue(); // and goes on
        }
    }
}
