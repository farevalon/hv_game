using System.Collections.Generic;
using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HvGame.Tests
{
    /// <summary>
    /// T-257: <see cref="PlayerActionGate"/> turns the Player map's play actions off while a panel is open, keeps
    /// Inventory and the UI map on, keeps what an open panel needs (<see cref="IKeepsPlayerActions"/>) and turns on
    /// again only what it turned off. Runs on a copy of the project's actions asset.
    /// </summary>
    public class PlayerActionGateTests
    {
        private InputActionAsset _asset;
        private PlayerActions _actions;

        [SetUp]
        public void CopyAsset()
        {
            var project = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Input/HvGame.inputactions");
            Assert.IsNotNull(project);
            _asset = Object.Instantiate(project);
            _actions = new PlayerActions(_asset);
            _asset.Enable();
        }

        [TearDown]
        public void DropAsset()
        {
            _asset.Disable();
            Object.DestroyImmediate(_asset);
        }

        [Test]
        public void GatedAreThePlayActionsNotInventoryOrMovement()
        {
            CollectionAssert.IsSubsetOf(PlayerActionGate.Gated, PlayerActions.Names);
            CollectionAssert.IsSubsetOf(
                new[] { "Interact", "UseHeldTool", "NextTool", "CycleTool", "ClimbDown", "ToggleView", "Pause" },
                PlayerActionGate.Gated);
            for (var slot = 1; slot <= 9; slot++)
            {
                CollectionAssert.Contains(PlayerActionGate.Gated, $"SelectSlot{slot}");
            }
            foreach (var kept in new[] { "Inventory", "Move", "Look", "Sprint", "LockCursor", "ToggleTaskPanel", "ToggleSound" })
            {
                CollectionAssert.DoesNotContain(PlayerActionGate.Gated, kept, $"{kept} is not gated");
            }
        }

        [Test]
        public void BlockedIsEmptyInPlayAndAllGatedUnderAPanel()
        {
            CollectionAssert.IsEmpty(PlayerActionGate.Blocked(new IGamePanel[0]));
            CollectionAssert.AreEquivalent(PlayerActionGate.Gated, PlayerActionGate.Blocked(new[] { new Panel() }));
            var scada = new KeepingPanel("Interact");
            var blocked = PlayerActionGate.Blocked(new IGamePanel[] { scada });
            CollectionAssert.DoesNotContain(blocked, "Interact", "the SCADA view closes on E");
            CollectionAssert.Contains(blocked, "SelectSlot2");
            Assert.IsInstanceOf<IKeepsPlayerActions>(new ScadaPanel(), "ScadaPanel keeps Interact");
            CollectionAssert.AreEqual(new[] { "Interact" }, new ScadaPanel().PlayerActionsWhileOpen);
        }

        [Test]
        public void ApplyTurnsThePlayActionsOffUnderAPanelAndOnAgain()
        {
            var gate = new PlayerActionGate();
            var panel = new Panel();
            gate.Apply(_actions, new IGamePanel[] { panel });
            foreach (var name in PlayerActionGate.Gated)
            {
                Assert.IsFalse(_actions.Map[name].enabled, $"{name} is off under a panel");
            }
            Assert.IsTrue(_actions.Inventory.enabled, "I still toggles the inventory");
            Assert.IsTrue(_actions.Move.enabled, "movement is frozen by InputEnabled, not here");
            Assert.IsTrue(_asset.FindActionMap("UI").FindAction("Cancel").enabled, "Esc still closes panels");
            Assert.IsTrue(_asset.FindActionMap("UI").FindAction("Answer2").enabled, "key 2 still answers");
            CollectionAssert.AreEquivalent(PlayerActionGate.Gated, gate.Off);

            gate.Apply(_actions, new IGamePanel[0]);
            foreach (var name in PlayerActionGate.Gated)
            {
                Assert.IsTrue(_actions.Map[name].enabled, $"{name} is on again in play");
            }
            CollectionAssert.IsEmpty(gate.Off);
        }

        [Test]
        public void ApplyKeepsWhatAnOpenPanelNeedsAndLeavesOthersActionsAlone()
        {
            var gate = new PlayerActionGate();
            _actions.ClimbDown.Disable(); // off for another reason: the gate must not turn it on
            gate.Apply(_actions, new IGamePanel[] { new KeepingPanel("Interact") });
            Assert.IsTrue(_actions.Interact.enabled, "kept for the open panel");
            Assert.IsFalse(_actions.UseHeldTool.enabled);
            CollectionAssert.DoesNotContain(gate.Off, "ClimbDown", "it was already off");
            gate.Apply(_actions, new IGamePanel[0]);
            Assert.IsFalse(_actions.ClimbDown.enabled, "not turned on by the gate");
            Assert.IsTrue(_actions.UseHeldTool.enabled);
            gate.Apply(null, new IGamePanel[] { new Panel() }); // no player: nothing to do
        }

        private class Panel : IGamePanel
        {
            public bool Open => true;

            public void Attach(GameRunner runner, VisualElement container)
            {
            }

            public void Tick(float dt)
            {
            }

            public void Detach()
            {
            }
        }

        private sealed class KeepingPanel : Panel, IKeepsPlayerActions
        {
            public KeepingPanel(params string[] kept) => PlayerActionsWhileOpen = kept.ToList();

            public IReadOnlyCollection<string> PlayerActionsWhileOpen { get; }
        }
    }
}
