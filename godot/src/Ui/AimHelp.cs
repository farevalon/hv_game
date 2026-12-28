#nullable enable

using System;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// The crosshair in the middle of the view and the prompt below it (T-369; hud.js <c>drawCross</c>,
    /// <c>setPrompt</c>), drawn from <see cref="AimModel"/>. Never takes the mouse.
    /// </summary>
    public partial class AimHelp : Control
    {
        private const float PromptAt = 0.56f; // of the height, just below the crosshair
        private const float PromptShare = 0.44f; // of the width at most (longer texts wrap): clear of the viewfinder on the right

        private readonly Label _prompt = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly CenterContainer _row = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };

        /// <summary>The help, filling its parent, hidden until <see cref="Show(AimModel)"/>.</summary>
        public AimHelp()
        {
            Name = "AimHelp";
            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            Visible = false;
            _row.AnchorRight = 1;
            _row.AnchorTop = _row.AnchorBottom = PromptAt;
            _prompt.MouseFilter = MouseFilterEnum.Ignore;
            _prompt.HorizontalAlignment = HorizontalAlignment.Center;
            _prompt.Visible = false;
            _row.AddChild(_prompt);
            AddChild(_row);
            Resized += () => Fit();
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
            _prompt.Visible = model.Active;
            _prompt.Text = model.Prompt;
            UiTheme.Style(_prompt, model.ClassName);
            if (model.Emphasised)
            {
                // A frame as well as the fill, so colour is not the only sign of an action to take now.
                _prompt.AddThemeStyleboxOverride("normal", UiTheme.Box("fill-info", Palette.FillAlpha, UiTheme.SpaceS, "text", 2));
            }
            Fit();
            QueueRedraw();
        }

        public override void _Draw()
        {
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
            var width = _prompt.GetThemeFont("font").GetStringSize(_prompt.Text, HorizontalAlignment.Left, -1, UiTheme.FontBody).X;
            var most = Math.Max(1, Size.X * PromptShare);
            var wraps = width > most;
            _prompt.AutowrapMode = wraps ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off;
            _prompt.CustomMinimumSize = new Vector2(wraps ? most : 0, 0);
        }
    }
}
