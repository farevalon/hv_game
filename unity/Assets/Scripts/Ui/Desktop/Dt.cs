#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The parts the desktop version's panels are made of (T-418), styled by UI/Desktop/Desktop.uss: texts, keys, buttons and
    /// boxes. A colour is always the name of a token (<see cref="Palette.Light"/>), set as a USS class.
    /// </summary>
    internal static class Dt
    {
        /// <summary>Text sizes, as classes: 32, 21, 18, 15 and 14 at 1280 x 720.</summary>
        public const string Title = "dt-title", Lead = "dt-lead", Body = "dt-body", Read = "dt-read", Small = "dt-small";

        private const int HalfLineChars = 26; // of a control, beside its keys

        private static readonly string[] Tokens = Palette.Light.Keys.ToArray();

        /// <summary>A text in the colour of <paramref name="token"/>.</summary>
        public static Label Text(string text = "", string size = Body, string token = "text", bool bold = false, bool wrap = true)
        {
            var label = new Label(KeyedText.KeepUnits(text)) { pickingMode = PickingMode.Ignore, enableRichText = false };
            label.AddToClassList("dt-text");
            label.AddToClassList(size);
            label.EnableInClassList("dt-bold", bold);
            label.EnableInClassList("dt-nowrap", !wrap);
            Ink(label, token);
            return label;
        }

        /// <summary>Changes a text only when it is another one; an empty text takes no room.</summary>
        public static void Set(Label label, string text)
        {
            text = KeyedText.KeepUnits(text);
            if (label.text != text)
            {
                label.text = text;
            }
            Show(label, text.Length > 0);
        }

        /// <summary>A text with a view model's style class (<see cref="Palette.Styles"/>): the ink, and the fill if it has one.</summary>
        public static void Set(Label label, string text, string? classes)
        {
            Set(label, text);
            Style(label, classes);
        }

        /// <summary>Ink and fill of a view model's style class; one with a fill gets the room of a tag around its words.</summary>
        public static void Style(VisualElement element, string? classes)
        {
            var style = Palette.StyleOf(classes);
            Ink(element, style.Text);
            Fill(element, style.Fill);
            element.EnableInClassList("dt-tag", style.Fill != null);
        }

        /// <summary>The colour of the text.</summary>
        public static void Ink(VisualElement element, string token) => Token(element, "dt-ink-", token);

        /// <summary>The colour of the background, or none.</summary>
        public static void Fill(VisualElement element, string? token) => Token(element, "dt-fill-", token);

        /// <summary>The colour of the frame.</summary>
        public static void Edge(VisualElement element, string token) => Token(element, "dt-edge-", token);

        private static void Token(VisualElement element, string prefix, string? token)
        {
            if (token != null && element.ClassListContains(prefix + token))
            {
                return;
            }
            foreach (var name in Tokens)
            {
                element.EnableInClassList(prefix + name, name == token);
            }
        }

        /// <summary>Takes the element out of the layout, or puts it back.</summary>
        public static void Show(VisualElement element, bool shown)
        {
            var display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != display)
            {
                element.style.display = display;
            }
        }

        /// <summary>An element with <paramref name="classes"/> (separated by spaces) that lets the mouse through.</summary>
        public static VisualElement Box(string classes = "", string name = "")
        {
            var box = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            Classes(box, classes);
            return box;
        }

        /// <summary>Adds an element to <paramref name="parent"/> and returns it.</summary>
        public static T In<T>(this T child, VisualElement parent, string classes = "") where T : VisualElement
        {
            Classes(child, classes);
            parent.Add(child);
            return child;
        }

        private static void Classes(VisualElement element, string classes)
        {
            foreach (var name in classes.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                element.AddToClassList(name);
            }
        }

        /// <summary>A key as on the keyboard; outlined in lists.</summary>
        public static Label Key(string key, string size = Small, bool outline = false)
        {
            var cap = new Label(key) { pickingMode = PickingMode.Ignore, enableRichText = false };
            Classes(cap, $"dt-key {size}");
            cap.EnableInClassList("dt-key--outline", outline);
            return cap;
        }

        /// <summary>A button at least 44 high.</summary>
        public static Button Button(string name, string text, Action pressed, bool primary = false)
        {
            var button = new Button(pressed) { name = name, text = text, enableRichText = false };
            button.ClearClassList(); // the look is ours alone
            button.AddToClassList("dt-button");
            button.EnableInClassList("dt-button--primary", primary);
            return button;
        }

        /// <summary>A part with its heading, set apart by a bar in <paramref name="accent"/>; its <paramref name="lines"/> name the keys or buttons of the device in use.</summary>
        public static VisualElement Section(string heading, IEnumerable<string> lines, string accent = "accent-held")
        {
            var card = Box("dt-card");
            Edge(card, accent);
            Text(heading, Small, "accent-held", bold: true).In(card);
            foreach (var line in lines)
            {
                Text(Wording.Of(line)).In(card);
            }
            return card;
        }

        /// <summary>The controls as key caps and what they do.</summary>
        public static VisualElement Controls()
        {
            var list = Box(name: "controls");
            Text("Controls", Body, "accent-held", bold: true).In(list, "dt-gap");
            var lines = Box("dt-flow").In(list);
            foreach (var control in Wording.Controls)
            {
                // Short ones two in a line: the zones below them show without scrolling at 1280 x 720.
                var row = Box(control.Text.Length <= HalfLineChars ? "dt-row dt-control dt-control--half" : "dt-row dt-control dt-control--line").In(lines);
                foreach (var key in control.Keys)
                {
                    Key(key, Small, outline: true).In(row);
                }
                Text(control.Text, Small).In(row, "dt-grow");
            }
            return list;
        }

        /// <summary>The distance meter's legend (<see cref="HowToPlay.Zones"/>).</summary>
        public static VisualElement ZoneLegend()
        {
            var legend = Box("dt-gap--m", "zone-legend");
            Text(Wording.Of(HowToPlay.ZonesHeading), Small).In(legend, "dt-gap");
            foreach (var zone in HowToPlay.Zones)
            {
                var row = Box("dt-row dt-row--top dt-control").In(legend);
                var label = Text(zone.Label, Small, wrap: false).In(row);
                label.style.width = 192;
                Style(label, zone.ClassName);
                label.AddToClassList("dt-tag"); // also the one without a fill: the words line up
                Text(zone.Meaning, Small).In(row, "dt-grow").style.marginLeft = 8;
            }
            return legend;
        }
    }

    /// <summary>An instruction with its keys as caps in front of the words (<see cref="KeyedText"/>).</summary>
    internal sealed class KeyLine : VisualElement
    {
        private readonly VisualElement _caps = Dt.Box("dt-row dt-fixed");
        private readonly VisualElement _words;
        private readonly string _size;
        private string _keys = "";

        /// <summary>An empty line; its words have <paramref name="size"/>.</summary>
        public KeyLine(string size, bool bold)
        {
            _size = size;
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-row");
            AddToClassList("dt-row--top");
            Add(_caps);
            _words = Dt.Box().In(this);
            _words.style.flexShrink = 1;
            Head = Dt.Text("", size, bold: bold).In(_words);
            Detail = Dt.Text("", Dt.Read).In(_words);
        }

        /// <summary>
        /// The caps and the words together are at most so wide, panel units. Needed in a box that is only as wide as its text: its most alone gives words that fit
        /// in it without the caps, but not beside them, two lines and the height of one (T-552).
        /// </summary>
        public void Within(float units)
        {
            var caps = 0f;
            _words.style.maxWidth = units;
            _caps.RegisterCallback<GeometryChangedEvent>(e => // in the same picture (T-518)
            {
                if (Math.Abs(e.newRect.width - caps) >= TaskScroll.Still) // not for the rounding of its edges, which changes with the width of the box
                {
                    caps = e.newRect.width;
                    _words.style.maxWidth = units - caps;
                }
            });
        }

        /// <summary>What to do.</summary>
        public Label Head { get; }

        /// <summary>What it is for.</summary>
        public Label Detail { get; }

        /// <summary>The keys shown.</summary>
        public string Keys => _keys;

        /// <summary>Shows <paramref name="text"/>.</summary>
        public void Show(KeyedText text)
        {
            Dt.Set(Head, text.Head);
            Dt.Set(Detail, text.Detail);
            var keys = string.Join("|", text.Keys);
            if (keys == _keys)
            {
                return;
            }
            _keys = keys;
            _caps.Clear();
            foreach (var key in text.Keys)
            {
                Dt.Key(key, _size).In(_caps);
            }
        }
    }
}
