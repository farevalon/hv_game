#nullable enable

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace HvGame.Ui
{
    /// <summary>The headset's tool belt in words.</summary>
    public static class ToolBeltText
    {
        /// <summary>Above the pictures, and with none.</summary>
        public const string Hint = "Tools: point at one and press the trigger", Empty = "No tools: press X and take some";
    }

    /// <summary>
    /// The one place that turns the desktop's keys in the game's texts into the buttons of the headset's controllers (T-306).
    /// The rules and the pool write "press I" for every device; a panel passes each text through <see cref="Of"/> once, when
    /// it shows it. On the desktop nothing changes. The buttons are those of <c>XrControls</c>. Pure.
    /// </summary>
    public static class Wording
    {
        // In one pass and never twice: the desktop's X (use the tool) is the grip, the headset's X (inventory) is the desktop's I.
        private static readonly Regex Keys = new Regex(
            @"^(?<front>[EXT])(?: or (?<or>C))?(?=: )" +
            @"|(?<press>\b[Pp]ress )(?<key>[CEIX])\b(?: or (?<or>[CE])\b)?" +
            @"|\b(?<front>[CE]) or (?<or>[CE])(?= climbs\b)" +
            @"|\b(?<front>X)(?= (?:uses|saves)\b)" +
            @"|\b(?<key>Q)(?=: next\b)" +
            @"|(?<=\()(?<key>[IT])(?=\))" +
            @"|\b(?<tools>1-9 or the mouse wheel|1-9 / wheel / Q)\b" +
            @"|\b(?<key>I) or Esc\b(?<back>)" +
            @"|\b(?<only>Esc or E|E or Esc)\b" +
            @"|(?<gone> \(M\)| \(full screen\)| \(keys 1-[^)]*\))" +
            @"|^(?<click>click)(?= to equip)" +
            @"|(?<answer>^Press 1-4 or click an answer)" +
            @"|(?<=\btask panel )(?<hand>on the left)\b" +
            @"|(?<=\b[Dd]istance meter(?:, | \())(?<hand>top right)\b",
            RegexOptions.CultureInvariant);

        private static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
        {
            ["E"] = "the trigger", ["X"] = "the grip", ["I"] = "X", ["C"] = "B", ["Q"] = "A", ["1-9"] = "A", ["T"] = "Y", ["Esc"] = "B",
        };

        private static readonly IReadOnlyDictionary<string, string> Caps = new Dictionary<string, string>
        {
            ["E"] = "Trigger", ["X"] = "Grip", ["I"] = "X", ["C"] = "B", ["Q"] = "A", ["1-9"] = "A", ["T"] = "Y", ["Esc"] = "B",
        };

        /// <summary>True in a headset; <c>UiRoot.UseHeadset</c> sets it, nothing on the desktop does.</summary>
        public static bool InHeadset { get; set; }

        /// <summary><paramref name="text"/> for the device in use.</summary>
        public static string Of(string text) => InHeadset ? Headset(text) : text;

        /// <summary>The cap of the desktop's <paramref name="key"/> ("I", "1-9") in a headset.</summary>
        public static string Cap(string key) => Caps.TryGetValue(key, out var cap) ? cap : key;

        /// <summary>The controls list for the device in use.</summary>
        public static IReadOnlyList<ControlLine> Controls => InHeadset ? HeadsetControls : HowToPlay.Controls;

        /// <summary>
        /// <paramref name="text"/> with the controllers' buttons. <paramref name="name"/> replaces the buttons' names (tests).
        /// </summary>
        public static string Headset(string text, Func<string, string>? name = null)
        {
            name ??= key => Names[key];
            return Keys.Replace(text, m =>
            {
                string Or() => m.Groups["or"].Success ? $" or {name(m.Groups["or"].Value)}" : "";
                if (m.Groups["front"].Success)
                {
                    var first = name(m.Groups["front"].Value);
                    return char.ToUpperInvariant(first[0]) + first.Substring(1) + Or();
                }
                if (m.Groups["key"].Success)
                {
                    return m.Groups["press"].Value + name(m.Groups["key"].Value) + Or() + (m.Groups["back"].Success ? $" or {name("Esc")}" : "");
                }
                return m.Groups["tools"].Success ? name("1-9")
                    : m.Groups["only"].Success ? name("Esc")
                    : m.Groups["click"].Success ? $"point and press {name("E")}"
                    : m.Groups["answer"].Success ? $"Point at an answer and press {name("E")}"
                    : m.Groups["hand"].Success ? "on your left hand"
                    : "";
            });
        }

        /// <summary>The controls in a headset (the table of docs/godot-v3-vr.md).</summary>
        public static readonly IReadOnlyList<ControlLine> HeadsetControls = new[]
        {
            new ControlLine("aim with the ray of the right hand; act on it, answer, climb, or choose on a panel", "Trigger"),
            new ControlLine("use the tool in hand", "Grip"),
            new ControlLine("next tool, or point at a tool on the left hand's panel and press the trigger", "A"),
            new ControlLine("climb down a ladder; go back from a panel", "B"),
            new ControlLine("inventory (PPE and tools)", "X"),
            new ControlLine("task panel on the left hand", "Y"),
            new ControlLine("pause", "Menu"),
            new ControlLine("walk in your room, or push the left stick forward and let go: you jump to the ring", "Left stick"),
            new ControlLine("turn left or right; on a panel, scroll up or down", "Right stick"),
        };
    }
}
