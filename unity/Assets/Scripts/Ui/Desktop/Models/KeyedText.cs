#nullable enable

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace HvGame.Game
{
    /// <summary>
    /// An instruction of the rules, taken apart for display (T-398): the keys to press, drawn as key caps, and the text in one or
    /// two lines. The words are the rules' own; only the key in front ("E: ") moves into its cap. Pure.
    /// </summary>
    public sealed class KeyedText
    {
        private static readonly Regex Front = new Regex("^([A-Z])(?: or ([A-Z]))?: ", RegexOptions.CultureInvariant);

        // "Press I", "press C or E", "C or E climbs down", "(1-9 or the mouse wheel)"; never a letter such as "class E".
        private static readonly Regex Named = new Regex(
            @"(?<=\b[Pp]ress )[CEIX]\b|\b[CE](?= or [CE]\b)|(?<=\b[CE] or )[CE]\b|\b1-9\b", RegexOptions.CultureInvariant);

        private static readonly Regex Unit = new Regex(@"(?<=\d) (?=(?:kV|V|A|mm|m|K|°C|bar|kg|s)\b)", RegexOptions.CultureInvariant);

        private const string Dash = " — ";

        private KeyedText(IReadOnlyList<string> keys, string head, string detail)
        {
            Keys = keys;
            Head = head;
            Detail = detail;
        }

        /// <summary>Nothing.</summary>
        public static readonly KeyedText Empty = new KeyedText(Array.Empty<string>(), "", "");

        /// <summary>The keys, each once, in the order of the text.</summary>
        public IReadOnlyList<string> Keys { get; }

        /// <summary>What to do: the text up to the dash.</summary>
        public string Head { get; }

        /// <summary>The text after the dash (what it is for), or "".</summary>
        public string Detail { get; }

        /// <summary>Takes a prompt ("E: decide — Decide how to ...") or a hint ("Press I and equip: ...") apart.</summary>
        public static KeyedText Of(string text) => Of(text, Wording.InHeadset);

        /// <summary>The same with the controllers' buttons in a <paramref name="headset"/> (<see cref="Wording"/>).</summary>
        public static KeyedText Of(string text, bool headset)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Empty;
            }
            var keys = new List<string>();
            void Add(string key)
            {
                key = headset ? Wording.Cap(key) : key;
                if (key.Length > 0 && !keys.Contains(key))
                {
                    keys.Add(key);
                }
            }
            var front = Front.Match(text);
            if (front.Success)
            {
                Add(front.Groups[1].Value);
                Add(front.Groups[2].Value);
                text = text.Substring(front.Length);
            }
            else
            {
                foreach (Match match in Named.Matches(text))
                {
                    Add(match.Value);
                }
            }
            text = headset ? Wording.Headset(text) : text;
            var dash = text.IndexOf(Dash, StringComparison.Ordinal);
            return dash < 0 ? new KeyedText(keys, text, "") : new KeyedText(keys, text.Substring(0, dash), text.Substring(dash + Dash.Length));
        }

        /// <summary><paramref name="text"/> with a no-break space between a number and its unit, so that "24 kV" stays on one line.</summary>
        public static string KeepUnits(string text) => Unit.Replace(text, "\u00a0");
    }
}
