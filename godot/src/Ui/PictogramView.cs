#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// Draws a <see cref="Pictogram"/> in the 24 × 24 design grid of icons.js, scaled to the control's size, on a light
    /// tile; inactive items are drawn greyed, unsuitable ones get the vermillion diagonal strike (shape plus colour).
    /// Colours only from <see cref="Palette.Icon"/> and the palette tokens.
    /// </summary>
    public partial class PictogramView : Control
    {
        private Pictogram _pictogram = Pictograms.Fallback;
        private bool _unsafe;
        private bool _active = true;

        /// <summary>A pictogram of <paramref name="size"/> px.</summary>
        public PictogramView() : this(48) { }

        /// <summary>A pictogram of <paramref name="size"/> px.</summary>
        public PictogramView(float size)
        {
            CustomMinimumSize = new Vector2(size, size);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        /// <summary>Show the pictogram of item <paramref name="id"/>.</summary>
        public void Set(string? id, bool unsuitable = false, bool active = true)
        {
            _pictogram = Pictograms.For(id);
            _unsafe = unsuitable;
            _active = active;
            QueueRedraw();
        }

        private Color C(string key) => _active ? UiTheme.Hex(Palette.Icon[key]) : UiTheme.Hex(Palette.IconGrey, 0.6);

        public override void _Draw()
        {
            var s = Mathf.Min(Size.X, Size.Y) / 24f;
            Vector2 P(float x, float y) => new Vector2(x * s, y * s);
            Rect2 R(float x, float y, float w, float h) => new Rect2(P(x, y), new Vector2(w * s, h * s));
            var outline = _active ? UiTheme.Hex(Palette.IconOutline) : UiTheme.Hex(Palette.IconGrey);
            var main = C(_pictogram.Main);
            var accent = C(_pictogram.Accent);
            DrawRect(R(0, 0, 24, 24), UiTheme.Hex(Palette.Icon["silver"], _active ? 0.95 : 0.2));
            void Poly(Color fill, params Vector2[] points)
            {
                DrawColoredPolygon(points, fill);
                var closed = new Vector2[points.Length + 1];
                points.CopyTo(closed, 0);
                closed[^1] = points[0];
                DrawPolyline(closed, outline, 1.2f * s, true);
            }
            switch (_pictogram.Shape)
            {
                case PictogramShape.Jacket:
                    Poly(main, P(7, 4), P(17, 4), P(21, 9), P(18, 11), P(18, 21), P(6, 21), P(6, 11), P(3, 9));
                    DrawRect(R(6, 14, 12, 1.8f), accent);
                    DrawRect(R(6, 17.5f, 12, 1.8f), accent);
                    break;
                case PictogramShape.Helmet:
                case PictogramShape.FaceShield:
                    DrawCircle(P(12, 12), 7 * s, main);
                    DrawRect(R(3, 11, 18, 3), main);
                    DrawArc(P(12, 12), 7 * s, Mathf.Pi, Mathf.Tau, 16, outline, 1.2f * s, true);
                    if (_pictogram.Shape == PictogramShape.FaceShield)
                    {
                        Poly(accent, P(5.5f, 13), P(18.5f, 13), P(18, 19), P(12, 21.5f), P(6, 19));
                    }
                    break;
                case PictogramShape.Glove:
                    Poly(main, P(7, 20), P(7, 9), P(9, 4), P(11, 9), P(12, 3), P(14, 9), P(16, 4), P(17, 10), P(19, 8), P(17, 20));
                    DrawRect(R(7, 18, 10, 4), accent);
                    break;
                case PictogramShape.Boots:
                    Poly(main, P(7, 3), P(13, 3), P(13, 14), P(20, 16), P(20, 21), P(7, 21));
                    DrawRect(R(7, 19, 13, 2), accent);
                    break;
                case PictogramShape.Tools:
                    Poly(main, P(5, 18), P(14, 6), P(16, 8), P(7, 20));
                    DrawRect(R(14, 12, 4, 9), accent);
                    DrawRect(R(15, 3, 2, 9), main);
                    break;
                case PictogramShape.Tester:
                    Poly(main, P(8, 3), P(16, 3), P(16, 15), P(8, 15));
                    DrawRect(R(9.5f, 5, 5, 4), accent);
                    DrawLine(P(10, 15), P(8, 22), outline, 1.6f * s);
                    DrawLine(P(14, 15), P(16, 22), outline, 1.6f * s);
                    break;
                case PictogramShape.Camera:
                    Poly(main, P(4, 7), P(20, 7), P(20, 18), P(4, 18));
                    DrawCircle(P(12, 12.5f), 3.5f * s, accent);
                    break;
                case PictogramShape.Padlock:
                    DrawArc(P(12, 10), 4 * s, Mathf.Pi, Mathf.Tau, 12, outline, 2 * s, true);
                    Poly(main, P(6, 10), P(18, 10), P(18, 20), P(6, 20));
                    DrawRect(R(16, 14, 5, 7), accent);
                    break;
                case PictogramShape.Plate:
                    Poly(main, P(4, 8), P(20, 8), P(20, 16), P(4, 16));
                    DrawCircle(P(7, 12), 1.5f * s, accent);
                    DrawCircle(P(17, 12), 1.5f * s, accent);
                    break;
                case PictogramShape.Extinguisher:
                    Poly(main, P(8, 7), P(16, 7), P(16, 22), P(8, 22));
                    DrawRect(R(8, 11, 8, 4), accent);
                    DrawLine(P(12, 7), P(12, 3), outline, 1.8f * s);
                    DrawLine(P(12, 4), P(18, 3), outline, 1.6f * s);
                    break;
                case PictogramShape.Ladder:
                    DrawLine(P(8, 2), P(7, 22), main, 2.2f * s);
                    DrawLine(P(16, 2), P(17, 22), main, 2.2f * s);
                    for (var y = 5; y <= 19; y += 4)
                    {
                        DrawLine(P(7.6f, y), P(16.4f, y), accent, 1.6f * s);
                    }
                    break;
                case PictogramShape.Pole:
                    DrawLine(P(5, 20), P(19, 4), main, 2.6f * s);
                    DrawRect(R(16, 2, 5, 5), accent);
                    break;
                case PictogramShape.Earthing:
                    DrawPolyline(new[] { P(4, 6), P(10, 12), P(14, 10), P(20, 18) }, main, 2.2f * s, true);
                    DrawRect(R(2, 3, 5, 4), accent);
                    DrawRect(R(18, 17, 5, 4), accent);
                    break;
                default:
                    Poly(C("steel"), P(5, 5), P(19, 5), P(19, 19), P(5, 19));
                    break;
            }
            if (_pictogram.Mark.Length > 0)
            {
                var font = GetThemeDefaultFont();
                DrawString(font, P(9.5f, 18), _pictogram.Mark, HorizontalAlignment.Left, -1, Mathf.Max(8, (int)(6 * s)), outline);
            }
            if (_unsafe)
            {
                DrawLine(P(3.5f, 3.5f), P(20.5f, 20.5f), UiTheme.Token("text"), 4.6f * s);
                DrawLine(P(3.5f, 3.5f), P(20.5f, 20.5f), UiTheme.Token(Pictograms.StrikeToken), 2.6f * s);
            }
        }
    }
}
