#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Audio;
using HvGame.Player;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-459: the sounds of the weather and the worker's steps in the running game; levels and loops are tested without Godot.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class WeatherSoundRuntimeTests
    {
        private static async Task<Main> In(string weather)
        {
            var main = await RuntimeWorld.LoadMain(new UserSettings(new MemorySettingsStore()) { WeatherAsked = weather });
            await RuntimeWorld.Frames(5);
            AssertThat(main.Ui.Audio.WeatherLevels.Any()).IsFalse(); // before Start
            main.Ui.Flow!.Start();
            return main;
        }

        [TestCase]
        public async Task RainPausesAndTheStepsAreWet()
        {
            var main = AutoFree(await In("heavy_rain"))!;
            var audio = main.Ui.Audio;
            AssertThat(await RuntimeWorld.Until(() => audio.WeatherLevels.Any(l => l.Name == "Weather " + WeatherSounds.Rain && l.Volume > 0.05))).IsTrue();
            AssertThat(audio.Stepped.Count).IsEqual(0); // nobody has walked
            Input.ActionPress(InputBindings.Forward);
            await RuntimeWorld.PhysicsFrames(120); // two seconds: about five steps
            Input.ActionRelease(InputBindings.Forward);
            await RuntimeWorld.PhysicsFrames(30);
            AssertThat(audio.Stepped.Count).IsBetween(2, 8);
            AssertThat(string.Join(",", audio.Stepped.Distinct())).IsEqual(StepSounds.Wet);
            var steps = audio.Stepped.Count;
            await RuntimeWorld.PhysicsFrames(60);
            AssertThat(audio.Stepped.Count).IsEqual(steps); // standing

            main.Ui.Command(UiKey.Pause);
            AssertThat(await RuntimeWorld.Until(() => !audio.WeatherLevels.Any())).IsTrue();
            main.Ui.Command(UiKey.Pause);
            AssertThat(await RuntimeWorld.Until(() => audio.WeatherLevels.Any())).IsTrue();
        }

        [TestCase]
        public async Task TheAshFallIsSilentInAPauseToo()
        {
            var main = AutoFree(await In(WeatherLook.AshId))!;
            var audio = main.Ui.Audio;
            AssertThat(await RuntimeWorld.Until(() => audio.WeatherLevels.Any())).IsTrue();
            main.Ui.Command(UiKey.Pause);
            AssertThat(await RuntimeWorld.Until(() => !audio.WeatherLevels.Any())).IsTrue();
        }

        [TestCase]
        public async Task ANormalDayHasOnlySteps()
        {
            var main = AutoFree(await In("normal"))!;
            Input.ActionPress(InputBindings.Forward);
            await RuntimeWorld.PhysicsFrames(90);
            Input.ActionRelease(InputBindings.Forward);
            AssertThat(main.Ui.Audio.Stepped.Count).IsGreater(0);
            AssertThat(main.Ui.Audio.WeatherLevels.Any()).IsFalse();
        }
    }
}
