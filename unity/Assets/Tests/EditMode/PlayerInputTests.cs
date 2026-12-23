using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HvGame.Tests
{
    /// <summary>
    /// T-89: all input comes from one actions asset, the project-wide <c>Assets/Input/HvGame.inputactions</c>; every
    /// Player action is bound on keyboard/mouse; no two Player actions share a control (no key collisions).
    /// </summary>
    public class PlayerInputTests
    {
        private const string AssetPath = "Assets/Input/HvGame.inputactions";

        private static InputActionAsset Asset => AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);

        [Test]
        public void TheOneAssetIsTheProjectWideActions()
        {
            Assert.IsNotNull(Asset, AssetPath);
            Assert.AreSame(Asset, InputSystem.actions, "the project-wide actions must be " + AssetPath);
            var all = AssetDatabase.FindAssets("t:InputActionAsset", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            CollectionAssert.AreEqual(new[] { AssetPath }, all, "exactly one actions asset");
        }

        [Test]
        public void PlayerMapHasEveryActionAndKeepsTheUiMap()
        {
            var actions = new PlayerActions(Asset);
            CollectionAssert.AreEquivalent(PlayerActions.Names, actions.Map.actions.Select(a => a.name).ToArray());
            Assert.IsNotNull(Asset.FindActionMap("UI"), "UI Toolkit's UI map stays in the asset");
        }

        [Test]
        public void EveryPlayerActionHasAKeyboardOrMouseBinding()
        {
            foreach (var action in Asset.FindActionMap(PlayerActions.MapName, true).actions)
            {
                Assert.IsTrue(action.bindings.Any(b => !b.isComposite && IsKeyboardOrMouse(b.path)),
                    $"{action.name} has no keyboard/mouse binding");
            }
        }

        [Test]
        public void NoTwoPlayerActionsShareAControl()
        {
            var owner = new Dictionary<string, string>();
            foreach (var binding in Asset.FindActionMap(PlayerActions.MapName, true).bindings)
            {
                if (binding.isComposite)
                {
                    continue;
                }
                var path = binding.path.ToLowerInvariant();
                if (owner.TryGetValue(path, out var other) && other != binding.action)
                {
                    Assert.Fail($"{binding.path} is bound to both {other} and {binding.action}");
                }
                owner[path] = binding.action;
            }
            Assert.That(owner.Keys.Count(IsKeyboardOrMouse), Is.GreaterThan(PlayerActions.Names.Count));
        }

        [TestCase("Interact", "<Keyboard>/e")]
        [TestCase("UseHeldTool", "<Keyboard>/x")]
        [TestCase("Inventory", "<Keyboard>/i")]
        [TestCase("NextTool", "<Keyboard>/q")]
        [TestCase("ToggleView", "<Keyboard>/v")]
        [TestCase("ToggleTaskPanel", "<Keyboard>/t")]
        [TestCase("ClimbDown", "<Keyboard>/c")]
        [TestCase("Pause", "<Keyboard>/escape")]
        [TestCase("SelectSlot1", "<Keyboard>/1")]
        [TestCase("SelectSlot9", "<Keyboard>/9")]
        [TestCase("CycleTool", "<Mouse>/scroll/y")]
        [TestCase("Look", "<Mouse>/delta")]
        public void KeysAreVersionOnes(string action, string path)
        {
            var bindings = Asset.FindActionMap(PlayerActions.MapName, true)[action].bindings;
            Assert.IsTrue(bindings.Any(b => b.path == path), $"{action} should be on {path}");
        }

        [Test]
        public void MoveHasWasdAndArrowsAndAStick()
        {
            var paths = Asset.FindActionMap(PlayerActions.MapName, true)["Move"].bindings.Select(b => b.path).ToArray();
            foreach (var key in new[] { "w", "a", "s", "d", "upArrow", "downArrow", "leftArrow", "rightArrow" })
            {
                CollectionAssert.Contains(paths, "<Keyboard>/" + key);
            }
            CollectionAssert.Contains(paths, "<Gamepad>/leftStick");
        }

        [Test]
        public void NoScriptReadsDevicesDirectly()
        {
            var scripts = Path.Combine(Application.dataPath, "Scripts");
            foreach (var file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(file);
                foreach (var raw in new[] { "Keyboard.current", "Mouse.current", "Gamepad.current", "Input.GetKey" })
                {
                    StringAssert.DoesNotContain(raw, text, $"{file} reads a device directly; use an action");
                }
            }
        }

        private static bool IsKeyboardOrMouse(string path) =>
            path.StartsWith("<keyboard>", System.StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("<mouse>", System.StringComparison.OrdinalIgnoreCase);
    }
}
