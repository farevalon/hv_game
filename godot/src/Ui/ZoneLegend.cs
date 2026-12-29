#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>The distance meter's legend on the start and the pause screen (T-370; <see cref="HowToPlay.Zones"/>).</summary>
    public partial class ZoneLegend : VBoxContainer
    {
        /// <summary>The legend.</summary>
        public ZoneLegend()
        {
            Name = "ZoneLegend";
            AddChild(UiTheme.Label(Wording.Of(HowToPlay.ZonesHeading), UiTheme.FontSmall));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            grid.AddThemeConstantOverride("v_separation", 2);
            foreach (var zone in HowToPlay.Zones)
            {
                var label = UiTheme.Label(zone.Label, UiTheme.FontSmall, "text", false);
                UiTheme.Style(label, zone.ClassName);
                label.AddThemeStyleboxOverride("normal", UiTheme.Tag(Palette.StyleOf(zone.ClassName).Fill)); // also without a fill: the words line up
                grid.AddChild(label);
                var meaning = UiTheme.Label(zone.Meaning, UiTheme.FontSmall);
                meaning.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                grid.AddChild(meaning);
            }
            AddChild(grid);
        }
    }
}
