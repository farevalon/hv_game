#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-371, in the Godot runtime: the panels are laid out so that a person can use them. Each test draws into a
    /// SubViewport of the window's size (the headless window itself is 64 x 64 pixels).
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class PanelRuntimeTests
    {
        private static async Task Layout(int frames = 4)
        {
            for (var i = 0; i < frames; i++) // the containers lay out, the labels wrap, the sidebar scrolls
            {
                await RuntimeWorld.Tree.ToSignal(RuntimeWorld.Tree, SceneTree.SignalName.ProcessFrame);
            }
        }

        private static async Task<SubViewport> View(Control content, int width = 1280, int height = 720)
        {
            var view = AutoFree(new SubViewport { Size = new Vector2I(width, height) })!;
            view.AddChild(content);
            await RuntimeWorld.Add(view);
            return view;
        }

        private static Game Run(long seed = 42) => RunPlan.ForSeed(RuntimeWorld.Pool(), seed, Main.DefaultRelease).Game;

        private static UiFlow Flow(Game game) =>
            new UiFlow(game, game.Seed, Main.DefaultRelease, new UserSettings(new MemorySettingsStore()));

        private static void AssertInside(Control inner, Rect2 outer, string what)
        {
            var rect = inner.GetGlobalRect();
            AssertThat(rect.Size.X > 0 && rect.Size.Y > 0 && outer.Grow(1).Encloses(rect))
                .OverrideFailureMessage($"{what}: {rect} is not inside {outer}").IsTrue();
        }

        /// <summary>Every text of the controls list takes at most two lines.</summary>
        private static void AssertControlsReadable(DialogPanel panel)
        {
            var labels = RuntimeWorld.All<Label>(panel);
            foreach (var control in HowToPlay.Controls)
            {
                var text = labels.First(l => l.Text == control.Text);
                AssertThat(text.GetLineCount())
                    .OverrideFailureMessage($"'{control.Text}' takes {text.GetLineCount()} lines at {text.Size.X} px").IsLessEqual(2);
            }
        }

        [TestCase(1280, 720)]
        [TestCase(1024, 600)]
        [TestCase(800, 600)]
        [TestCase(640, 480)]
        public async Task StartIsVisibleWithoutScrolling(int width, int height)
        {
            using var flow = Flow(Run());
            var panel = new StartScreen();
            await View(panel, width, height);
            panel.Show(flow.StartNow, new UserSettings(new MemorySettingsStore()));
            await Layout();
            var window = new Rect2(0, 0, width, height);
            AssertInside(panel, window, "the card");
            AssertInside(panel.Start, window, "Start");
            AssertThat(panel.Start.GetGlobalRect().Position.Y).IsGreaterEqual(panel.Scroll.GetGlobalRect().End.Y); // below the scrolling part
            AssertThat(panel.Scroll.ScrollVertical).IsEqual(0);
            AssertControlsReadable(panel);
            if (width == 1280)
            {
                var last = RuntimeWorld.All<Label>(panel).First(l => l.Text == HowToPlay.Controls[^1].Text);
                AssertInside(last, panel.Scroll.GetGlobalRect(), "the last line of the controls list");
            }
        }

        [TestCase]
        public async Task ThePauseScreenShowsReadableControlsAndItsConfirmation()
        {
            using var flow = Flow(Run());
            var panel = new PausePanel();
            await View(panel);
            panel.Show(flow.PauseNow, new UserSettings(new MemorySettingsStore()));
            await Layout();
            AssertControlsReadable(panel);
            Button Named(string text) => RuntimeWorld.All<Button>(panel).First(b => b.Text == text);
            AssertInside(Named("Quit"), panel.Scroll.GetGlobalRect(), "Quit");
            panel.ShowConfirm(PauseConfirm.Quit);
            await Layout();
            AssertThat(Named("Quit").IsVisibleInTree()).IsFalse();
            AssertThat(Named("Cancel").HasFocus()).IsTrue();
            AssertInside(Named(PauseModel.YesOf(PauseConfirm.Quit)), panel.Scroll.GetGlobalRect(), "Yes");
            panel.ShowConfirm(PauseConfirm.None);
            await Layout();
            AssertThat(Named("Resume").HasFocus()).IsTrue();
        }

        [TestCase(720)]
        [TestCase(480)]
        public async Task TheCurrentStepStaysInTheTaskPanel(int height)
        {
            var game = Run(); // seed 42 has C07 with its seven steps
            game.CaseIndex = Enumerable.Range(0, game.Cases.Count).First(i => game.Cases[i].Id == "C07");
            using var flow = Flow(game);
            var sidebar = new TaskSidebar();
            await View(sidebar, 1280, height);
            AssertThat(game.Kase!.Steps.Count).IsEqual(7);
            for (var step = 0; step < 7; step++)
            {
                game.StepIndex = step;
                for (var frame = 0; frame < 4; frame++) // UiRoot shows it every frame
                {
                    sidebar.Show(flow.TaskPanelNow(new FloorPoint(0, 0)));
                    await Layout(1);
                }
                AssertThat(sidebar.CurrentStep).IsNotNull();
                AssertInside(sidebar.CurrentStep!, sidebar.Scroll.GetGlobalRect(), $"step {step + 1} at {height} px");
                AssertInside(sidebar.Pinned, sidebar.GetGlobalRect(), "needs and hint");
            }
        }

        [TestCase]
        public async Task TheScadaCloseButtonStaysWhileTheViewChanges()
        {
            var game = Run();
            using var flow = Flow(game);
            var panel = new ScadaPanel();
            await View(panel);
            var closed = 0;
            panel.Closed += () => closed++;
            panel.Show(flow.ScadaNow, true);
            await Layout();
            var close = panel.Close;
            AssertInside(close, new Rect2(0, 0, 1280, 720), "Close");
            var before = flow.ScadaNow.Key;
            game.CaseIndex = game.EmergencyIndex; // another status line and an alarm
            AssertThat(flow.ScadaNow.Key).IsNotEqual(before);
            panel.Show(flow.ScadaNow, false);
            await Layout();
            AssertThat(GodotObject.IsInstanceValid(close) && close.IsVisibleInTree()).IsTrue();
            AssertThat(RuntimeWorld.All<Button>(panel).Single()).IsSame(close);
            close.EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(closed).IsEqual(1);
        }

        [TestCase]
        public async Task AQuestionIsNotAnsweredByAccident()
        {
            var game = Run();
            using var flow = Flow(game);
            var choose = game.Cases.SelectMany(c => c.Steps).OfType<ChooseStep>().First();
            var panel = new QuestionPanel();
            var view = await View(panel);
            int? answered = null;
            panel.Answered += i => answered = i;
            panel.Show(QuestionModel.Of(choose));
            await Layout();
            async Task Press(string action)
            {
                view.PushInput(new InputEventAction { Action = action, Pressed = true });
                view.PushInput(new InputEventAction { Action = action, Pressed = false });
                await Layout(1);
            }
            AssertThat(view.GuiGetFocusOwner() is Button).IsFalse();
            await Press("ui_accept"); // Space or Enter
            AssertThat(answered.HasValue).IsFalse();
            await Press("ui_focus_next"); // Tab
            AssertThat(view.GuiGetFocusOwner() is Button).IsTrue();
            await Press("ui_accept");
            AssertThat(answered.HasValue).IsTrue();
            AssertThat(answered!.Value).IsEqual(0);
        }

        [TestCase]
        public async Task AnUnsuitableItemSaysWhyOnItsCard()
        {
            var game = Run();
            using var flow = Flow(game);
            var item = game.Pool.Items.Where(i => i.Unsafe != null).OrderByDescending(i => i.Unsafe!.Length).First();
            game.ToggleItem(item.Id);
            var panel = new InventoryPanel();
            await View(panel);
            panel.Show(flow.Inventory);
            await Layout(6);
            var reason = RuntimeWorld.All<Label>(panel).First(l => l.Text == item.Unsafe);
            var card = reason.GetParent().GetParent<Button>();
            AssertInside(reason, card.GetGlobalRect(), "the reason");
        }
    }
}
