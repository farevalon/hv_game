#nullable enable

using System;
using System.Linq;
using Godot;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// The thermographic camera's live viewfinder (C12; hud.js <c>drawViewfinder</c>, thermal.js): the heat map in the
    /// iron palette with the spot meter, the phase tags, the readout row and the colour scale, at the right edge over the
    /// message line (v1 centres it there; here the status panel above is taller). Draws <see cref="ViewfinderModel"/>.
    /// </summary>
    public partial class ViewfinderPanel : Control
    {
        /// <summary>Height as a fraction of the view (hud.js:152).</summary>
        private const float HeightShare = 0.34f;

        private const float AboveMessages = 130;

        private const float Frame = 5; // of the panels' light gray, around the dark picture (T-453)

        /// <summary>The viewfinder fills its parent: the headset shows it at the camera in the hand.</summary>
        public bool Alone { get; set; }

        private ImageTexture? _scale;
        private ImageTexture? _heat;
        private ViewfinderView? _view;
        private bool _differences;
        private (Texture2D Picture, bool Veiled)? _site;
        private ImageTexture? _joints;

        /// <summary>The panel, hidden until <see cref="Show(ViewfinderView, bool)"/> gets a view.</summary>
        public ViewfinderPanel()
        {
            Name = "Viewfinder";
            MouseFilter = MouseFilterEnum.Ignore;
            Visible = false;
            var frame = new Panel { Name = "Frame", MouseFilter = MouseFilterEnum.Ignore };
            frame.AddThemeStyleboxOverride("panel", UiTheme.Frame("panel", (int)Frame));
            frame.SetAnchorsPreset(LayoutPreset.FullRect);
            (frame.OffsetLeft, frame.OffsetTop, frame.OffsetRight, frame.OffsetBottom) = (-Frame, -Frame, Frame, Frame);
            AddChild(frame);
        }

        /// <summary>Shows <paramref name="view"/>, or hides the viewfinder for null; <paramref name="differences"/>: without temperatures (<see cref="ViewfinderModel.OnlyDifferences"/>); <paramref name="site"/>: the picture
        /// of the whole site (T-444), without which the joints lie on an even background.</summary>
        public void Show(ViewfinderView? view, bool differences = false, (Texture2D Picture, bool Veiled)? site = null)
        {
            _site = site;
            _differences = differences;
            _view = view;
            Visible = view != null;
            if (view == null)
            {
                return;
            }
            var parent = GetParentAreaSize();
            var height = Math.Max(1, Alone ? parent.Y - 2 * Frame : parent.Y * HeightShare);
            Size = new Vector2(height * ViewfinderModel.Width / ViewfinderModel.Height, height);
            Position = Alone ? (parent - Size) / 2 : new Vector2(parent.X - Size.X - UiTheme.SpaceM - Frame, Math.Max(Frame, parent.Y - AboveMessages - height));
            var (w, h) = ViewfinderModel.Cells;
            if (site == null)
            {
                Paint(ref _heat, Image.CreateFromData(w, h, false, Image.Format.Rgb8, ViewfinderModel.HeatMap(view)));
            }
            else if (ViewfinderModel.ShowsJoint(view))
            {
                Paint(ref _joints, Image.CreateFromData(w, h, false, Image.Format.Rgba8, ViewfinderModel.Joints(view)));
            }
            QueueRedraw();
        }

        private static void Paint(ref ImageTexture? texture, Image image)
        {
            if (texture == null)
            {
                texture = ImageTexture.CreateFromImage(image);
            }
            else
            {
                texture.Update(image);
            }
            image.Dispose();
        }

        public override void _Draw()
        {
            if (_view == null || (_site == null && _heat == null))
            {
                return;
            }
            var font = GetThemeDefaultFont();
            double Measure(string text, double px) => font.GetStringSize(text, HorizontalAlignment.Left, -1, (int)px).X;
            const int w = ViewfinderModel.Width, h = ViewfinderModel.Height;
            float imageW = ViewfinderModel.ImageWidth;
            var k = Size.Y / h;
            DrawSetTransform(Vector2.Zero, 0, new Vector2(k, k)); // canvas pixels of hud.js from here on
            DrawRect(new Rect2(0, 0, w, h), UiTheme.Token("panel"));
            DrawTextureRect(_site?.Picture ?? _heat, new Rect2(0, 0, imageW, h), false);
            var veiled = _site?.Veiled == true;
            var measures = _site == null || (!veiled && ViewfinderModel.ShowsJoint(_view)); // not before the veil has gone
            if (_site != null && measures)
            {
                DrawTextureRect(_joints, new Rect2(0, 0, imageW, h), false);
            }
            if (measures)
            {
                DrawRect(new Rect2(imageW / 2 - 14, h / 2f - 14, 28, 28), UiTheme.Token("text", 0.8), false, 2); // spot meter
            }
            var lines = !measures ? ViewfinderModel.SiteLines(_view, veiled)
                : _differences ? ViewfinderModel.Differences(_view, Measure) : ViewfinderModel.Lines(_view, Measure);
            if (lines.Any(l => l.Row))
            {
                DrawRect(new Rect2(0, h - 36 - Thermal.ReadoutFontPx - 4, imageW, Thermal.ReadoutFontPx + 10), UiTheme.Token("panel", 0.6));
            }
            _scale ??= ColourScale();
            DrawTextureRect(_scale, new Rect2(imageW + 8, 30, 16, h - 60), false);
            foreach (var line in lines)
            {
                var words = Wording.Of(line.Text);
                var x = line.Centred ? line.X - Measure(words, line.Px) / 2 : line.X;
                var at = new Vector2((float)x, (float)line.Y);
                DrawStringOutline(font, at, words, HorizontalAlignment.Left, -1, line.Px, 4, UiTheme.Token("panel")); // legible on any heat
                DrawString(font, at, words, HorizontalAlignment.Left, -1, line.Px, UiTheme.Token(line.Token));
            }
        }

        /// <summary>The colour scale, hottest at the top.</summary>
        private static ImageTexture ColourScale()
        {
            var rgb = new byte[256 * 3];
            for (var y = 0; y < 256; y++)
            {
                ViewfinderModel.ColourAt(1 - y / 255.0).CopyTo(rgb, y * 3);
            }
            return ImageTexture.CreateFromImage(Image.CreateFromData(1, 256, false, Image.Format.Rgb8, rgb));
        }
    }
}
