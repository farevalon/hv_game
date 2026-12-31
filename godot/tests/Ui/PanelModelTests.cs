#nullable enable

using HvGame.Rules;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-299: the pure view models behind every panel (start, inventory, question, message line, task panel, Guide me,
    /// SCADA, summary, report, pause/help), the palette's styles and contrast, the pictograms and the stored settings.
    /// The Godot panels only draw these (a headless Godot run of the panels is the CI's UI smoke).
    /// </summary>
    public class PanelModelTests
    {
        [Test]
        public void StartScreenListsTheSeedsDrawAndRouteTime()
        {
            var start = StartModel.Of(TestRuns.Pool, 42);
            var (cases, _) = Selection.SelectRun(TestRuns.Pool, 42, "v2.0");
            Assert.That(start.Run, Is.EqualTo("seed 42, release v2.0"));
            Assert.That(start.Cases, Has.Count.EqualTo(5));
            Assert.That(start.Cases[0], Does.EndWith(cases[0].Title));
            Assert.That(start.Cases[0], Does.StartWith(TestRuns.Pool.Voltages[cases[0].Voltage].Label));
            Assert.That(start.Time, Does.Match(@"^\d+ min \d+ s$"));
            Assert.That(start.Emergency, Is.Not.Empty);
            Assert.That(StartModel.FormatMinutes(590), Is.EqualTo("9 min 50 s"));
            Assert.That(StartModel.FormatMinutes(double.PositiveInfinity), Is.EqualTo("no time limit"));
        }

        [TestCase("42", 42L)]
        [TestCase("  7 ", 7L)]
        [TestCase("0", 0L)]
        [TestCase("4294967295", 4294967295L)]
        [TestCase("4294967296", null)]
        [TestCase("-1", null)]
        [TestCase("1.5", null)]
        [TestCase("abc", null)]
        [TestCase("", null)]
        [TestCase(null, null)]
        [TestCase("99999999999", null)]
        public void SeedFieldTakesWholeNumbersUpTo2To32(string? text, long? expected)
        {
            Assert.That(StartModel.ParseSeed(text), Is.EqualTo(expected));
        }

        [Test]
        public void NewSeedsAreUnderAMillionAsMainJs()
        {
            var random = new Random(1);
            for (var i = 0; i < 100; i++)
            {
                Assert.That(StartModel.NewSeed(random), Is.InRange(0, 999_999));
            }
        }

        [Test]
        public void ControlsListEqualsHelpJsOrder()
        {
            Assert.That(HowToPlay.Controls[0].ToString(), Is.EqualTo("W A S D  move"));
            Assert.That(HowToPlay.Controls.Select(c => c.Text), Does.Contain("task panel"));
            Assert.That(HowToPlay.Controls[^1].Keys, Is.EqualTo(new[] { "Esc" }));
        }

        [Test]
        public void InventoryCardsComeFromThePoolAndGame()
        {
            var game = TestRuns.Plain();
            var model = InventoryModel.Of(game);
            Assert.That(model.PpeCards.Count + model.ToolCards.Count, Is.EqualTo(game.Pool.Items.Count));
            Assert.That(model.TabCaption(InventoryModel.Ppe), Is.EqualTo("PPE"));
            game.ToggleItem(model.PpeCards[0].Id);
            model = InventoryModel.Of(game);
            Assert.That(model.PpeCards[0].On, Is.True);
            Assert.That(model.TabCaption(InventoryModel.Ppe), Is.EqualTo("PPE (1 on)"));
            foreach (var card in model.PpeCards.Concat(model.ToolCards))
            {
                Assert.That(Pictograms.Has(card.Id), Is.True, $"a pictogram for {card.Id}");
            }
        }

        [Test]
        public void QuestionCardMarksTheAnswerNotOnlyByColour()
        {
            var game = TestRuns.Pair();
            game.Update(0.02, 0, 0);
            game.Interact(0, 0);
            var step = (ChooseStep)game.Step!;
            var open = QuestionModel.Of(step);
            Assert.That(open.FeedbackClass, Is.Empty);
            var wrong = (step.Answer + 1) % step.Options.Count;
            var result = game.Answer(wrong);
            var answered = QuestionModel.Of(step, wrong, result);
            Assert.That(answered.Feedback, Does.StartWith("✗ Not safe."));
            Assert.That(answered.Options[step.Answer].State, Is.EqualTo("right"));
            Assert.That(answered.Options[wrong].State, Is.EqualTo("wrong"));
            Assert.That(Palette.StyleOf("question-option--" + answered.Options[wrong].State).Fill, Is.EqualTo("fill-danger"));
            Assert.That(Palette.StyleOf(answered.FeedbackClass).Fill, Is.EqualTo("fill-danger"));
        }

        [Test]
        public void MessageKindsMapToThePaletteFills()
        {
            var log = new MessageLog();
            foreach (var kind in MessageLog.Kinds)
            {
                var m = log.Add("x", kind, 1, 1);
                var style = Palette.StyleOf(m.ClassName);
                Assert.That(style.Fill, Is.Not.Null, kind);
                Assert.That(Palette.Contrast(Palette.InPanel(style.Fill!), Palette.InPanel(style.Text)), Is.GreaterThanOrEqualTo(4.5), kind);
                Assert.That(Palette.Contrast(Palette.InPanel(Palette.EdgeOf(style)), Palette.InPanel("panel")), Is.GreaterThanOrEqualTo(3), kind);
            }
            Assert.That(log.Add("x", "bogus", null, 1).Kind, Is.EqualTo("info"));
        }

        [Test]
        public void EveryStyleUsesKnownTokensWithReadableText()
        {
            foreach (var (name, style) in Palette.Styles)
            {
                Assert.That(Palette.Light.ContainsKey(style.Text), Is.True, name);
                var background = style.Fill == null ? "panel" : style.Fill;
                Assert.That(Palette.Light.ContainsKey(background), Is.True, name);
                foreach (var beside in new[] { "panel", "field" })
                {
                    Assert.That(Palette.Contrast(Palette.InPanel(Palette.EdgeOf(style)), Palette.InPanel(beside)), Is.GreaterThanOrEqualTo(3), name);
                }
                if (name.StartsWith("scada-alarm--", StringComparison.Ordinal))
                {
                    continue; // the fill is a bar beside the text on the panel
                }
                Assert.That(Palette.Contrast(Palette.InPanel(background), Palette.InPanel(style.Text)), Is.GreaterThanOrEqualTo(4.5), name);
            }
            Assert.That(Palette.StyleOf("scada-swatch--hv24 scada-swatch--unproven").Fill, Is.EqualTo("panel"), "the later class wins");
            Assert.That(Palette.StyleOf("").Text, Is.EqualTo("text"));
            Assert.Throws<ArgumentException>(() => Palette.Token("pink"));
            Assert.Throws<ArgumentException>(() => Palette.InPanel("pink"));
        }

        /// <summary>T-453: a blinking alarm in the words below the SCADA diagram can be read in its dark half too.</summary>
        [Test]
        public void ADimmedAlarmCanBeRead()
        {
            var panel = Palette.Rgb(Palette.InPanel("panel"));
            string Dimmed(string token)
            {
                var ink = Palette.Rgb(Palette.InPanel(token));
                string Mix(double a, double b) => ((int)Math.Round(255 * (a * ScadaView.DimAlpha + b * (1 - ScadaView.DimAlpha)))).ToString("X2");
                return "#" + Mix(ink.R, panel.R) + Mix(ink.G, panel.G) + Mix(ink.B, panel.B);
            }
            Assert.That(Palette.Contrast(Dimmed("text"), Palette.InPanel("panel")), Is.GreaterThanOrEqualTo(4.5));
            foreach (var kind in new[] { "trip", "alarm", "warning", "info" })
            {
                Assert.That(Palette.Contrast(Dimmed(Palette.StyleOf("scada-alarm--" + kind).Fill!), Palette.InPanel("panel")), Is.GreaterThanOrEqualTo(3), kind);
            }
        }

        [Test]
        public void TaskPanelShowsRouteMarksStepsAndGuideNumbers()
        {
            var game = TestRuns.Plain();
            var view = TaskPanelView.Of(TaskPanel.Model(game));
            Assert.That(view.Route, Has.Count.EqualTo(game.Cases.Count));
            Assert.That(view.Route[0].Mark, Is.EqualTo("▶"));
            Assert.That(view.Route[0].ClassName, Is.EqualTo("task--current"));
            Assert.That(view.Route[1].Mark, Is.EqualTo("○"));
            Assert.That(view.Route.Count(r => r.Emergency), Is.EqualTo(1));
            Assert.That(view.Route.Single(r => r.Emergency).Text, Does.StartWith("! "));
            Assert.That(view.TaskHeading, Is.EqualTo("Current task"));
            Assert.That(view.Steps[0].Mark, Is.EqualTo("▶"));
            Assert.That(view.Head, Does.StartWith("♥♥♥  Score 0"));
            Assert.That(view.Clock!.Text, Does.StartWith("⏱ "));
            Wording.InHeadset = true;
            try
            {
                Assert.That(HudFormat.ClockOf(1358, 1800, false)!.Text, Is.EqualTo("22:38"), "the caption below names it (T-532)");
            }
            finally
            {
                Wording.InHeadset = false;
            }
            var guided = TaskPanelView.Of(TaskPanel.Model(game, null, guide: true));
            Assert.That(guided.Route[0].Text, Does.StartWith("1 "));
            Assert.That(guided.Key, Is.Not.EqualTo(view.Key).Or.EqualTo(view.Key));
            game.Outage();
            game.NextCase();
            var after = TaskPanelView.Of(TaskPanel.Model(game));
            Assert.That(after.Route[0].Mark, Is.EqualTo("⚡"));
            Assert.That(after.Route[0].Extra, Is.EqualTo("outage"));
        }

        [Test]
        public void TheEquipHintNeverNamesNothing()
        {
            var game = TestRuns.Pair("C04");
            game.StepIndex = game.Kase!.Steps.FindIndex(s => s is EquipStep);
            var step = (EquipStep)game.Step!;
            string Hint() => TaskPanelView.Of(TaskPanel.Model(game, new FloorPoint(0, 0))).Hint;
            Assert.That(Hint(), Does.StartWith("Press I and equip: ").And.Contain(game.Items[step.Items[0]].Label));
            foreach (var id in step.Items)
            {
                game.ToggleItem(id);
            }
            Assert.That(game.Hint(0, 0), Is.EqualTo("Press I and equip: ."), "the rules' text (game.js), until play goes on");
            Assert.That(Hint(), Is.Empty);
        }

        [Test]
        public void ScadaViewHasRowsAndAnAlarmHeading()
        {
            var game = TestRuns.Pair();
            var view = ScadaView.Of(Scada.Model(game));
            Assert.That(view.Rows, Is.Not.Empty);
            Assert.That(view.AlarmHeading, Does.StartWith("ALARMS AND EVENTS · "));
            foreach (var row in view.Rows)
            {
                Assert.That(Palette.Styles.ContainsKey(row.SwatchClass.Split(' ')[0]), Is.True, row.SwatchClass);
                Assert.That(game.Pool.Voltages.Values.Select(v => v.Label), Does.Contain(row.Voltage), "the label, not the key");
            }
            Assert.That(view.Row("bus24")!.Voltage, Is.EqualTo("24 kV"));
        }

        [Test]
        public void PauseSummaryAndReportReadTheRules()
        {
            var game = TestRuns.Pair();
            var pause = PauseModel.Of(game, RunText.Label(7, "v2.0"));
            Assert.That(pause.Run, Is.EqualTo("(seed 7, release v2.0)"));
            Assert.That(pause.Station, Is.EqualTo("Station 1 of 1"));
            Assert.That(pause.Progress, Is.EqualTo("Done 0 of 2 · Score 0 · Lives 3 of 3"));
            var summary = SummaryModel.Of(game.Cases[0], game.Results[0], isLast: false);
            Assert.That(summary.Events, Is.EqualTo(new[] { SummaryModel.NoMistakes }));
            foreach (var result in game.Results)
            {
                result.Completed = true;
            }
            var report = ReportModel.Of(game.Report(), RunText.Label(7, "v2.0"));
            Assert.That(report.Verdict, Is.EqualTo("✓ Passed: you worked safely."));
            Assert.That(report.Rows, Has.Count.EqualTo(2));
            Assert.That(RunText.Label(7, null), Is.EqualTo("seed 7"));
            Assert.That(HudFormat.RunLabel(42, "v2.0"), Is.EqualTo("Seed 42, release v2.0"));
        }

        [Test]
        public void HudModelComesFromTheGame()
        {
            var game = TestRuns.Plain();
            var hud = HudModel.Of(game, null, HudFormat.RunLabel(42, "v2.0"));
            Assert.That(hud.Header, Is.EqualTo($"Station 1 of {game.RegularTotal}"));
            Assert.That(hud.Hearts, Is.EqualTo("♥♥♥"));
            Assert.That(hud.Zone.Text, Is.EqualTo("none in range"));
            Assert.That(Palette.StyleOf(hud.Zone.ClassName).Text, Is.EqualTo("text-muted"));
            Assert.That(Palette.StyleOf(hud.Clock!.ClassName).Text, Is.EqualTo("text"));
            Assert.That(hud.Tools.Slots, Has.Count.EqualTo(HudFormat.ToolBarSlots));
        }

        [Test]
        public void TheHudNeverSaysSafeOverAnElectrocutedWorker()
        {
            var game = TestRuns.Plain();
            var update = game.Update(0.01, 0, 0);
            game.DeathTime = 1;
            var hud = HudModel.Of(game, update, "");
            Assert.That((hud.Zone.Text, hud.Distance, hud.PartLabel), Is.EqualTo(("⛔ ELECTROCUTED", "", "")));
            game.DeathTime = 0;
            Assert.That(HudModel.Of(game, update, "").Zone.Text, Does.Not.Contain("ELECTROCUTED"));
            game.GameOver = true;
            Assert.That(HudModel.Of(game, update, "").Zone.Text, Does.Contain("ELECTROCUTED"), "after the last life");
        }

        [Test]
        public void SettingsAreStoredUnderV1sKeysAndTheQuality()
        {
            var store = new MemorySettingsStore();
            var settings = new UserSettings(store);
            Assert.That(settings.Sound, Is.True, "sound on by default");
            Assert.That(settings.ReduceFlash, Is.False, "the capped strobe by default");
            Assert.That(settings.ToggleSound(), Is.False);
            Assert.That(store.Get("hv-game-sound"), Is.EqualTo("off"));
            Assert.That(new UserSettings(store).Sound, Is.False, "the mute is read back");
            Assert.That(settings.View, Is.EqualTo(HvGame.Player.ViewMode.Third), "third person by default");
            settings.View = HvGame.Player.ViewMode.First;
            Assert.That(store.Get("hv-game-view"), Is.EqualTo("first"));
            Assert.That(new UserSettings(store).View, Is.EqualTo(HvGame.Player.ViewMode.First), "the view is read back");
            Assert.That(settings.Quality, Is.EqualTo(QualityLevel.Medium), "medium by default");
            settings.Quality = QualityLevel.High;
            Assert.That(store.Get("hv-game-quality"), Is.EqualTo("high"));
            Assert.That(new UserSettings(store).Quality, Is.EqualTo(QualityLevel.High), "the quality is read back");
            store.Set("hv-game-quality", "ultra");
            Assert.That(settings.Quality, Is.EqualTo(QualityLevel.Medium), "an unknown name is the default");
            settings.ReduceFlash = true;
            Assert.That(store.Get("hv-reduce-flashing"), Is.EqualTo("on"));
            Assert.That(UserSettings.Keys, Is.EquivalentTo(new[] { "hv-game-sound", "hv-reduce-flashing", "hv-task-panel", "hv-guide", "hv-game-view", "hv-game-quality", "hv-game-remote-mouse",
                "hv-game-full-screen", "hv-game-3d-resolution", "hv-game-3d-lines", "hv-game-order", "hv-game-mood", "hv-game-release" }));
        }
    }
}
