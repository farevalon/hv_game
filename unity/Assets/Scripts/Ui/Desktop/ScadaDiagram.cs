#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// Draws the SCADA single-line diagram (<see cref="ScadaDrawing"/>) into its own box: in the full view and, in a panel of
    /// its own, on the kiosk's screen in the scene (T-418). Lines are vectors and texts are labels, so both stay sharp. It
    /// draws again only when the model, the blink or its size changes.
    /// </summary>
    internal sealed class ScadaDiagram : VisualElement
    {
        private readonly Label _ruler; // measures the texts
        private readonly VisualElement _texts;
        private IReadOnlyList<ScadaMark> _marks = Array.Empty<ScadaMark>();
        private ScadaModel? _model;
        private bool _bright, _choosing;
        private string _key = "";

        /// <summary>The empty diagram; it takes no input.</summary>
        public ScadaDiagram()
        {
            name = "scada-diagram";
            pickingMode = PickingMode.Ignore;
            style.overflow = Overflow.Hidden;
            _texts = Dt.Box().In(this);
            _texts.style.position = Position.Absolute;
            _texts.style.left = _texts.style.top = _texts.style.right = _texts.style.bottom = 0;
            _ruler = Line().In(this);
            _ruler.style.visibility = Visibility.Hidden;
            generateVisualContent += Paint;
            RegisterCallback<GeometryChangedEvent>(_ => Draw());
        }

        /// <summary>The marks drawn now.</summary>
        public IReadOnlyList<ScadaMark> Marks => _marks;

        /// <summary>How often it was drawn.</summary>
        public int Drawn { get; private set; }

        /// <summary>
        /// Shows <paramref name="model"/>; <paramref name="bright"/> is the blink's bright half, <paramref name="choosing"/>: no station is
        /// started. True if it draws again.
        /// </summary>
        public bool Show(ScadaModel model, bool bright, bool choosing = false)
        {
            var key = ScadaDrawing.KeyOf(model, bright, choosing);
            if (key == _key)
            {
                return false;
            }
            (_model, _bright, _choosing, _key) = (model, bright, choosing, key);
            Draw();
            return true;
        }

        private static Label Line()
        {
            var label = new Label { pickingMode = PickingMode.Ignore, enableRichText = false };
            // Set here and not in USS: the kiosk's screen is a panel of its own, without the game's style sheets.
            var s = label.style;
            s.position = Position.Absolute;
            s.whiteSpace = WhiteSpace.NoWrap;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            return label;
        }

        private void Draw()
        {
            var box = contentRect;
            if (_model == null || panel == null || !(box.width >= 1) || !(box.height >= 1))
            {
                return; // the first layout draws it
            }
            _marks = ScadaDrawing.Of(_model, box.width, box.height, _bright, Measure, _choosing);
            var used = 0;
            foreach (var mark in _marks)
            {
                if (mark.Kind == ScadaMarkKind.Text)
                {
                    var label = used < _texts.childCount ? (Label)_texts[used] : Line().In(_texts);
                    used++;
                    label.text = mark.Text;
                    label.style.left = (float)mark.X1;
                    label.style.top = (float)mark.Y1;
                    label.style.translate = new Translate(Length.Percent(mark.Align == ScadaAlign.Right ? -100 : 0), Length.Percent(-50));
                    label.style.fontSize = Size(mark.Width);
                    label.style.unityFontStyleAndWeight = mark.Bold ? FontStyle.Bold : FontStyle.Normal;
                    label.style.letterSpacing = mark.Bold ? BoldSpacing : 0;
                    label.style.color = InkOf(mark);
                }
            }
            while (_texts.childCount > used)
            {
                _texts.RemoveAt(_texts.childCount - 1);
            }
            Drawn++;
            MarkDirtyRepaint();
        }

        private double Measure(string text, double size, bool bold)
        {
            _ruler.style.fontSize = Size(size);
            _ruler.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            _ruler.style.letterSpacing = bold ? BoldSpacing : 0;
            // The style of this frame is not resolved yet: scale from the size the label has.
            var now = _ruler.resolvedStyle.fontSize;
            var width = _ruler.MeasureTextSize(text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined).x;
            return now > 0 ? width * Size(size) / now * (bold ? BoldWider : 1) : text.Length * size * 0.55;
        }

        private const float BoldSpacing = -5; // as .dt-bold
        private const double BoldWider = 1.06; // on the safe side, should the ruler still be regular

        private static float Size(double size) => Mathf.Max(1, (float)size);

        private static Color InkOf(ScadaMark mark) => PictogramView.InkOf(Palette.ScadaInk[mark.Ink]);

        private void Paint(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            foreach (var m in _marks)
            {
                if (m.Kind == ScadaMarkKind.Text)
                {
                    continue;
                }
                var ink = InkOf(m);
                var a = new Vector2((float)m.X1, (float)m.Y1);
                var b = new Vector2((float)m.X2, (float)m.Y2);
                var width = (float)m.Width;
                painter.fillColor = ink;
                painter.strokeColor = ink;
                painter.lineWidth = width;
                painter.BeginPath();
                switch (m.Kind)
                {
                    case ScadaMarkKind.Fill:
                    case ScadaMarkKind.Frame:
                        painter.MoveTo(a);
                        painter.LineTo(a + new Vector2(b.x, 0));
                        painter.LineTo(a + b);
                        painter.LineTo(a + new Vector2(0, b.y));
                        painter.ClosePath();
                        break;
                    case ScadaMarkKind.Line:
                        painter.MoveTo(a);
                        painter.LineTo(b);
                        break;
                    case ScadaMarkKind.Ring:
                        painter.Arc(a, b.x, 0, 360);
                        break;
                    case ScadaMarkKind.Arrow:
                        painter.MoveTo(a);
                        painter.LineTo(a + new Vector2(-b.x, -b.y));
                        painter.LineTo(a + new Vector2(b.x, -b.y));
                        painter.ClosePath();
                        break;
                }
                if (m.Kind == ScadaMarkKind.Fill || m.Kind == ScadaMarkKind.Arrow)
                {
                    painter.Fill();
                }
                else
                {
                    PictogramView.Stroke(painter, m.Dashed ? new[] { 2 * width, 2 * width } : null);
                }
            }
        }
    }
}
