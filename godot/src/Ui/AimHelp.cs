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
            _alone = true;
            Box.GrowHorizontal = GrowDirection.Both;
            Box.OffsetTop = Box.OffsetBottom = 0;
        }

        /// <summary>What is shown now.</summary>
        public AimModel Current { get; private set; } = AimModel.Hidden;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(AimModel model)
        {
            Visible = model.Shown;
            if (model.Prompt == Current.Prompt && model.Emphasised == Current.Emphasised)
            {
                Current = model;
                return;
            }
            Current = model;
            Box.Visible = model.Active;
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
