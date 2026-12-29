#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-449: the active thunderstorm in the running game: sky, rain, ground, van and the jump of half an hour.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class StormRuntimeTests
    {
        private static async Task<Main> InTheStorm()
        {
            var settings = new UserSettings(new MemorySettingsStore()) { WeatherAsked = WeatherLook.StormId };
            var main = await RuntimeWorld.LoadMain(settings);
            main.Ui.Flow!.Start();
            AssertThat(await RuntimeWorld.Until(() => main.World!.Storm!.Painted)).IsTrue();
            return main;
        }

        [TestCase]
        public async Task TheStormComesAndPasses()
        {
            var main = AutoFree(await InTheStorm())!;
            var (world, storm) = (main.World!, main.World!.Storm!);
            var clouds = storm.Sky.GetNode<MeshInstance3D>("Clouds");
            await RuntimeWorld.Frames(2);
            AssertThat(clouds.Visible).IsFalse(); // far away: the painted sky alone
            AssertThat(storm.Rain.Visible).IsFalse();
            AssertThat(world.Heat.Veiled).IsFalse();
            AssertThat(string.Join(", ", world.Heat.Unmarked.Distinct())).IsEqual(""); // the van too
            var (sun, sky) = (world.Sun.LightEnergy, world.Environment.Sky);
            main.Ui.ShowStorm("near", 90);
            await RuntimeWorld.Frames(3);
            AssertThat(clouds.Visible).IsTrue();
            AssertThat(world.Sun.LightEnergy).IsLess(0.4f * sun);
            storm.Rain._Process(Precipitation.FadeS);
            AssertThat(storm.Rain.Visible).IsTrue();
            world.Heat._Process(5);
            AssertThat(world.Heat.Veiled).IsTrue(); // T-444: the camera sees only rain
            AssertThat(RuntimeWorld.All<CollisionObject3D>(storm.Sky).Count + RuntimeWorld.All<Light3D>(storm).Count).IsEqual(0);

            main.Ui.ShowStorm("sheltered", 4);
            await RuntimeWorld.Frames(2);
            AssertThat(world.Rig.Hidden).IsTrue();
            AssertThat(storm.Van.Lived).IsTrue();
            main.Ui.ShowStorm("passed", 6);
            await RuntimeWorld.Frames(3);
            AssertThat(world.Rig.Hidden).IsFalse();
            AssertThat(clouds.Visible).IsFalse();
            AssertThat(storm.Rain.Visible).IsFalse();
            world.Heat._Process(5);
            AssertThat(world.Heat.Veiled).IsFalse();
            AssertThat(world.Environment.Sky == sky).IsFalse();
            AssertThat(world.Look == WeatherLook.Storm("passed")).IsTrue();
            AssertThat(main.Ui.Flash.Black).IsEqual(0d);
        }

        [TestCase]
        public async Task TheVanStopsTheBodyAndIsAimedAtFromItsDoor()
        {
            var main = AutoFree(await InTheStorm())!;
            var (world, van) = (main.World!, main.World!.Run.Game.Shelter!);
            (world.Actions.Mover.X, world.Actions.Mover.Z) = (van.Approach.X, van.Approach.Z);
            world.Actions.Yaw = PlayerMotion.YawTowards(van.Approach.X, van.Approach.Z, van.Box.Min.X, van.Approach.Z);
            world.Actions.Pitch = -0.2;
            await RuntimeWorld.PhysicsFrames(4);
            AssertThat(world.Rig.AimedHit?.Target).IsEqual(HvGame.Rules.Game.ShelterTarget);
            Input.ActionPress(InputBindings.Forward);
            await RuntimeWorld.PhysicsFrames(90);
            Input.ActionRelease(InputBindings.Forward);
            AssertThat(world.Actions.X).IsGreater(van.Box.Max.X + 0.2);
        }

        [TestCase]
        public async Task OnlyARunWithAStormHasAVan()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!; // seed 42 draws haze
            AssertThat(main.World!.Storm == null).IsTrue();
            AssertThat(main.Ui.Storm == null).IsTrue();
        }
    }
}
