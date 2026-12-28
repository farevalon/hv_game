#nullable enable

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The picture of a tool or a piece of PPE (<see cref="Pictograms"/>), painted as vectors at the size it has on the screen,
    /// so that it is sharp in every window (T-418).
    /// </summary>
    internal sealed class PictogramView : VisualElement
    {
        private IReadOnlyList<PictureShape> _shapes = new List<PictureShape>();

        /// <summary>A square of <paramref name="size"/> units; empty until <see cref="Show"/>.</summary>
        public PictogramView(float size)
        {
            pickingMode = PickingMode.Ignore;
            style.width = style.height = size;
            style.flexShrink = 0;
            generateVisualContent += Paint;
        }

        /// <summary>The item shown.</summary>
        public string? Item { get; private set; }

        /// <summary>Shows item <paramref name="id"/>, with the strike if <paramref name="unsuitable"/>; returns itself.</summary>
        public PictogramView Show(string? id, bool unsuitable = false)
        {
            Item = id;
            var shapes = PictureShapes.Of(id, unsuitable);
            if (!ReferenceEquals(shapes, _shapes))
            {
                _shapes = shapes;
                MarkDirtyRepaint();
            }
            return this;
        }

        private void Paint(MeshGenerationContext context)
        {
            var scale = contentRect.width / Pictograms.Grid;
            if (!(scale > 0))
            {
                return;
            }
            Vector2 At((double X, double Y) p) => new Vector2((float)p.X * scale, (float)p.Y * scale);
            var painter = context.painter2D;
            painter.lineJoin = LineJoin.Round;
            foreach (var shape in _shapes)
            {
                painter.BeginPath();
                foreach (var step in shape.Steps)
                {
                    switch (step.Kind)
                    {
                        case PictureStepKind.Move:
                            painter.MoveTo(At(step.End));
                            break;
                        case PictureStepKind.Line:
                            painter.LineTo(At(step.End));
                            break;
                        case PictureStepKind.Quadratic:
                            painter.QuadraticCurveTo(At(step.First), At(step.End));
                            break;
                        case PictureStepKind.Cubic:
                            painter.BezierCurveTo(At(step.First), At(step.Second), At(step.End));
                            break;
                        default:
                            painter.ClosePath();
                            break;
                    }
                }
                if (shape.Fill != null)
                {
                    painter.fillColor = InkOf(shape.Fill, shape.FillOpacity);
                    painter.Fill(FillRule.NonZero);
                }
                if (shape.Stroke != null)
                {
                    painter.strokeColor = InkOf(shape.Stroke, shape.StrokeOpacity);
                    painter.lineWidth = (float)shape.StrokeWidth * scale;
                    painter.lineCap = shape.RoundCaps ? LineCap.Round : LineCap.Butt;
                    Stroke(painter, shape.Dash == null ? null : System.Array.ConvertAll(shape.Dash, d => d * scale));
                }
            }
        }

        /// <summary>Draws the line, dashed with <paramref name="dash"/>; the pattern is set only for a dashed line.</summary>
        internal static void Stroke(Painter2D painter, float[]? dash)
        {
            if (dash == null)
            {
                painter.Stroke();
                return;
            }
            painter.SetDashPattern(dash);
            painter.Stroke();
            painter.SetDashPattern(System.Array.Empty<float>());
        }

        /// <summary>"#RRGGBB" of <see cref="Palette"/> as a colour.</summary>
        internal static Color InkOf(string hex, double alpha = 1)
        {
            var (r, g, b) = Palette.Rgb(hex);
            return new Color((float)r, (float)g, (float)b, (float)alpha);
        }
    }
}
