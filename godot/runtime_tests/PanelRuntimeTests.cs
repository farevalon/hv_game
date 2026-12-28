#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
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

        private static async Task PressIn(Viewport view, string action)
        {
            view.PushInput(new InputEventAction { Action = action, Pressed = true });
            view.PushInput(new InputEventAction { Action = action, Pressed = false });
            await Layout(2);
        }

        private static async Task ClickIn(Viewport view, Vector2 at)
        {
            view.NotifyMouseEntered(); // no window moves a pointer over a SubViewport
            view.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
            foreach (var pressed in new[] { true, false })
            {
                view.PushInput(new InputEventMouseButton
                {
                    ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at,
                    ButtonMask = pressed ? MouseButtonMask.Left : (MouseButtonMask)0,
                }, true);
            }
            await Layout(2);
        }

        /// <summary>The UI over a run of seed 42 in a view of the window's size, started.</summary>
        private static async Task<(SubViewport View, UiRoot Ui, Game Game)> Ui()
        {
            var ui = new UiRoot { PauseOnFocusLoss = false };
            var view = await View(ui);
            var game = Run();
            ui.Attach(game, game.Seed, Main.DefaultRelease, new UserSettings(new MemorySettingsStore()));
            ui.Flow!.Start();
            await Layout();
            return (view, ui, game);
        }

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

        [TestCase]
        public void EveryPictureLoadsAtItsSize() // T-396
        {
            foreach (var item in Run().Pool.Items)
            {
                foreach (var pixels in new[] { 40, 84 })
                {
                    var image = PictogramView.Texture(item.Id, false, pixels).GetImage();
                    AssertThat(image.GetSize()).IsEqual(new Vector2I(pixels, pixels));
                    var (tile, drawn) = (image.GetPixel(pixels / 2, 1), 0);
                    for (var i = 0; i < pixels * pixels; i++)
                    {
                        drawn += image.GetPixel(i % pixels, i / pixels).IsEqualApprox(tile) ? 0 : 1;
                    }
                    AssertThat(drawn > pixels * pixels / 5).OverrideFailureMessage($"{item.Id}: {drawn} pixels drawn").IsTrue();
                }
            }
            PictogramView.Clear();
        }

        [TestCase]
        public async Task SwitchingTheWindowDoesNotPause() // T-394
        {
            var (_, ui, _) = await Ui();
            ui.PauseOnFocusLoss = true;
            ui.IgnoreFocusLoss(60);
            ui.Notification((int)Node.NotificationApplicationFocusOut);
            AssertThat(ui.BlocksPlay).IsFalse();
            ui.IgnoreFocusLoss(0);
            ui.Notification((int)Node.NotificationApplicationFocusOut);
            AssertThat(ui.BlocksPlay).IsTrue();
        }

        [TestCase(1280, 720)]
        [TestCase(1280, 960)] // GameDisplay lays out for at least 1280 x 720 (T-394): a 4:3, a tall and a very wide window
        [TestCase(1280, 1600)]
        [TestCase(1920, 720)]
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
            var resolution = RuntimeWorld.All<OptionButton>(panel).Single();
            AssertThat(resolution.Size.Y).IsGreaterEqual(24);
            AssertThat(resolution.GetGlobalRect().End.X).IsLessEqual(panel.Scroll.GetGlobalRect().End.X + 1);
            var remote = RuntimeWorld.All<CheckBox>(panel).Single(o => o.Text == StartModel.RemoteMouseLabel); // the last option
            foreach (var option in RuntimeWorld.All<CheckBox>(panel))
            {
                var (row, card) = (option.GetGlobalRect(), panel.Scroll.GetGlobalRect());
                AssertThat(row.Position.X >= card.Position.X - 1 && row.End.X <= card.End.X + 1)
                    .OverrideFailureMessage($"{option.Text}: {row} is wider than {card}").IsTrue();
                AssertThat(row.Size.Y).OverrideFailureMessage($"{option.Text}: {row.Size.Y} px high").IsGreaterEqual(24);
            }
            panel.Scroll.EnsureControlVisible(remote);
            await Layout();
            AssertInside(remote, panel.Scroll.GetGlobalRect(), "the last option, scrolled to");
            panel.Scroll.ScrollVertical = 0;
            await Layout();
            if (width == 1280)
            {
                var last = RuntimeWorld.All<Label>(panel).First(l => l.Text == HowToPlay.Controls[^1].Text);
                AssertInside(last, panel.Scroll.GetGlobalRect(), "the last line of the controls list");
                foreach (var option in RuntimeWorld.All<CheckBox>(panel))
                {
                    AssertInside(option, panel.Scroll.GetGlobalRect(), option.Text);
                }
            }
        }

        [TestCase(1280, 720)]
        [TestCase(640, 480)]
        public async Task ThePauseScreenShowsReadableControlsAndItsConfirmation(int width, int height)
        {
            using var flow = Flow(Run());
            var panel = new PausePanel();
            await View(panel, width, height);
            panel.Show(flow.PauseNow, new UserSettings(new MemorySettingsStore()));
            await Layout();
            var window = new Rect2(0, 0, width, height);
            AssertInside(panel, window, "the card");
            AssertControlsReadable(panel);
            Button Named(string text) => RuntimeWorld.All<Button>(panel).First(b => b.Text == text);
            void AssertButton(string text)
            {
                AssertInside(Named(text), window, text);
                AssertThat(Named(text).GetGlobalRect().End.Y).IsLessEqual(panel.Scroll.GetGlobalRect().Position.Y); // above the scrolling part
            }
            AssertThat(panel.Scroll.ScrollVertical).IsEqual(0);
            AssertThat(panel.Scroll.Size.Y).IsGreater(60);
            foreach (var text in new[] { "Resume", "Restart this route", "New random route", "Quit" })
            {
                AssertButton(text);
            }
            panel.ShowConfirm(PauseConfirm.Quit);
            await Layout();
            AssertThat(Named("Quit").IsVisibleInTree()).IsFalse();
            AssertThat(Named("Cancel").HasFocus()).IsTrue();
            AssertButton("Cancel");
            AssertButton(PauseModel.YesOf(PauseConfirm.Quit));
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
            Task Press(string action) => PressIn(view, action);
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

        [TestCase(true)]
        [TestCase(false)]
        public async Task ADoublePressOnTheLastSummaryDoesNotLeaveTheReport(bool click)
        {
            var (view, ui, game) = await Ui();
            var requested = 0;
            ui.RunRequested += _ => requested++;
            ui.QuitRequested += () => requested++;
            game.CaseIndex = game.Cases.Count - 1;
            game.Outage(); // the last station ends
            ui.Refresh(UiFlow.SummaryDelaySeconds + 0.1);
            await Layout();
            AssertThat(ui.Flow!.Dialog).IsEqual(Dialog.Summary);
            var button = RuntimeWorld.All<Button>(ui.PanelOf(Dialog.Summary)).Single();
            var at = button.GetGlobalRect().GetCenter();
            Task Press() => click ? ClickIn(view, at) : PressIn(view, "ui_accept");
            await Press();
            AssertThat(ui.Flow.Dialog).IsEqual(Dialog.Report);
            await Press();
            AssertThat(requested).IsEqual(0);
            AssertThat(ui.PanelOf(Dialog.Report).Visible).IsTrue();
            AssertThat(view.GuiGetFocusOwner() is Label).IsEqual(!click); // a click moves the focus to the button it hits
            ui.Refresh(UiFlow.GuardSeconds + 0.1);
            if (!click)
            {
                await Press();
                AssertThat(requested).IsEqual(0); // the title has the focus, however late Enter comes
                await PressIn(view, "ui_focus_next");
            }
            await Press(); // on purpose: the button at that place, or the first one after Tab
            AssertThat(requested).IsEqual(1);
        }

        [TestCase]
        public async Task TheInventoryKeepsTheFocusAndTheScrollPositionAfterAPick()
        {
            var (view, ui, game) = await Ui();
            ui.Command(UiKey.Inventory);
            await Layout(6);
            var panel = (InventoryPanel)ui.PanelOf(Dialog.Inventory);
            var title = (Label)view.GuiGetFocusOwner();
            AssertThat(title.Text).StartsWith(InventoryModel.Title);
            AssertInside(title, panel.GetGlobalRect(), "the title");
            AssertThat(panel.Scroll.ScrollVertical).IsEqual(0);
            await PressIn(view, "ui_focus_next");
            var first = view.GuiGetFocusOwner();
            AssertThat(first is ItemCard).IsTrue();
            await PressIn(view, "ui_accept");
            AssertThat(game.Equipped.Count).IsEqual(1);
            AssertThat(view.GuiGetFocusOwner()).IsSame(first);

            var last = RuntimeWorld.All<ItemCard>(panel)[^1];
            last.GrabFocus();
            await Layout();
            var scrolled = panel.Scroll.ScrollVertical;
            AssertThat(scrolled).IsGreater(0);
            await PressIn(view, "ui_accept");
            AssertThat(game.Equipped.Count).IsEqual(2);
            AssertThat(view.GuiGetFocusOwner()).IsSame(last);
            AssertInside(title, panel.GetGlobalRect(), "the title after scrolling");
            AssertThat(panel.Scroll.ScrollVertical).IsGreaterEqual(scrolled); // the last card may have grown (its reason)
            ui.Command(UiKey.Inventory);
            await Layout();
            ui.Command(UiKey.Inventory);
            await Layout(6);
            AssertThat(panel.Scroll.ScrollVertical).IsEqual(0); // opened again: from the top
        }

        [TestCase]
        public async Task TheStatusPanelStaysInTheWindowWithALongPartName()
        {
            var hud = new HudPanel();
            await View(hud);
            const string name = "24 kV neighbouring bay (stays live) behind the insulating barrier";
            var station = new StationData { Approach = new FloorPoint(0, 0) };
            station.Live.Add(new LivePart
            {
                Label = name, Voltage = "hv24",
                Box = new Box(new Vec3 { X = 2, Y = 0, Z = -0.1 }, new Vec3 { X = 2.2, Y = 2, Z = 0.1 }),
            });
            var pool = RuntimeWorld.Pool();
            var game = new Game(pool, new[] { pool.Cases[0] }, new[] { station }, 42, new FloorPoint(0, 0));
            hud.Show(HudModel.Of(game, game.Update(0.02, 0, 0), HudFormat.RunLabel(42, Main.DefaultRelease)));
            await Layout(6);
            AssertInside(hud, new Rect2(0, 0, 1280, 720), "the status panel");
            var line = RuntimeWorld.All<Label>(hud).Single(l => l.Text.Contains(HudFormat.Truncate(name, HudFormat.PartLabelChars)));
            AssertInside(line, hud.GetGlobalRect(), "the distance");
            AssertThat(line.GetLineCount()).IsGreater(1);
        }

        [TestCase]
        public async Task AnOptionThatIsOffShowsALightOutline()
        {
            var options = new OptionsBox();
            await View(options);
            foreach (var box in RuntimeWorld.All<CheckBox>(options))
            {
                foreach (var name in new[] { "unchecked", "radio_unchecked", "checked", "radio_checked" })
                {
                    var image = box.GetThemeIcon(name).GetImage();
                    image.Resize(20, 20, Image.Interpolation.Bilinear); // painted at twice its size (T-394)
                    var (w, h) = (image.GetWidth(), image.GetHeight());
                    var edge = Enumerable.Range(0, 4).Select(x => image.GetPixel(x, h / 2)).OrderByDescending(c => c.A).First();
                    AssertThat(edge.A).IsGreater(0.9f);
                    AssertThat(edge.Luminance).IsGreater(0.7f);
                    var ink = Enumerable.Range(6, w - 12).SelectMany(x => Enumerable.Range(6, h - 12).Select(y => image.GetPixel(x, y).A)).Sum();
                    AssertThat(ink > 5).IsEqual(!name.EndsWith("unchecked")); // the tick or dot is the only difference
                }
            }
        }

        [TestCase]
        public async Task TheMessageLineFitsItsText()
        {
            var (_, ui, _) = await Ui();
            ui.Flow!.Say("Short.");
            await Layout();
            var one = ui.Message.GetGlobalRect();
            AssertThat(one.Size.Y).IsLess(50);
            ui.Flow.Say(string.Concat(Enumerable.Repeat("A long message that needs more than one line. ", 5)));
            await Layout();
            var more = ui.Message.GetGlobalRect();
            AssertThat(more.Size.Y).IsGreater(one.Size.Y + 20);
            AssertThat(Mathf.Abs(more.End.Y - one.End.Y)).IsLess(1); // it grows upwards
            AssertInside(ui.Message, new Rect2(0, 0, 1280, 720), "the message");
        }
    }
}
