#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Ui;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-470: the worker's mood in the running game. When it shows is tested without Godot (MoodCalmTests, MoodBodyTests).</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class MoodRuntimeTests
    {
        private static async Task<Main> In(string weather, string mood)
        {
            var main = await RuntimeWorld.LoadMain(new UserSettings(new MemorySettingsStore()) { WeatherAsked = weather, Mood = mood });
            await RuntimeWorld.Frames(5);
            return main;
        }

        private static OptionButton List(Main main) => RuntimeWorld.All<OptionButton>(main.Ui.PanelOf(Dialog.Start)).Single(o => o.Name == "Mood");

        [TestCase]
        public async Task TheListChoosesTheMoodAndKeepsTheRun()
        {
            var main = AutoFree(await In("extreme_heat", "quiet"))!;
            var (world, list) = (main.World, List(main));
            AssertThat(list.Selected).IsEqual(1);
            list.EmitSignal(OptionButton.SignalName.ItemSelected, 3);
            await RuntimeWorld.Frames(2);
            AssertThat(main.Ui.Mood!.Body.Mood).IsEqual(WorkerMood.Grumpy);
            AssertThat(main.Ui.Settings.Mood).IsEqual("grumpy");
            AssertThat(ReferenceEquals(main.World, world)).IsTrue();
            AssertThat(RuntimeWorld.All<OptionButton>(main.Ui.PanelOf(Dialog.Pause)).Any(o => o.Name == "Mood")).IsFalse(); // only on the start screen
        }

        [TestCase("extreme_heat", "cheerful")]
        [TestCase("volcanic_ash", "grumpy")] // through the dust mask (T-473)
        public async Task HeIsHeardAndSilentAtOnceInAPause(string weather, string mood)
        {
            var main = AutoFree(await In(weather, mood))!;
            main.Ui.Flow!.Start();
            var voice = main.Ui.Mood!.Voice;
            var feet = main.Ui.Listener!()!.Value;
            for (var i = 0; i < 2000 && voice.Playing == null; i++) // the first half minute at once
            {
                main.Ui.Mood.Speak(feet.X, feet.Z, false, 1 / 60.0);
            }
            AssertThat(voice.Began).IsTrue();
            main.Ui.Audio.Speak(voice);
            AssertThat(main.Ui.Audio.Speaks).IsTrue();
            await RuntimeWorld.Frames(3);
            AssertThat(main.Ui.Audio.Speaks).IsTrue();
            main.Ui.Command(UiKey.Pause);
            AssertThat(await RuntimeWorld.Until(() => !main.Ui.Audio.Speaks)).IsTrue();
        }

        [TestCase]
        public async Task TheThumbIsUpAboveTheFist()
        {
            var worker = AutoFree(new WorkerModel())!;
            await RuntimeWorld.Add(worker);
            worker.Moves.Play(WorkerMove.GoodJob);
            var skeleton = RuntimeWorld.All<Skeleton3D>(worker).First();
            var (thumb, fist, chest) = (0f, 0f, 0f);
            void Read() => (thumb, fist, chest) = (worker.BoneAt("Thumb3.R", 0).Y, worker.BoneAt("Index2.R", 0).Y, worker.BoneAt("Chest", 0).Y);
            skeleton.SkeletonUpdated += Read;
            for (var i = 0; i < 30; i++) // half a second: up
            {
                worker.Animate(0, 1 / 60.0, 1 / 60.0);
                await RuntimeWorld.Frames(1);
            }
            skeleton.SkeletonUpdated -= Read;
            AssertThat(worker.Moves.Thumb).IsEqual(1.0);
            AssertThat(thumb).IsGreater(fist + 0.02f);
            AssertThat(fist).IsGreater(chest - 0.1f);
        }

        [TestCase]
        public async Task HeDrinksWithTheBottleAtTheMouth()
        {
            var worker = AutoFree(new WorkerModel())!;
            await RuntimeWorld.Add(worker);
            var body = new MoodBody(WorkerMood.Quiet, "extreme_heat", new Random(1));
            worker.Mood = body;
            var hangs = worker.BoneAt("Wrist.R", 0).Y;
            for (var i = 0; i < 60 * 120 && !(body.Gesture == MoodGesture.Drink && body.Progress > 0.45); i++)
            {
                body.Tick(1 / 60.0, Hush.None, false, null, true);
            }
            AssertThat(body.Gesture).IsEqual(MoodGesture.Drink);
            float wrist = 0; // read while the modifiers' pose stands
            void Read() => wrist = worker.BoneAt("Wrist.R", 0).Y;
            var skeleton = RuntimeWorld.All<Skeleton3D>(worker).First();
            skeleton.SkeletonUpdated += Read;
            for (var i = 0; i < 5; i++)
            {
                worker.Animate(0, 1 / 60.0, 1 / 60.0);
                await RuntimeWorld.Frames(1);
            }
            skeleton.SkeletonUpdated -= Read;
            var bottle = RuntimeWorld.All<MeshInstance3D>(worker).Single(m => m.Name == "Bottle");
            AssertThat(bottle.Visible).IsTrue();
            AssertThat(bottle.GlobalPosition.DistanceTo(worker.BoneAt("Head", 0))).IsLess(0.3f);
            AssertThat(wrist).IsGreater(Math.Max(1.2f, hangs + 0.2f));
            body.Reset();
            worker.Animate(0, 1 / 60.0, 1 / 60.0);
            AssertThat(bottle.Visible).IsFalse();
        }
    }
}
