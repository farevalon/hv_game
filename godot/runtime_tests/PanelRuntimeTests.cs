#nullable enable

using System.Collections.Generic;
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
        /// <summary>The containers lay out, the labels wrap, the sidebar scrolls.</summary>
        private static Task Layout(int frames = 4) => RuntimeWorld.Drawn(frames);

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
            var pool = Run().Pool;
            var longest = pool.Weather.OrderByDescending(w => w.Advice.Length).First(); // the weather stands above the controls (T-434)
            using var flow = Flow(HvGame.Run.RunPlan.ForSeed(pool, 42, "v2.0", longest).Game);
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
            var resolution = RuntimeWorld.All<OptionButton>(panel).Single(o => o.Name == "Resolution");
            var weather = RuntimeWorld.All<OptionButton>(panel).Single(o => o.Name == "Weather");
            AssertThat(weather.ItemCount).IsEqual(pool.Weather.Count + 1);
            AssertThat(weather.GetGlobalRect().End.X).IsLessEqual(panel.Scroll.GetGlobalRect().End.X + 1);
            var mood = RuntimeWorld.All<OptionButton>(panel).Single(o => o.Name == "Mood");
            AssertThat(mood.ItemCount).IsEqual(4);
            AssertThat(mood.TooltipText).IsEqual(""); // no explanation (T-470)
            AssertThat(mood.GetGlobalRect().End.X).IsLessEqual(panel.Scroll.GetGlobalRect().End.X + 1);
            var release = RuntimeWorld.All<OptionButton>(panel).Single(o => o.Name == "Release"); // T-488
            AssertThat(string.Join("|", Enumerable.Range(0, release.ItemCount).Select(release.GetItemText))).IsEqual("Release v2.0|All 12 cases");
            AssertThat(release.Selected).IsEqual(0);
            AssertThat(release.Size.Y).IsGreaterEqual(24);
            AssertThat(release.GetGlobalRect().End.X).IsLessEqual(panel.Scroll.GetGlobalRect().End.X + 1);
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
                AssertInside(weather, panel.Scroll.GetGlobalRect(), "the choice of the weather");
                AssertInside(release, panel.Scroll.GetGlobalRect(), "the choice of the cases");
                AssertInside(mood, panel.Scroll.GetGlobalRect(), "the choice of the mood");
                AssertThat(mood.GetGlobalRect().Position.Y).IsEqualApprox(weather.GetGlobalRect().Position.Y, 2f); // beside it: no row more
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
        [TestCase(600)] // GameDisplay never lays out for less than 720 (T-394)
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
                    sidebar.Show(flow.TaskPanelNow(new FloorPoint(0, 0)), flow);
                    await Layout(1);
                }
                AssertThat(sidebar.CurrentStep).IsNotNull();
                if (step > 0) // at first the briefing has the place, and the card shows the step
                {
                    AssertInside(sidebar.CurrentStep!, sidebar.Scroll.GetGlobalRect(), $"step {step + 1} at {height} px");
                }
                AssertInside(sidebar.Card, sidebar.GetGlobalRect(), "the card with the current step");
                AssertInside(sidebar, new Rect2(0, 0, 1280, height), "the panel");
            }
        }

        /// <summary>T-518: at every step of every case nothing in the task panel moves when the player arrives, also with the longer words of the headset.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public async Task NothingInTheTaskPanelMovesOnArrival(bool headset)
        {
            var pool = RuntimeWorld.Pool();
            var moved = new List<string>();
            var changed = 0;
            Wording.InHeadset = headset;
            try
            {
                var sidebar = new TaskSidebar();
                await View(sidebar);
                var unsuitable = pool.Items.First(i => i.Unsafe != null).Id;
                foreach (var kase in pool.Cases.Concat<Case>(pool.Emergencies))
                {
                    var game = new Game(pool, new[] { kase }, new[] { new StationData { Approach = new FloorPoint(0, 0) } }, 1, new FloorPoint(0, 0));
                    using var flow = Flow(game);
                    for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                    {
                        async Task<(float, float, float, float)> Places(double away, int pictures)
                        {
                            for (var picture = 0; picture < pictures; picture++) // UiRoot shows it every frame, which also scrolls to the current step
                            {
                                sidebar.Show(flow.TaskPanelNow(new FloorPoint(away, 0)), flow);
                                await Layout(1);
                            }
                            return (sidebar.Card.GetGlobalRect().End.Y, sidebar.Scroll.GetGlobalRect().Position.Y, sidebar.Briefing.GetGlobalRect().Position.Y, sidebar.Foot.GetGlobalRect().Position.Y);
                        }
                        var before = await Places(6, 4); // a new step's lines get their places first; after that every picture counts
                        foreach (var away in new[] { 0.0, 6.0 })
                        {
                            var now = await Places(away, 1);
                            if (now != before)
                            {
                                moved.Add($"{kase.Id} step {game.StepIndex + 1}, {away} m away: {before} -> {now}");
                            }
                        }
                        changed += flow.TaskPanelNow(new FloorPoint(6, 0)).Hint != flow.TaskPanelNow(new FloorPoint(0, 0)).Hint ? 1 : 0;
                        game.Equipped.Add(unsuitable); // a longer line may need more room, once
                        var longer = await Places(0, 4);
                        game.Equipped.Remove(unsuitable);
                        var back = await Places(0, 1);
                        if (back != longer)
                        {
                            moved.Add($"{kase.Id} step {game.StepIndex + 1}, back after an unsuitable item: {longer} -> {back}");
                        }
                    }
                }
            }
            finally
            {
                Wording.InHeadset = false;
            }
            AssertThat(string.Join("\n", moved.Take(12))).IsEqual("");
            AssertThat(changed).IsGreater(50);
        }

        /// <summary>
        /// T-545: every text of the task panel finds its place at every height of the window. The scroll bar made the texts narrower while it showed, so one that fits
        /// without the bar but not with it switched the bar on and off without end, within one frame: the game stood still. These runs did, at the first step of a station.
        /// </summary>
        [TestCase(false, "v2.0", "extreme_heat", "2 3 6 11", Timeout = 120000)]
        [TestCase(true, "", "extreme_heat", "8 22 23 28 32", Timeout = 120000)]
        [TestCase(true, "", "thunderstorm", "35 37 41 48", Timeout = 120000)]
        public async Task AtEveryHeightTheTaskPanelFindsItsPlace(bool headset, string release, string weather, string seeds)
        {
            Wording.InHeadset = headset;
            try
            {
                var pool = RuntimeWorld.Pool();
                var sidebar = new TaskSidebar();
                var parent = new Control { Theme = UiTheme.Create() }; // with the bold font, or the words have other widths than in the game
                parent.SetAnchorsPreset(Control.LayoutPreset.FullRect);
                parent.AddChild(sidebar);
                var window = await View(parent);
                var (endless, signals, where, shown, runs) = (new List<string>(), 0, "", 0, 0);
                sidebar.Scroll.GetChild<Control>(0).MinimumSizeChanged += () =>
                {
                    if (++signals == 2000) // a few are usual
                    {
                        endless.Add(where);
                        sidebar.Scroll.VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever; // else this frame would never end
                    }
                };
                foreach (var height in new[] { 720, 800, 960, 600, 640, 680, 760, 840, 880, 1024 }) // 16:9, 16:10 and 4:3 first
                {
                    window.Size = new Vector2I(1280, height);
                    foreach (var seed in seeds.Split(' ').Select(long.Parse))
                    {
                        runs++;
                        var run = RunPlan.ForSeed(pool, seed, release.Length > 0 ? release : null, Selection.RunWeather(pool, seed, weather));
                        var game = run.Game;
                        using var flow = Flow(game);
                        flow.Start();
                        async Task See(FloorPoint feet)
                        {
                            var view = flow.TaskPanelNow(feet);
                            (signals, where) = (0, $"seed {seed}, {height} px: {view.Title} / {view.Now}");
                            sidebar.Scroll.VerticalScrollMode = UiTheme.ScrollBar;
                            sidebar.Show(view, flow);
                            shown++;
                            await Layout(1);
                        }
                        for (var left = 200; ; left--)
                        {
                            AssertThat(left).OverrideFailureMessage($"the run does not go on: {where}").IsGreater(0);
                            var at = game.Stations[game.CaseIndex].Approach;
                            await See(new FloorPoint(run.Spawn.X, run.Spawn.Z));
                            await See(at);
                            if (game.StormPhase == "near")
                            {
                                game.InteractWith(new Hit(null, Game.ShelterTarget, game.Shelter!.Label, game.Shelter.Info), game.Shelter.Approach.X, game.Shelter.Approach.Z);
                                await See(at); // in the van
                            }
                            game.CompleteStep();
                            if (!game.Results[game.CaseIndex].Completed)
                            {
                                continue;
                            }
                            await See(at); // behind the summary
                            if (game.CaseIndex == game.Cases.Count - 1)
                            {
                                break;
                            }
                            game.NextCase();
                        }
                    }
                }
                AssertThat(string.Join("\n", endless)).IsEqual("");
                AssertThat(shown).IsGreater(runs * 40);
            }
            finally
            {
                Wording.InHeadset = false;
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
            await Layout();
            at = RuntimeWorld.All<Button>(ui.PanelOf(Dialog.Report)).First().GetGlobalRect().GetCenter(); // the worst place for the second click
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
        public async Task AnOptionThatIsOffShowsADarkOutline()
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
                    AssertThat(edge.Luminance).IsLess(0.35f); // on a light panel (T-453)
                    var ink = Enumerable.Range(6, w - 12).SelectMany(x => Enumerable.Range(6, h - 12).Select(y => image.GetPixel(x, y))).Count(c => c.Luminance < 0.5f);
                    AssertThat(ink > 5).IsEqual(!name.EndsWith("unchecked")); // the tick or dot is the only difference
                }
            }
        }

        /// <summary>T-453: no part keeps a colour of Godot's own theme, which is made for dark panels.</summary>
        [TestCase]
        public async Task WordsAreDarkOnLightInEveryStateOfTheParts()
        {
            var (_, ui, _) = await Ui();
            ui.Command(UiKey.Pause);
            await Layout();
            foreach (var control in RuntimeWorld.All<Button>(ui).Where(b => b is not ItemCard and not AnswerRow))
            {
                foreach (var (style, ink) in new[]
                {
                    ("normal", "font_color"), ("hover", "font_hover_color"), ("pressed", "font_pressed_color"),
                    ("hover_pressed", "font_hover_pressed_color"), ("disabled", "font_disabled_color"),
                })
                {
                    var ground = control.GetThemeStylebox(style) is StyleBoxFlat box ? box.BgColor : UiTheme.Ink("panel");
                    var (a, b) = (control.GetThemeColor(ink).ToHtml(false), ground.ToHtml(false));
                    AssertThat(Palette.Contrast("#" + a, "#" + b) >= 4.5).OverrideFailureMessage($"{control.Text}, {style}: {a} on {b}").IsTrue();
                }
                var focus = (StyleBoxFlat)control.GetThemeStylebox("focus");
                AssertThat(focus.DrawCenter).IsFalse();
                AssertThat(focus.BorderColor).IsEqual(UiTheme.Ink("text"));
            }
            var bar = ((DialogPanel)ui.PanelOf(Dialog.Pause)).Scroll.GetVScrollBar();
            AssertThat(((StyleBoxFlat)bar.GetThemeStylebox("grabber")).BgColor).IsEqual(UiTheme.Ink("text-muted"));
        }

        [TestCase]
        public async Task TheMessageLineFitsItsText()
        {
            var (_, ui, _) = await Ui();
            ui.Flow!.Say("Short.");
            await Layout();
            var one = ui.Message.Box.GetGlobalRect();
            AssertThat(one.Size.Y).IsLess(90);
            ui.Flow.Say(string.Concat(Enumerable.Repeat("A long message that needs more than one line. ", 5)));
            await Layout();
            var more = ui.Message.Box.GetGlobalRect();
            AssertThat(more.Size.Y).IsGreater(one.Size.Y + 20);
            AssertThat(Mathf.Abs(more.Position.Y - one.Position.Y)).IsLess(1); // it grows downwards from the top
            AssertInside(ui.Message.Box, new Rect2(0, 0, 1280, 720), "the message");
        }

        // GameDisplay lays out for at least 1280 x 720: full HD is 1280 x 720 drawn larger; without it (scripted runs) the real size counts.
        [TestCase(1280, 720)]
        [TestCase(1280, 960)]
        [TestCase(1920, 1080)]
        public async Task TheLongestInstructionsFitBesideEachOther(int width, int height) // T-398
        {
            var pool = RuntimeWorld.Pool();
            var window = new Rect2(0, 0, width, height);
            foreach (var kase in new Case[]
            {
                pool.Cases.OrderByDescending(c => c.Briefing.Length).First(), pool.Cases.OrderByDescending(c => c.Steps.Count).First(),
                pool.Cases.OrderByDescending(c => c.Steps.Max(s => s.Text.Length)).First(),
            })
            {
                var station = new StationData { Approach = new FloorPoint(0, 0) };
                var game = new Game(pool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 0));
                var ui = new UiRoot { PauseOnFocusLoss = false };
                var view = await View(ui, width, height);
                ui.Attach(game, 1, null, new UserSettings(new MemorySettingsStore()));
                ui.Flow!.Start();
                ui.Flow.Say(string.Concat(Enumerable.Repeat("A long warning of the rules, as long as the longest. ", 5)), "warning");
                for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                {
                    await Layout(6);
                    var where = $"{kase.Id} step {game.StepIndex + 1} at {width} x {height}";
                    var panel = ui.Tasks.GetGlobalRect();
                    AssertInside(ui.Tasks, window, $"{where}: the panel");
                    AssertInside(ui.Tasks.Card, panel, $"{where}: the card");
                    AssertInside(ui.Tasks.Now, panel, $"{where}: the current step");
                    AssertInside(ui.Tasks.Foot, panel, $"{where}: the foot");
                    AssertInside(ui.Message.Box, window, $"{where}: the message");
                    AssertThat(ui.Message.Box.GetGlobalRect().Intersects(panel)).OverrideFailureMessage($"{where}: message on panel").IsFalse();
                    if (game.StepIndex == 0)
                    {
                        AssertInside(ui.Tasks.Briefing, ui.Tasks.Scroll.GetGlobalRect(), $"{where}: the briefing");
                    }
                    else
                    {
                        AssertInside(ui.Tasks.CurrentStep!, ui.Tasks.Scroll.GetGlobalRect(), $"{where}: the step in the list");
                    }
                }
                view.RemoveChild(ui);
                ui.Free();
            }
        }

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        public async Task ThePromptLeavesTheAimedObjectFree(int width, int height) // T-398
        {
            var game = Run();
            var help = new AimHelp();
            await View(help, width, height);
            game.StepIndex = game.Kase!.Steps.ToList().FindIndex(s => s is InteractStep);
            var step = (InteractStep)game.Step!;
            help.Show(AimModel.Of(game, false, new Hit { Target = step.Target, Label = step.Target }, false, 90, 90));
            await Layout();
            AssertInside(help.Box, new Rect2(0, 0, width, height), "the prompt");
            AssertThat(help.Box.GetGlobalRect().Position.Y).IsGreater(height * 0.75f); // the crosshair is at half the height
        }

        [TestCase(1280, 720)]
        [TestCase(1280, 960)]
        [TestCase(1920, 1080)]
        public async Task TheLongestQuestionFits(int width, int height) // T-398
        {
            var choices = RuntimeWorld.Pool().Cases.Concat<Case>(RuntimeWorld.Pool().Emergencies).SelectMany(c => c.Steps).OfType<ChooseStep>().ToList();
            var panel = new QuestionPanel();
            await View(panel, width, height);
            foreach (var choice in new[]
            {
                choices.OrderByDescending(c => c.Question.Length + c.Options.Sum(o => o.Length)).First(),
                choices.OrderByDescending(c => c.Options.Max(o => o.Length)).First(),
            })
            {
                panel.Show(QuestionModel.Of(choice));
                await Layout(6);
                AssertInside(panel, new Rect2(0, 0, width, height), "the card");
                var rows = RuntimeWorld.All<AnswerRow>(panel).ToList();
                AssertThat(rows.Count).IsEqual(choice.Options.Count);
                foreach (var row in rows)
                {
                    AssertInside(row, panel.Scroll.GetGlobalRect(), "an answer"); // nothing to scroll
                    AssertInside(row.Words, row.GetGlobalRect(), "its text");
                }
            }
        }
    }
}
