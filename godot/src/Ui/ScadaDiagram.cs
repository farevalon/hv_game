#nullable enable

using System;
using Godot;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// Draws a <see cref="ScadaDrawing"/> into its own rectangle: the picture of the SCADA full view and, in a
    /// SubViewport, of the kiosk's screen in the scene. It redraws only when the model, the blink or its size changes.
    /// </summary>
    public partial class ScadaDiagram : Control
    {
        private readonly FontVariation _bold = new() { VariationEmbolden = 0.6f };
        private ScadaModel? _model;
        private bool _bright;
        private bool _choosing;
        private string _key = "";

        /// <summary>The colour shown for a "#RRGGBB" (the kiosk's screen is seen through the scene's tone mapping).</summary>
        public Func<string, Color> Ink { get; set; } = hex => UiTheme.Hex(hex);

        /// <summary>The smallest letters, pixels (T-531).</summary>
        public double LeastText { get; set; }

        /// <summary>The diagram; it takes no input.</summary>
        public ScadaDiagram()
        {
            Name = "ScadaDiagram";
            MouseFilter = MouseFilterEnum.Ignore;
            ClipContents = true;
        }

        /// <summary>Shows <paramref name="model"/>; <paramref name="bright"/> is the blink's bright half. True if it draws again.</summary>
        public bool Show(ScadaModel model, bool bright, bool choosing = false)
        {
            var key = ScadaDrawing.KeyOf(model, bright, choosing);
            if (key == _key)
            {
                return false;
            }
            (_model, _bright, _choosing, _key) = (model, bright, choosing, key);
            QueueRedraw();
            return true;
        }

        public override void _Draw()
        {
            if (_model == null || Size.X < 1 || Size.Y < 1) // drawn once before the layout; a resize redraws it
            {
                return;
            }
            var font = GetThemeDefaultFont();
            _bold.BaseFont = font;
            double Measure(string text, double size, bool bold) =>
                (bold ? _bold : font).GetStringSize(text, HorizontalAlignment.Left, -1, FontSize(size)).X;
            foreach (var m in ScadaDrawing.Of(_model, Size.X, Size.Y, _bright, Measure, _choosing, LeastText))
            {
                Paint(m, m.Bold ? _bold : font);
            }
        }

        /// <summary>Whole pixels, at least 1: the engine reports an error for text of size 0 in a very small view.</summary>
        private static int FontSize(double size) => Mathf.Max(1, (int)size);

        private void Paint(ScadaMark m, Font font)
        {
            var ink = Ink(Palette.ScadaInk[m.Ink]);
            Vector2 a = new((float)m.X1, (float)m.Y1), b = new((float)m.X2, (float)m.Y2);
            var width = (float)m.Width;
            switch (m.Kind)
            {
                case ScadaMarkKind.Fill:
                    DrawRect(new Rect2(a, b), ink);
                    break;
                case ScadaMarkKind.Frame:
                    DrawRect(new Rect2(a, b), ink, false, width);
                    break;
                case ScadaMarkKind.Line when m.Dashed:
                    DrawDashedLine(a, b, ink, width, 2 * width);
                    break;
                case ScadaMarkKind.Line:
                    DrawLine(a, b, ink, width);
                    break;
                case ScadaMarkKind.Ring when m.Dashed:
                    const int dashes = 10;
                    for (var i = 0; i < dashes; i++)
                    {
                        var from = Mathf.Tau * i / dashes;
                        DrawArc(a, b.X, from, from + Mathf.Tau * 0.5f / dashes, 5, ink, width, true);
                    }
                    break;
                case ScadaMarkKind.Ring:
                    DrawArc(a, b.X, 0, Mathf.Tau, 32, ink, width, true);
                    break;
                case ScadaMarkKind.Arrow:
                    DrawColoredPolygon(new[] { a, a + new Vector2(-b.X, -b.Y), a + new Vector2(b.X, -b.Y) }, ink);
                    break;
                case ScadaMarkKind.Text:
                    var size = FontSize(m.Width);
                    var left = m.Align == ScadaAlign.Right ? font.GetStringSize(m.Text, HorizontalAlignment.Left, -1, size).X : 0;
                    var baseline = (font.GetAscent(size) - font.GetDescent(size)) / 2; // centred on the point's height
                    DrawString(font, a + new Vector2(-left, baseline), m.Text, HorizontalAlignment.Left, -1, size, ink);
                    break;
            }
        }
    }
}
