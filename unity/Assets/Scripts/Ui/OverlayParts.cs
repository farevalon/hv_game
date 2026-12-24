#nullable enable

using System;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// Building blocks of the overlay panels (T-96: pause, summary, report): the shared frame of
    /// UI/Overlay/Overlay.uss (full-screen root, backdrop, opaque card), labels and buttons with their USS classes.
    /// Display only.
    /// </summary>
    internal static class OverlayParts
    {
        /// <summary>A hidden overlay root named <c>{prefix}-root</c> with its backdrop and a card <c>{prefix}-card</c>.</summary>
        public static VisualElement Frame(string prefix, out VisualElement card)
        {
            var root = new VisualElement { name = $"{prefix}-root" };
            root.AddToClassList("overlay");
            var backdrop = new VisualElement { name = $"{prefix}-backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("overlay-backdrop");
            root.Add(backdrop);
            card = new VisualElement { name = $"{prefix}-card" };
            card.AddToClassList("overlay-card");
            card.AddToClassList($"{prefix}-card");
            root.Add(card);
            root.style.display = DisplayStyle.None;
            return root;
        }

        /// <summary>A label with <paramref name="className"/>, added to <paramref name="parent"/>.</summary>
        public static Label Text(VisualElement parent, string name, string className, string text = "")
        {
            var label = new Label(text) { name = name };
            label.AddToClassList(className);
            parent.Add(label);
            return label;
        }

        /// <summary>An overlay button, added to <paramref name="parent"/>.</summary>
        public static Button Button(VisualElement parent, string name, string text, Action onClick)
        {
            var button = new Button(onClick) { name = name, text = text };
            button.AddToClassList("overlay-button");
            parent.Add(button);
            return button;
        }

        /// <summary>A row container with <paramref name="className"/>, added to <paramref name="parent"/>.</summary>
        public static VisualElement Box(VisualElement parent, string name, string className)
        {
            var box = new VisualElement { name = name };
            box.AddToClassList(className);
            parent.Add(box);
            return box;
        }

        /// <summary>Shows or hides <paramref name="element"/>.</summary>
        public static void Show(VisualElement? element, bool visible)
        {
            if (element != null)
            {
                element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }
}
