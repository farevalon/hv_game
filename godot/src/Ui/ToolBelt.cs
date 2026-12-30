#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// The carried tools as pictures to point at, for the headset's left hand (T-306): the desktop has the keys 1-9 for them. The
    /// tool in hand has the frame and a mark. Bottom right of its parent; it takes no input itself (<see cref="SlotAt"/>).
    /// </summary>
    public partial class ToolBelt : PanelContainer
    {
        private const float Picture = 52;
        private const int PerRow = 5;

        private readonly GridContainer _slots = new GridContainer { Columns = PerRow, MouseFilter = MouseFilterEnum.Ignore };
        private readonly Label _hint = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly List<PanelContainer> _boxes = new List<PanelContainer>();
        private List<string> _tools = new List<string>();
        private readonly HvGame.Xr.CarriedWatch _carried = new();
        private int? _aimed;

        /// <summary>The empty belt.</summary>
        public ToolBelt()
        {
            Name = "ToolBelt";
            (AnchorLeft, AnchorRight, AnchorTop, AnchorBottom) = (1, 1, 1, 1);
            (OffsetLeft, OffsetRight, OffsetTop, OffsetBottom) = (-HudPanel.Width, -UiTheme.SpaceM, -UiTheme.SpaceM, -UiTheme.SpaceM);
            GrowVertical = GrowDirection.Begin;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeStyleboxOverride("panel", UiTheme.Panel());
            _slots.AddThemeConstantOverride("h_separation", UiTheme.SpaceS);
            _slots.AddThemeConstantOverride("v_separation", UiTheme.SpaceS);
            var column = UiTheme.Column(UiTheme.SpaceS);
            column.AddChild(_hint);
            column.AddChild(_slots);
            AddChild(column);
        }

        /// <summary>Shows the tools of <paramref name="game"/>, with the one in slot <paramref name="aimed"/> (1-based, or null) marked.</summary>
        public void Show(Game game, int? aimed)
        {
            if (!_carried.Changed(game.Equipped, game.Held) && aimed == _aimed)
            {
                return;
            }
            _aimed = aimed;
            var tools = game.ToolSlots;
            var named = aimed is { } n && n <= tools.Count ? tools[n - 1] : null;
            _hint.Text = named != null ? game.Items[named].Label : tools.Count > 0 ? HeadsetText.Tools : HeadsetText.NoTools;
            if (!tools.SequenceEqual(_tools))
            {
                Fill(tools);
            }
            for (var i = 0; i < tools.Count; i++) // never made anew while pointed at: a new box has no place before the next layout
            {
                var (held, pointed) = (tools[i] == game.Held, i + 1 == aimed);
                _boxes[i].AddThemeStyleboxOverride("panel", UiTheme.Box(held ? "fill-info" : "field", 1, 3,
                    pointed ? "text" : held ? "fill-info" : "edge", pointed || held ? 3 : 1));
            }
        }

        private void Fill(IReadOnlyList<string> tools)
        {
            _tools = tools.ToList();
            _boxes.Clear();
            UiTheme.Clear(_slots);
            foreach (var id in _tools)
            {
                var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                var picture = new PictogramView(Picture);
                picture.Set(id);
                box.AddChild(picture);
                _slots.AddChild(box);
                _boxes.Add(box);
            }
        }

        /// <summary>The slot (1-based) at <paramref name="point"/> of the parent, or null.</summary>
        public int? SlotAt(Vector2 point)
        {
            var i = _boxes.FindIndex(b => b.GetGlobalRect().HasPoint(point));
            return i < 0 ? null : i + 1;
        }
    }
}
