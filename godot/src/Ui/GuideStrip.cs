#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// guide.js <c>drawGuideStrip</c> (T-369): "GUIDE" and the stations' numbers or signs in the status panel, for when
    /// the task panel, which has them in its route list, is hidden.
    /// </summary>
    public partial class GuideStrip : HBoxContainer
    {
        private string _key = "";

        /// <summary>The hidden strip.</summary>
        public GuideStrip()
        {
            Name = "GuideStrip";
            Visible = false;
        }

        /// <summary>Show <paramref name="labels"/>; none hide the strip.</summary>
        public void Show(IReadOnlyList<GuideLabel> labels)
        {
            var key = string.Join("|", labels.Select(l => l.State + l.Text));
            if (key == _key)
            {
                return;
            }
            _key = key;
            Visible = labels.Count > 0;
            UiTheme.Clear(this);
            AddChild(UiTheme.Label("GUIDE", UiTheme.FontSmall, "text-muted", false));
            foreach (var label in labels.Where(l => l.State != "hidden"))
            {
                var badge = GuideBadge.Of(label.State);
                var text = UiTheme.Label(label.Text, UiTheme.FontSmall, badge.Text, false);
                text.AddThemeStyleboxOverride("normal",
                    UiTheme.Box(badge.Fill, 1, UiTheme.SpaceS, badge.Ring, label.State == "current" ? 3 : 1));
                AddChild(text);
            }
        }
    }
}
