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
    /// T-257: the struck card shows the distractor's reason; the gamepad's south button opens the question without
    /// answering it; the Player map's play actions are off under a panel (key 2 answers, never selects slot 2); Enter
    /// and Esc on the question and Esc on the inventory, with no pause screen behind them.
    /// </summary>
    public class PanelSceneTests
    {
        private Keyboard _keyboard;
        private Gamepad _gamepad;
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
            if (_gamepad != null)
            {
                InputSystem.RemoveDevice(_gamepad);
                _gamepad = null;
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

        /// <summary>Puts the active player at C01's approach facing the barrier, so E (Interact) decides.</summary>
        private static IEnumerator AtC01(GameRunner runner)
        {
            var game = runner.Game;
            var player = runner.Player;
            player.Active = true;
            var approach = game.Stations[0].Approach;
            var spot = game.Stations[0].Targets["barrier"];
            player.Teleport((float)approach.X, (float)approach.Z,
                PlayerMotion.YawTowards((float)(spot.X - approach.X), (float)(spot.Z - approach.Z)));
            yield return null;
            yield return null;
            Assert.IsInstanceOf<ChooseStep>(game.Step, "C01 starts with a question");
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
            // T-257: the message line is dimmed behind the backdrop, so the struck card itself gives the reason.
            var reason = inventory.Cards[distractor.Id].Q<Label>("reason");
            Assert.IsNotNull(reason, "the struck card has the reason");
            Assert.AreEqual(distractor.Unsafe, reason.text);
            Assert.AreEqual(DisplayStyle.Flex, reason.resolvedStyle.display);
            Assert.IsTrue(reason.ClassListContains("inv-item-reason"));
            Assert.Greater(reason.parent.IndexOf(reason), reason.parent.IndexOf(inventory.Cards[distractor.Id].Q("strike")),
                "drawn over the strike");
            Assert.IsTrue(inventory.Root.Contains(reason), "inside the inventory, in front of its backdrop");
            Assert.IsNull(inventory.Cards["gloves_class0"].Q("reason"), "a suitable item has no reason");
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

        [UnityTest]
        public IEnumerator GamepadSouthOpensTheQuestionWithoutAnsweringIt()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var card = Panel<QuestionPanel>(runner);
            _gamepad = InputSystem.AddDevice<Gamepad>();
            yield return AtC01(runner);

            // buttonSouth is Interact (opens the card) and the UI's Submit on the focused first option.
            InputSystem.QueueStateEvent(_gamepad, new GamepadState(GamepadButton.South));
            yield return null;
            yield return null;
            Assert.IsTrue(card.Open, "the south button (Interact) opened the question");
            InputSystem.QueueStateEvent(_gamepad, new GamepadState());
            yield return null;
            yield return null;
            Assert.IsTrue(card.Open, "still open");
            Assert.IsFalse(card.Shown.Answered, "the press that opened it did not also pick option 1");
            Assert.IsTrue(card.OptionButtons.All(b => b.enabledSelf), "every option can still be picked");
            Assert.AreEqual(100, game.Results[0].Points, "no wrong answer recorded");

            yield return Press(Key.Digit2);
            Assert.IsTrue(card.Shown.Answered && card.Shown.Correct, "a later pick answers");
        }

        [UnityTest]
        public IEnumerator NoOptionIsPickedInTheFrameTheCardOpens()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var card = Panel<QuestionPanel>(runner);
            var aim = Panel<AimPanel>(runner);
            yield return AtC01(runner);
            Assert.AreEqual("decide", aim.PressInteract()?.Kind);
            Assert.IsTrue(card.Open);
            Assert.IsNull(card.Pick(1), "a pick in the opening frame (the same press's Submit) is ignored");
            Assert.IsFalse(card.Shown.Answered);
            yield return null;
            Assert.IsNotNull(card.Pick(1), "the next frame answers");
            Assert.IsTrue(card.Shown.Correct);
        }

        [UnityTest]
        public IEnumerator PanelsTurnThePlayersPlayActionsOff()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var actions = runner.Player.Actions;
            var card = Panel<QuestionPanel>(runner);
            var inventory = Panel<InventoryPanel>(runner);
            var aim = Panel<AimPanel>(runner);
            runner.Player.Active = true;
            yield return null;

            // Two tools carried, the first in hand.
            var tools = game.Pool.Items.Where(i => i.Kind == "tool" && i.Unsafe == null).Take(2).Select(i => i.Id).ToArray();
            Assert.IsTrue(inventory.Show());
            inventory.ShowTab(InventoryModel.Tool);
            inventory.Pick(tools[0]);
            inventory.Pick(tools[1]);
            Assert.AreEqual(tools[0], game.Held, "the first tool taken is in hand");
            yield return null;
            foreach (var name in PlayerActionGate.Gated)
            {
                Assert.IsFalse(actions.Map[name].enabled, $"{name} is off under the inventory");
            }
            Assert.IsTrue(actions.Inventory.enabled, "I still toggles the inventory");
            Assert.IsTrue(PanelInput.Ui(actions.Map.asset, "Cancel").enabled, "Esc still closes it");
            inventory.Close();
            yield return null;
            foreach (var name in PlayerActionGate.Gated)
            {
                Assert.IsTrue(actions.Map[name].enabled, $"{name} is on again in play");
            }
            CollectionAssert.IsEmpty(runner.ActionGate.Off);

            yield return AtC01(runner);
            Assert.AreEqual("decide", aim.PressInteract()?.Kind);
            Assert.IsTrue(card.Open);
            yield return null;
            Assert.IsFalse(actions.SelectSlot(2).enabled, "SelectSlot2 is off under the question");
            Assert.IsFalse(actions.Interact.enabled);
            Assert.IsFalse(actions.Pause.enabled);
            yield return Press(Key.Digit2);
            Assert.IsTrue(card.Shown.Answered, "key 2 answered the question (UI/Answer2)");
            Assert.AreEqual(tools[0], game.Held, "key 2 did not also select tool slot 2");
            card.Continue();
            yield return null;
            Assert.IsTrue(actions.SelectSlot(2).enabled, "back in play");
            Assert.AreEqual(tools[0], game.Held);
        }

        [UnityTest]
        public IEnumerator EscBeforeTheAnswerKeepsTheQuestionAndEnterAfterItContinues()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var card = Panel<QuestionPanel>(runner);
            var pause = Panel<PausePanel>(runner);
            yield return AtC01(runner);
            Assert.AreEqual("decide", Panel<AimPanel>(runner).PressInteract()?.Kind);
            yield return null;

            yield return Press(Key.Escape);
            Assert.IsTrue(card.Open, "Esc does not close an unanswered question");
            Assert.IsFalse(card.Shown.Answered);
            Assert.IsFalse(pause.Open, "and does not open the pause screen behind it");
            yield return Press(Key.Digit2);
            Assert.IsTrue(card.Shown.Answered && card.Shown.Correct);
            yield return Press(Key.Enter);
            Assert.IsFalse(card.Open, "Enter (UI/Submit) continues after the answer");
            Assert.IsFalse(pause.Open);
            yield return null;
            Assert.IsFalse(game.Paused, "CloseQuestion resumed the rules");
            Assert.IsTrue(runner.Running, "play goes on");
        }

        [UnityTest]
        public IEnumerator EscAfterTheAnswerContinuesWithoutThePauseScreen()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var card = Panel<QuestionPanel>(runner);
            var pause = Panel<PausePanel>(runner);
            yield return AtC01(runner);
            Assert.AreEqual("decide", Panel<AimPanel>(runner).PressInteract()?.Kind);
            yield return null;
            yield return Press(Key.Digit2);
            Assert.IsTrue(card.Shown.Answered);

            yield return Press(Key.Escape);
            Assert.IsFalse(card.Open, "Esc (UI/Cancel) continues after the answer");
            Assert.AreEqual("barrier", (game.Step as InteractStep)?.Target, "the barrier step is next");
            yield return null;
            yield return null;
            Assert.IsFalse(pause.Open, "the same Esc did not open the pause screen");
            Assert.IsTrue(runner.Running);
        }

        [UnityTest]
        public IEnumerator EscClosesTheInventoryWithoutThePauseScreen()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            runner.Player.Active = true;
            var inventory = Panel<InventoryPanel>(runner);
            var pause = Panel<PausePanel>(runner);
            yield return null;

            yield return Press(Key.I);
            Assert.IsTrue(inventory.Open);
            yield return Press(Key.Escape);
            Assert.IsFalse(inventory.Open, "Esc (UI/Cancel) closes the inventory");
            Assert.AreEqual(DisplayStyle.None, inventory.Root.style.display.value);
            yield return null;
            yield return null;
            Assert.IsFalse(pause.Open, "the same Esc did not open the pause screen");
            Assert.IsTrue(runner.Running, "play goes on");

            yield return Press(Key.I);
            Assert.IsTrue(inventory.Open, "I opens it again");
            yield return Press(Key.I);
            Assert.IsFalse(inventory.Open, "and closes it");
        }

        [UnityTest]
        public IEnumerator ToolKeysPickTheToolInHandAsOnPlay()
        {
            // T-274: 1-9 (and the numpad), Q and the wheel pick the tool in hand through the rules, as on /play/;
            // under the inventory the keys do nothing; C on the ground changes nothing.
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var inventory = Panel<InventoryPanel>(runner);
            var tools = runner.GetComponent<ToolInput>();
            Assert.IsNotNull(tools, "GameRunner adds ToolInput");
            runner.Player.Active = true;
            var ids = game.Pool.Items.Where(i => i.Kind == "tool" && i.Unsafe == null).Take(2).Select(i => i.Id).ToArray();
            Assert.IsTrue(inventory.Show());
            inventory.ShowTab(InventoryModel.Tool);
            inventory.Pick(ids[0]);
            inventory.Pick(ids[1]);
            Assert.AreEqual(ids[0], game.Held);

            yield return Press(Key.Digit2);
            Assert.AreEqual(ids[0], game.Held, "2 does nothing while the inventory is open");
            inventory.Close();
            yield return null;
            yield return Press(Key.Digit2);
            Assert.AreEqual(ids[1], game.Held, "2 holds the second tool");
            yield return Press(Key.Q);
            Assert.AreEqual(ids[0], game.Held, "Q wraps to the first tool");
            yield return Press(Key.Numpad2);
            Assert.AreEqual(ids[1], game.Held, "numpad 2 holds the second tool");
            Assert.AreEqual(ids[0], tools.Wheel(-1f), "wheel down: the next tool, wrapping");
            Assert.AreEqual(ids[0], tools.Wheel(-1f), "a second scroll within the cooldown is the same step");

            var elevation = game.Elevation;
            yield return Press(Key.C);
            Assert.AreEqual(elevation, game.Elevation, "C on the ground changes nothing");

            // T-253: walking into C01's cabinet for a second keeps the feet on the ground (no stepping onto it).
            yield return AtC01(runner);
            for (var i = 0; i < 60; i++)
            {
                runner.Player.Step(new Vector2(0f, 1f), false, 1f / 60f);
                Assert.AreEqual(0f, runner.Player.transform.position.y, 1e-4f, "the feet stay at y 0");
                yield return null;
            }
        }
    }
}
