using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HvGame.Tests
{
    /// <summary>
    /// T-95 without a scene: the pure view models of the inventory (cards in pool order, ON and UNSUITABLE only after
    /// equipping), the question card (captions, marks, feedback, answer keys) and the message line (kinds, timing, log),
    /// on a real slice game, and the registry lines.
    /// </summary>
    public class PanelModelTests
    {
        private static HvGame.Rules.Game SliceGame()
        {
            var run = BootResult.Create(
                File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")),
                new RunOptions(7, RunOptions.DefaultRelease, true, releaseFromAddress: false));
            Assert.AreEqual(BootStatus.Ready, run.Status, run.Message);
            return RunPlan.For(run.Pool, run.Cases, run.Emergency, run.Options.Seed).Game;
        }

        [Test]
        public void InventoryListsThePoolsItemsInOrderSplitIntoPpeAndTools()
        {
            var game = SliceGame();
            var model = InventoryModel.Of(game);
            var ppe = game.Pool.Items.Where(i => i.Kind == "ppe").Select(i => i.Id).ToArray();
            var tools = game.Pool.Items.Where(i => i.Kind == "tool").Select(i => i.Id).ToArray();
            CollectionAssert.AreEqual(ppe, model.PpeCards.Select(c => c.Id).ToArray());
            CollectionAssert.AreEqual(tools, model.ToolCards.Select(c => c.Id).ToArray());
            CollectionAssert.AreEqual(tools, model.Cards(InventoryModel.Tool).Select(c => c.Id).ToArray());
            Assert.IsTrue(model.PpeCards.All(c => !c.On && c.State == "" && !c.Unsuitable && c.Warning == ""));
            Assert.AreEqual("PPE", model.TabCaption(InventoryModel.Ppe));
            Assert.AreEqual("Tools", model.TabCaption(InventoryModel.Tool));
        }

        [Test]
        public void EquippedCardsSayOnAndAnEquippedDistractorIsStruck()
        {
            var game = SliceGame();
            var distractor = game.Pool.Items.First(i => i.Kind == "ppe" && i.Unsafe != null);
            var before = InventoryModel.Of(game).PpeCards.Single(c => c.Id == distractor.Id);
            Assert.IsFalse(before.Unsuitable, "distractors are not marked before equipping (part of the training)");
            Assert.AreEqual("", before.Reason, "nor give their reason");

            game.ToggleItem("gloves_class0");
            game.ToggleItem(distractor.Id);
            var model = InventoryModel.Of(game);
            var gloves = model.PpeCards.Single(c => c.Id == "gloves_class0");
            Assert.IsTrue(gloves.On);
            Assert.AreEqual("✓ ON", gloves.State, "a word and a mark, not colour alone");
            Assert.IsFalse(gloves.Unsuitable);
            var struck = model.PpeCards.Single(c => c.Id == distractor.Id);
            Assert.IsTrue(struck.On && struck.Unsuitable);
            Assert.AreEqual("✗ UNSUITABLE", struck.Warning);
            Assert.AreEqual(distractor.Unsafe, struck.Reason, "the reason shows on the struck card (T-257)");
            Assert.AreEqual("", gloves.Reason);
            Assert.AreEqual("PPE (2 on)", model.TabCaption(InventoryModel.Ppe));

            game.ToggleItem("gloves_class0");
            Assert.IsFalse(InventoryModel.Of(game).PpeCards.Single(c => c.Id == "gloves_class0").On, "a second pick removes it");
        }

        [Test]
        public void QuestionCardBeforeAndAfterTheAnswer()
        {
            var game = SliceGame();
            var step = (ChooseStep)game.Step;
            var open = QuestionModel.Of(step);
            Assert.AreEqual(step.Question, open.Question);
            Assert.IsFalse(open.Answered);
            Assert.AreEqual("", open.Feedback);
            Assert.AreEqual("", open.FeedbackClass);
            Assert.AreEqual($"1  {step.Options[0]}", open.Options[0].Caption);
            Assert.IsTrue(open.Options.All(o => o.State == "" && o.Mark == ""));

            var right = game.Answer(step.Answer);
            var correct = QuestionModel.Of(step, step.Answer, right);
            Assert.IsTrue(correct.Answered && correct.Correct);
            Assert.AreEqual($"✓ Correct. {step.Explanation}", correct.Feedback);
            Assert.AreEqual("question-feedback--ok", correct.FeedbackClass);
            Assert.AreEqual("right", correct.Options[step.Answer].State);
            StringAssert.EndsWith("✓", correct.Options[step.Answer].Caption);
            Assert.IsFalse(correct.Options.Any(o => o.State == "wrong"));

            var wrongIndex = step.Answer == 0 ? 1 : 0;
            var wrong = QuestionModel.Of(step, wrongIndex, game.Answer(wrongIndex));
            Assert.IsTrue(wrong.Answered);
            Assert.IsFalse(wrong.Correct);
            Assert.AreEqual($"✗ Not safe. {step.Explanation}", wrong.Feedback);
            Assert.AreEqual("question-feedback--bad", wrong.FeedbackClass);
            Assert.AreEqual("wrong", wrong.Options[wrongIndex].State);
            Assert.AreEqual("✗", wrong.Options[wrongIndex].Mark);
            Assert.AreEqual("right", wrong.Options[step.Answer].State, "the right option is shown too");
        }

        [TestCase(1, 3, 0)]
        [TestCase(2, 3, 1)]
        [TestCase(3, 3, 2)]
        [TestCase(4, 3, null)]
        [TestCase(4, 4, 3)]
        [TestCase(5, 4, null)]
        [TestCase(0, 4, null)]
        public void AnswerKeysOneToFourMapToOptions(int number, int count, int? index)
        {
            Assert.AreEqual(index, QuestionModel.IndexOfKey(number, count));
        }

        [Test]
        public void MessageLineShowsTheNewestForItsSecondsAndLogsTwenty()
        {
            var log = new MessageLog();
            Assert.IsNull(log.Current);
            var first = log.Add("Follow the yellow line.", "info", 2, 1);
            Assert.AreSame(first, log.Current);
            Assert.AreEqual("ℹ  Follow the yellow line.", first.Line);
            Assert.AreEqual("message--info", first.ClassName);
            Assert.AreEqual("Station 1 · ℹ  Follow the yellow line.", first.LogLine);
            log.Tick(1.5);
            Assert.AreSame(first, log.Current);
            var second = log.Add("Unsuitable: no.", "danger", 6, 1);
            Assert.AreSame(second, log.Current, "a new message replaces the old one");
            Assert.AreEqual("⛔", second.Symbol);
            log.Tick(5.9);
            Assert.AreSame(second, log.Current);
            log.Tick(0.2);
            Assert.IsNull(log.Current, "hidden after its seconds");
            CollectionAssert.AreEqual(new[] { second, first }, log.Log.ToArray(), "newest first");

            for (var i = 0; i < 30; i++)
            {
                log.Add($"m{i}", "success", null, 2);
            }
            Assert.AreEqual(MessageLog.Capacity, log.Log.Count);
            Assert.AreEqual("m29", log.Log[0].Text);
            Assert.AreEqual(MessageLog.DefaultSeconds, log.Current.Seconds, "no seconds: the default 4 s");
        }

        [Test]
        public void MessageKindsHaveSymbolsAndUnknownIsInfo()
        {
            CollectionAssert.AreEqual(new[] { "info", "success", "warning", "danger" }, MessageLog.Kinds.ToArray());
            var symbols = MessageLog.Kinds.Select(MessageLog.SymbolOf).ToArray();
            CollectionAssert.AreEqual(new[] { "ℹ", "✓", "⚠", "⛔" }, symbols);
            Assert.AreEqual("info", MessageLog.KindOf("shout"));
            Assert.AreEqual("info", MessageLog.KindOf(null));
            Assert.AreEqual("message--warning", new MessageLog().Add("x", "warning", 1, 0).ClassName);
            Assert.AreEqual("ℹ  x", new MessageLog().Add("x", null, 1, 0).LogLine, "no station before the route");
        }

        [Test]
        public void AfterTheRunTheLastMessageStays()
        {
            var log = new MessageLog();
            var last = log.Add("ELECTROCUTED: game over.", "danger", 8, 1);
            log.Freeze();
            log.Tick(100);
            Assert.AreSame(last, log.Current);
            log.Add("late", "info", 1, 0);
            Assert.AreSame(last, log.Current, "the line keeps the run's last message");
            Assert.AreEqual("late", log.Log[0].Text, "later ones are still logged");
        }

        [Test]
        public void UiMapHasAnswerKeysOneToFourAndSubmitCancel()
        {
            // docs/unity-ui.md VR notes: the UI map carries Submit, Cancel and Answer1..4 (keys 1-4, also the keypad).
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/HvGame.inputactions");
            var ui = asset.FindActionMap(PanelInput.UiMap, true);
            Assert.IsNotNull(ui.FindAction("Submit"));
            Assert.IsNotNull(ui.FindAction("Cancel"));
            for (var n = 1; n <= 4; n++)
            {
                var paths = ui.FindAction($"Answer{n}", true).bindings.Select(b => b.path).ToArray();
                CollectionAssert.Contains(paths, $"<Keyboard>/{n}");
                CollectionAssert.Contains(paths, $"<Keyboard>/numpad{n}");
            }
        }

        [Test]
        public void RegistryHasTheInventoryQuestionAndMessagePanels()
        {
            var entries = GamePanelRegistry.Panels;
            Assert.AreEqual(GamePanelSlots.Inventory, entries.Single(e => e.Create() is InventoryPanel).Slot);
            Assert.AreEqual(GamePanelSlots.Question, entries.Single(e => e.Create() is QuestionPanel).Slot);
            Assert.AreEqual(GamePanelSlots.Hud, entries.Single(e => e.Create() is MessagePanel).Slot);
            var order = entries.Select(e => e.Create().GetType()).ToList();
            Assert.Greater(order.IndexOf(typeof(MessagePanel)), order.IndexOf(typeof(ElectrocutionPanel)),
                "the message line is drawn over the death fade");
            Assert.IsFalse(new InventoryPanel().Open);
            Assert.IsFalse(new QuestionPanel().Open);
            Assert.IsFalse(new MessagePanel().Open, "the message line never stops play");
        }
    }
}
