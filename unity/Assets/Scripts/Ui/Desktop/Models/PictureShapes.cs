#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace HvGame.Game
{
    /// <summary>What a <see cref="PictureStep"/> does.</summary>
    public enum PictureStepKind
    {
        /// <summary>Start a line at the end point.</summary>
        Move,

        /// <summary>A straight line to the end point.</summary>
        Line,

        /// <summary>A cubic curve with two control points.</summary>
        Cubic,

        /// <summary>Back to the start of the line.</summary>
        Close,
    }

    /// <summary>One step of an outline, in the drawing's grid.</summary>
    public readonly struct PictureStep
    {
        /// <summary>Create it.</summary>
        public PictureStep(PictureStepKind kind, (double X, double Y) end = default, (double X, double Y) first = default, (double X, double Y) second = default)
        {
            Kind = kind;
            End = end;
            First = first;
            Second = second;
        }

        /// <summary>What it does.</summary>
        public PictureStepKind Kind { get; }

        /// <summary>Where it ends.</summary>
        public (double X, double Y) End { get; }

        /// <summary>The first control point of a cubic curve.</summary>
        public (double X, double Y) First { get; }

        /// <summary>The second control point of a cubic curve.</summary>
        public (double X, double Y) Second { get; }
    }

    /// <summary>A filled and stroked outline of a picture.</summary>
    public sealed class PictureShape
    {
        internal PictureShape(IReadOnlyList<PictureStep> steps, string? fill, double fillOpacity, string? stroke, double strokeOpacity, double width, bool round, float[]? dash)
        {
            Steps = steps;
            Fill = fill;
            FillOpacity = fillOpacity;
            Stroke = stroke;
            StrokeOpacity = strokeOpacity;
            StrokeWidth = width;
            RoundCaps = round;
            Dash = dash;
        }

        /// <summary>The outline.</summary>
        public IReadOnlyList<PictureStep> Steps { get; }

        /// <summary>The fill as "#RRGGBB", or null.</summary>
        public string? Fill { get; }

        /// <summary>Opacity of the fill.</summary>
        public double FillOpacity { get; }

        /// <summary>The line's colour as "#RRGGBB", or null.</summary>
        public string? Stroke { get; }

        /// <summary>Opacity of the line.</summary>
        public double StrokeOpacity { get; }

        /// <summary>Width of the line.</summary>
        public double StrokeWidth { get; }

        /// <summary>Round ends of the line, else cut.</summary>
        public bool RoundCaps { get; }

        /// <summary>Lengths of dash and gap, or null.</summary>
        public float[]? Dash { get; }
    }

    /// <summary>
    /// The drawings of <see cref="Pictograms"/> as outlines that a vector painter draws sharp at every size (T-418). Reads only
    /// the part of SVG that they use: path (M L H V Q T Z), rect, circle, ellipse, and groups with translate, rotate and scale.
    /// Pure; <c>PictogramView</c> paints them.
    /// </summary>
    public static class PictureShapes
    {
        private const double Kappa = 0.5522847498; // a quarter circle as a cubic curve

        private static readonly Regex Tag = new Regex(@"<(/?)(\w+)([^>]*?)(/?)>", RegexOptions.CultureInvariant);
        private static readonly Regex Attribute = new Regex("([\\w-]+)=\"([^\"]*)\"", RegexOptions.CultureInvariant);
        private static readonly Regex Token = new Regex(@"[A-Za-z]|-?\d+(?:\.\d+)?", RegexOptions.CultureInvariant);
        private static readonly Regex Turn = new Regex(@"(\w+)\(([^)]*)\)", RegexOptions.CultureInvariant);

        private static readonly Dictionary<string, IReadOnlyList<PictureShape>> Known = new Dictionary<string, IReadOnlyList<PictureShape>>();

        /// <summary>The outlines of item <paramref name="id"/> (<see cref="Pictograms.Svg"/>), on a grid of <see cref="Pictograms.Grid"/>.</summary>
        public static IReadOnlyList<PictureShape> Of(string? id, bool unsuitable = false)
        {
            var key = $"{(Pictograms.Has(id) ? id : "")}|{unsuitable}";
            if (!Known.TryGetValue(key, out var shapes))
            {
                Known[key] = shapes = Parse(Pictograms.Svg(id, Pictograms.Grid, unsuitable));
            }
            return shapes;
        }

        /// <summary>Reads a drawing.</summary>
        public static IReadOnlyList<PictureShape> Parse(string svg)
        {
            var shapes = new List<PictureShape>();
            var states = new Stack<State>();
            var state = new State();
            foreach (Match tag in Tag.Matches(svg))
            {
                var name = tag.Groups[2].Value;
                if (tag.Groups[1].Length > 0)
                {
                    state = states.Pop();
                    continue;
                }
                var attributes = new Dictionary<string, string>();
                foreach (Match a in Attribute.Matches(tag.Groups[3].Value))
                {
                    attributes[a.Groups[1].Value] = a.Groups[2].Value;
                }
                var own = state.With(attributes);
                if (tag.Groups[4].Length == 0) // <svg> and <g>
                {
                    states.Push(state);
                    state = own;
                    continue;
                }
                shapes.Add(new PictureShape(own.Place(Outline(name, attributes)), own.Fill, own.FillOpacity, own.Stroke, own.StrokeOpacity,
                    own.Width * own.Scale, own.Round, own.Dash));
            }
            return shapes;
        }

        private static List<PictureStep> Outline(string name, IReadOnlyDictionary<string, string> attributes)
        {
            double Get(string key) => attributes.TryGetValue(key, out var text) ? Number(text) : 0;
            return name switch
            {
                "path" => Path(attributes["d"]),
                "rect" => Rect(Get("x"), Get("y"), Get("width"), Get("height"), Get("rx")),
                "circle" => Ellipse(Get("cx"), Get("cy"), Get("r"), Get("r")),
                "ellipse" => Ellipse(Get("cx"), Get("cy"), Get("rx"), Get("ry")),
                _ => throw new FormatException($"a picture uses <{name}>, which PictureShapes does not read"),
            };
        }

        private static List<PictureStep> Path(string d)
        {
            var steps = new List<PictureStep>();
            var tokens = Token.Matches(d);
            var i = 0;
            double Next() => Number(tokens[i++].Value);
            (double X, double Y) at = (0, 0), start = (0, 0), control = (0, 0);
            var command = ' ';
            while (i < tokens.Count)
            {
                if (char.IsLetter(tokens[i].Value[0]))
                {
                    command = tokens[i++].Value[0];
                }
                var curved = false;
                switch (command)
                {
                    case 'M':
                        start = at = (Next(), Next());
                        steps.Add(new PictureStep(PictureStepKind.Move, at));
                        command = 'L'; // more points after M are lines
                        break;
                    case 'L':
                        at = (Next(), Next());
                        steps.Add(new PictureStep(PictureStepKind.Line, at));
                        break;
                    case 'H':
                        at = (Next(), at.Y);
                        steps.Add(new PictureStep(PictureStepKind.Line, at));
                        break;
                    case 'V':
                        at = (at.X, Next());
                        steps.Add(new PictureStep(PictureStepKind.Line, at));
                        break;
                    case 'Q':
                    case 'T': // the control point mirrored at the last end
                        control = command == 'Q' ? (Next(), Next()) : (2 * at.X - control.X, 2 * at.Y - control.Y);
                        var from = at;
                        at = (Next(), Next());
                        steps.Add(new PictureStep(PictureStepKind.Cubic, at, Third(from, control), Third(at, control)));
                        curved = true;
                        break;
                    case 'Z':
                        at = start;
                        steps.Add(new PictureStep(PictureStepKind.Close, at));
                        command = ' ';
                        break;
                    default:
                        throw new FormatException($"a picture's path uses '{command}', which PictureShapes does not read: {d}");
                }
                if (!curved)
                {
                    control = at;
                }
            }
            return steps;
        }

        // The same curve as a cubic one: its control points lie two thirds of the way from each end to the quadratic one's. Unity's painter gets no quadratic
        // curves: a closed outline that began with one had a spike to the corner of the picture (seen in the pictures of T-463: helmet, face shield, camera).
        private static (double X, double Y) Third((double X, double Y) end, (double X, double Y) control) =>
            (end.X + (control.X - end.X) * 2 / 3, end.Y + (control.Y - end.Y) * 2 / 3);

        private static List<PictureStep> Rect(double x, double y, double w, double h, double r)
        {
            r = Math.Min(r, Math.Min(w, h) / 2);
            var steps = new List<PictureStep> { new PictureStep(PictureStepKind.Move, (x + r, y)) };
            void Side(double ex, double ey, double cx, double cy, double nx, double ny) // to (ex, ey), then around the corner (cx, cy)
            {
                steps.Add(new PictureStep(PictureStepKind.Line, (ex, ey)));
                if (r > 0)
                {
                    steps.Add(new PictureStep(PictureStepKind.Cubic, (nx, ny), (ex + (cx - ex) * Kappa, ey + (cy - ey) * Kappa),
                        (nx + (cx - nx) * Kappa, ny + (cy - ny) * Kappa)));
                }
            }
            Side(x + w - r, y, x + w, y, x + w, y + r);
            Side(x + w, y + h - r, x + w, y + h, x + w - r, y + h);
            Side(x + r, y + h, x, y + h, x, y + h - r);
            Side(x, y + r, x, y, x + r, y);
            steps.Add(new PictureStep(PictureStepKind.Close, (x + r, y)));
            return steps;
        }

        private static List<PictureStep> Ellipse(double x, double y, double rx, double ry)
        {
            var steps = new List<PictureStep> { new PictureStep(PictureStepKind.Move, (x + rx, y)) };
            var (from, to) = ((X: 1.0, Y: 0.0), (X: 0.0, Y: 1.0));
            for (var i = 0; i < 4; i++)
            {
                (double, double) P(double u, double v) => (x + u * rx, y + v * ry);
                steps.Add(new PictureStep(PictureStepKind.Cubic, P(to.X, to.Y), P(from.X + to.X * Kappa, from.Y + to.Y * Kappa),
                    P(to.X + from.X * Kappa, to.Y + from.Y * Kappa)));
                (from, to) = (to, (-from.X, -from.Y));
            }
            steps.Add(new PictureStep(PictureStepKind.Close, (x + rx, y)));
            return steps;
        }

        private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>What an element inherits: colours, line and place (the matrix A C E / B D F).</summary>
        private sealed class State
        {
            private static readonly HashSet<string> Geometry = new HashSet<string>
            {
                "d", "x", "y", "width", "height", "rx", "ry", "cx", "cy", "r", "viewBox", "xmlns", "stroke-linejoin", // round joins
            };

            private double _a = 1, _b, _c, _d = 1, _e, _f;

            public string? Fill { get; private set; } // SVG starts with black; every picture names its fill

            public double FillOpacity { get; private set; } = 1;

            public string? Stroke { get; private set; }

            public double StrokeOpacity { get; private set; } = 1;

            public double Width { get; private set; } = 1;

            public bool Round { get; private set; }

            public float[]? Dash { get; private set; }

            public double Scale => Math.Sqrt(Math.Abs(_a * _d - _b * _c));

            public State With(IReadOnlyDictionary<string, string> attributes)
            {
                var own = (State)MemberwiseClone();
                foreach (var pair in attributes)
                {
                    switch (pair.Key)
                    {
                        case "fill":
                            own.Fill = pair.Value == "none" ? null : pair.Value;
                            break;
                        case "fill-opacity":
                            own.FillOpacity = Number(pair.Value);
                            break;
                        case "stroke":
                            own.Stroke = pair.Value == "none" ? null : pair.Value;
                            break;
                        case "stroke-opacity":
                            own.StrokeOpacity = Number(pair.Value);
                            break;
                        case "stroke-width":
                            own.Width = Number(pair.Value);
                            break;
                        case "stroke-linecap":
                            own.Round = pair.Value == "round";
                            break;
                        case "stroke-dasharray":
                            own.Dash = Array.ConvertAll(pair.Value.Split(' '), p => (float)Number(p));
                            break;
                        case "transform":
                            foreach (Match turn in Turn.Matches(pair.Value))
                            {
                                own.Apply(turn.Groups[1].Value, Array.ConvertAll(turn.Groups[2].Value.Split(' '), Number));
                            }
                            break;
                        default:
                            if (!Geometry.Contains(pair.Key))
                            {
                                throw new FormatException($"a picture uses {pair.Key}, which PictureShapes does not read");
                            }
                            break;
                    }
                }
                return own;
            }

            private void Apply(string kind, double[] v)
            {
                switch (kind)
                {
                    case "translate":
                        Multiply(1, 0, 0, 1, v[0], v[1]);
                        break;
                    case "scale":
                        Multiply(v[0], 0, 0, v[0], 0, 0);
                        break;
                    case "rotate":
                        var (sin, cos) = (Math.Sin(v[0] * Math.PI / 180), Math.Cos(v[0] * Math.PI / 180));
                        Multiply(1, 0, 0, 1, v[1], v[2]);
                        Multiply(cos, sin, -sin, cos, 0, 0);
                        Multiply(1, 0, 0, 1, -v[1], -v[2]);
                        break;
                    default:
                        throw new FormatException($"a picture uses {kind}(), which PictureShapes does not read");
                }
            }

            private void Multiply(double a, double b, double c, double d, double e, double f) =>
                (_a, _b, _c, _d, _e, _f) = (_a * a + _c * b, _b * a + _d * b, _a * c + _c * d, _b * c + _d * d, _a * e + _c * f + _e, _b * e + _d * f + _f);

            public List<PictureStep> Place(List<PictureStep> steps) =>
                steps.ConvertAll(s => new PictureStep(s.Kind, At(s.End), At(s.First), At(s.Second)));

            private (double X, double Y) At((double X, double Y) p) => (_a * p.X + _c * p.Y + _e, _b * p.X + _d * p.Y + _f);
        }
    }
}
