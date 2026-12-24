using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-95 in the Game scene: at C01's approach E opens the question card and key 2 (a virtual keyboard through the
    /// UI map's Answer2) answers it right, with the explanation and Continue; Continue closes it through the rules and
    /// play goes on at the barrier step. I (the Player map's Inventory) opens the inventory, which stops play; picking
    /// the insulating gloves equips them in the rules, a tool goes into the HUD's hand, a distractor's message shows
    /// once on the message line (not on the electrocution banner). In E04, picking the CO2 extinguisher completes the
    /// equip step. Batchmode has no pointer lock: the test sets <see cref="FirstPersonPlayer.Active"/>.
    /// </summary>
    public class PanelSceneTests
    {
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

        [SetUp]
        public void AddKeyboard()
        {
            // A batchmode Editor has no focused Game view and no keyboard: route all input to the game and add one.
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void ResetOverrides()
        {
            if (_keyboard != null)
            {
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartSlice()
        {
            Boot.QueryOverride = "?seed=7";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            waited = 0f;
            while ((GameRunner.Current == null || Panel<QuestionPanel>(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            foreach (var attached in new object[]
                     {
                         Panel<QuestionPanel>(GameRunner.Current), Panel<InventoryPanel>(GameRunner.Current),
                         Panel<MessagePanel>(GameRunner.Current),
                     })
            {
                Assert.IsNotNull(attached, "the T-95 panels are registered and attached");
            }
        }

        private static T Panel<T>(GameRunner runner) where T : class, IGamePanel =>
            runner.Panels.Panels.OfType<T>().FirstOrDefault();

        /// <summary>Presses and releases <paramref name="key"/> on the virtual keyboard, a frame each.</summary>
        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator EAtC01OpensTheQuestionAndKeyTwoAnswersRight()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var player = runner.Player;
            var aim = Panel<AimPanel>(runner);
            var card = Panel<QuestionPanel>(runner);
            player.Active = true;
            var approach = game.Stations[0].Approach;
            var spot = game.Stations[0].Targets["barrier"];
            player.Teleport((float)approach.X, (float)approach.Z,
                PlayerMotion.YawTowards((float)(spot.X - approach.X), (float)(spot.Z - approach.Z)));
            yield return null;
            yield return null;
            var step = game.Step as ChooseStep;
            Assert.IsNotNull(step, "C01 starts with a question");
            Assert.AreEqual(1, step.Answer, "the pool's right answer is option 2 (key 2)");

            Assert.AreEqual("decide", aim.PressInteract()?.Kind, "E at the approach decides");
            Assert.IsTrue(card.Open, "the question event opened the card");
            Assert.AreSame(step, card.Step);
            Assert.IsTrue(game.Paused, "the rules' clocks stop");
            Assert.IsFalse(runner.Running, "play stops while the card is open");
            Assert.AreEqual(DisplayStyle.Flex, card.Root.style.display.value);
            Assert.AreEqual(step.Options.Count, card.OptionButtons.Count);
            Assert.AreEqual($"1  {step.Options[0]}", card.OptionButtons[0].text);
            Assert.AreEqual(DisplayStyle.None, card.ContinueButton.style.display.value, "no Continue before the answer");

            yield return Press(Key.Digit2);
            Assert.IsNotNull(card.Shown, "still open after the answer");
            Assert.IsTrue(card.Shown.Answered, "key 2 answered (UI/Answer2)");
            Assert.IsTrue(card.Shown.Correct, "option 2 is right");
            StringAssert.StartsWith("✓ Correct.", card.FeedbackLabel.text);
            StringAssert.Contains(step.Explanation, card.FeedbackLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, card.FeedbackLabel.style.display.value, "the explanation shows");
            Assert.AreEqual(DisplayStyle.Flex, card.ContinueButton.style.display.value);
            Assert.IsTrue(card.OptionButtons[1].ClassListContains("question-option--right"));
            StringAssert.EndsWith("✓", card.OptionButtons[1].text);
            Assert.IsTrue(card.OptionButtons.All(b => !b.enabledSelf), "one answer only");
            Assert.AreEqual(100, game.Results[0].Points, "no wrong-answer penalty");

            yield return Press(Key.Digit1);
            Assert.IsTrue(card.Shown.Correct, "a second key changes nothing");
            Assert.AreEqual(100, game.Results[0].Points);

            card.Continue();
            Assert.IsFalse(card.Open);
            Assert.IsFalse(game.Paused, "CloseQuestion resumed the rules");
            Assert.AreEqual("barrier", (game.Step as InteractStep)?.Target, "the barrier step is next");
            yield return null;
            Assert.AreEqual(DisplayStyle.None, card.Root.style.display.value);
            Assert.IsTrue(runner.Running, "play goes on");
        }

        [UnityTest]
        public IEnumerator InventoryEquipsGlovesAndATool()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            runner.Player.Active = true;
            var inventory = Panel<InventoryPanel>(runner);
            var messages = Panel<MessagePanel>(runner);
            var flash = Panel<ElectrocutionPanel>(runner);
            var hud = Panel<HudPanel>(runner);
            yield return null;

            yield return Press(Key.I);
            Assert.IsTrue(inventory.Open, "I opens the inventory");
            Assert.IsFalse(runner.Running, "play stops while it is open");
            Assert.IsFalse(runner.Player.InputEnabled, "no walking behind it");
            Assert.AreEqual(DisplayStyle.Flex, inventory.Root.style.display.value);
            Assert.AreEqual(InventoryModel.Ppe, inventory.Tab);
            Assert.IsTrue(inventory.Cards.ContainsKey("gloves_class0"));

            var director = runner.GetComponentInChildren<AudioDirector>();
            var clicks = director != null ? director.Played.Count(s => s == "click") : 0;
            inventory.Pick("gloves_class0");
            Assert.IsTrue(game.Equipped.Contains("gloves_class0"), "the rules equipped the gloves");
            if (director != null)
            {
                Assert.AreEqual(clicks + 1, director.Played.Count(s => s == "click"), "a card click sounds (T-270)");
            }
            Assert.IsTrue(inventory.Cards["gloves_class0"].ClassListContains("inv-item--on"));
            Assert.AreEqual("✓ ON", inventory.Cards["gloves_class0"].Q<Label>("state").text);

            // A distractor: the rules' danger message shows once, on the message line only.
            var distractor = game.Pool.Items.First(i => i.Kind == "ppe" && i.Unsafe != null);
            var said = $"Unsuitable: {distractor.Unsafe}";
            inventory.Pick(distractor.Id);
            Assert.IsTrue(inventory.Cards[distractor.Id].ClassListContains("inv-item--unsuitable"));
            Assert.IsNotNull(inventory.Cards[distractor.Id].Q("strike"), "the red diagonal strike");
            Assert.AreEqual($"⛔  {said}", messages.Text);
            Assert.AreEqual(DisplayStyle.Flex, messages.Line.style.display.value);
            Assert.IsTrue(messages.Line.ClassListContains("message--danger"));
            Assert.AreEqual(1, messages.Log.Log.Count(m => m.Text == said), "logged once");
            Assert.AreEqual("", flash.Banner, "the electrocution banner does not repeat it");
            inventory.Pick(distractor.Id);

            inventory.ShowTab(InventoryModel.Tool);
            inventory.Pick("insulated_tools");
            Assert.AreEqual("insulated_tools", game.Held, "the first tool taken goes into the hand");

            yield return Press(Key.I);
            Assert.IsFalse(inventory.Open, "I closes it");
            Assert.AreEqual(DisplayStyle.None, inventory.Root.style.display.value);
            yield return null;
            Assert.IsTrue(runner.Running);
            var slot = hud.View.Shown.Tools.Slots.FirstOrDefault(s => s.Id == "insulated_tools");
            Assert.IsNotNull(slot, "the HUD's tool bar shows the tool");
            Assert.IsTrue(slot.Held, "in hand");
        }

        [UnityTest]
        public IEnumerator PickingTheCo2ExtinguisherCompletesE04sEquipStep()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            runner.Player.Active = true;
            var inventory = Panel<InventoryPanel>(runner);
            var messages = Panel<MessagePanel>(runner);
            yield return null;
            // Skip to the emergency's equip step (the walk of the earlier steps is AimPanelTests' E04 trace).
            game.NextCase();
            Assert.AreEqual(game.EmergencyIndex, game.CaseIndex);
            var equip = game.Kase.Steps.Select((s, i) => (s, i)).First(p => p.s is EquipStep);
            game.StepIndex = equip.i;
            CollectionAssert.AreEqual(new[] { "co2_extinguisher" }, ((EquipStep)equip.s).Items.ToArray());
            yield return null;
            Assert.AreEqual(equip.i, game.StepIndex, "not done without the extinguisher");

            Assert.IsTrue(inventory.Show());
            inventory.ShowTab(InventoryModel.Tool);
            inventory.Pick("co2_extinguisher");
            yield return null;
            Assert.AreEqual(equip.i, game.StepIndex, "the equip check waits while the inventory is open");
            inventory.Close();
            yield return null;
            yield return null;
            Assert.AreEqual(equip.i + 1, game.StepIndex, "the CO2 extinguisher satisfied the equip step");
            Assert.AreEqual(1, messages.Log.Log.Count(m => m.Text == "Equipment complete."), "said once");
            Assert.AreEqual("✓  Equipment complete.", messages.Text);
        }
    }
}
