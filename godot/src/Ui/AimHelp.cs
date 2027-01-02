#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// The crosshair in the middle of the view, and the prompt at the bottom, right of the middle: clear of the aimed object, the
    /// worker's feet and the messages (T-369, T-398; hud.js <c>drawCross</c>,
    /// <c>setPrompt</c>), drawn from <see cref="AimModel"/>. Never takes the mouse.
    /// </summary>
    public partial class AimHelp : Control
    {
        private const float MostWidth = 560, AloneWidth = 430; // of the prompt; longer texts wrap. In the headset it has room between the boards at the hands

        private const int Bar = 8; // on the left of an action's prompt, px

        private bool _alone;
        private readonly KeyLine _prompt = new KeyLine(UiTheme.FontBody + 1, true);

        /// <summary>The help, filling its parent, hidden until <see cref="Show(AimModel)"/>.</summary>
        public AimHelp()
        {
            Name = "AimHelp";
            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            Visible = false;
            Box.AnchorLeft = Box.AnchorRight = 0.5f;
            Box.AnchorTop = Box.AnchorBottom = 1;
            Box.OffsetTop = Box.OffsetBottom = -UiTheme.SpaceL;
            Box.GrowVertical = GrowDirection.Begin;
            Box.MouseFilter = MouseFilterEnum.Ignore;
            Box.Visible = false;
            Box.AddChild(_prompt);
            AddChild(Box);
            Resized += Fit;
        }

        /// <summary>The prompt's box.</summary>
        public PanelContainer Box { get; } = new PanelContainer { Name = "Prompt" };

        /// <summary>The prompt alone, in the middle of a board of its own (the headset aims with a ray, not with a crosshair).</summary>
        public void Alone()
        {
            _alone = true; // who owns the board says with Steady whether the prompt is seen
            Box.GrowHorizontal = GrowDirection.Both;
            Box.OffsetTop = Box.OffsetBottom = 0;
        }

        private AimModel _written = AimModel.Hidden; // in the box

        /// <summary>Alone on its board: whether the box is seen, and at least how large it is (T-572).</summary>
        public void Steady(bool shown, Vector2 least)
        {
            (Visible, Box.Visible) = (shown, shown);
            _prompt.Modulate = _prompt.Modulate with { A = Current.Active ? 1 : 0 }; // a box that has to stay says nothing that is no longer true
            UiTheme.AtLeast(Box, least);
        }

        /// <summary>What is shown now.</summary>
        public AimModel Current { get; private set; } = AimModel.Hidden;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(AimModel model)
        {
            var same = model.Prompt == _written.Prompt && model.Emphasised == _written.Emphasised;
            Current = model;
            if (!_alone)
            {
                (Visible, Box.Visible) = (model.Shown, model.Active);
            }
            if (same || _alone && !model.Active) // a box that has to stay keeps its size
            {
                return;
            }
            _written = model;
            _prompt.Show(KeyedText.Of(model.Prompt));
            // A bar as well as the fill, so colour is not the only sign of an action to take now.
            var style = Palette.StyleOf(model.ClassName);
            var box = UiTheme.Box(style.Fill ?? "panel", 1, UiTheme.SpaceM, Palette.EdgeOf(style), 2);
            if (model.Emphasised)
            {
                box.BorderWidthLeft = Bar;
                box.ContentMarginLeft = Bar + UiTheme.SpaceM;
            }
            Box.AddThemeStyleboxOverride("panel", box);
            Fit();
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_alone)
            {
                return;
            }
            var active = Current.Active;
            var size = active ? 34f : 24f;
            foreach (var (token, extra) in new[] { ("panel", 1.5f), (active ? "accent-held" : "text", 0f) }) // a dark rim on light ground
            {
                var colour = UiTheme.Token(token, 0.9);
                DrawCircle(Size / 2, (active ? 4 : 2) + extra, colour);
                foreach (var way in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
                {
                    DrawLine(Size / 2 + way * (size / 4 - extra), Size / 2 + way * (size / 2 + extra), colour, 3 + 2 * extra);
                }
            }
        }

        private void Fit()
        {
            if (IsInsideTree())
            {
                _prompt.Fit((_alone ? AloneWidth : Mathf.Min(MostWidth, Size.X / 2 - UiTheme.SpaceL)) - 2 * UiTheme.SpaceM - Bar);
            }
        }
    }
}
