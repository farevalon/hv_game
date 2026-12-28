#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>An instruction with its keys as caps in front of the words (T-398; <see cref="KeyedText"/>): the prompt, the task panel's action.</summary>
    public partial class KeyLine : HBoxContainer
    {
        private readonly HBoxContainer _caps = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkBegin };
        private readonly int _size;
        private string _keys = "";

        /// <summary>For Godot only.</summary>
        public KeyLine() : this(UiTheme.FontBody, false) { }

        /// <summary>An empty line with texts of <paramref name="size"/>, the head bold or not.</summary>
        public KeyLine(int size, bool bold)
        {
            _size = size;
            MouseFilter = MouseFilterEnum.Ignore;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddThemeConstantOverride("separation", UiTheme.SpaceS + 2);
            _caps.AddThemeConstantOverride("separation", 4);
            _caps.Visible = false;
            Head = UiTheme.Label("", size);
            if (bold)
            {
                UiTheme.Bold(Head);
            }
            Detail = UiTheme.Label("", UiTheme.FontRead);
            var words = UiTheme.Column(0);
            foreach (var label in new[] { Head, Detail })
            {
                label.MouseFilter = MouseFilterEnum.Ignore;
                label.Visible = false;
                words.AddChild(label);
            }
            AddChild(_caps);
            AddChild(words);
        }

        /// <summary>What to do.</summary>
        public Label Head { get; }

        /// <summary>What it is for.</summary>
        public Label Detail { get; }

        /// <summary>The key caps.</summary>
        public Control Caps => _caps;

        /// <summary>Shows <paramref name="text"/>; the caps are made anew only for other keys.</summary>
        public void Show(KeyedText text)
        {
            Set(Head, text.Head);
            Set(Detail, text.Detail);
            var keys = string.Join("|", text.Keys);
            if (keys == _keys)
            {
                return;
            }
            _keys = keys;
            UiTheme.Clear(_caps);
            foreach (var key in text.Keys)
            {
                _caps.AddChild(UiTheme.KeyCap(key, _size));
            }
            _caps.Visible = text.Keys.Count > 0;
        }

        /// <summary>Makes the line as wide as its texts, at most <paramref name="most"/> with the caps.</summary>
        public void Fit(float most)
        {
            var left = most - (_caps.Visible ? _caps.GetCombinedMinimumSize().X + UiTheme.SpaceS + 2 : 0);
            UiTheme.FitWidth(Head, left);
            UiTheme.FitWidth(Detail, left);
        }

        private static void Set(Label label, string text)
        {
            text = KeyedText.KeepUnits(text);
            if (label.Text != text)
            {
                label.Text = text;
                label.Visible = text.Length > 0;
            }
        }
    }
}
