#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>What a <see cref="ScadaMark"/> is.</summary>
    public enum ScadaMarkKind
    {
        /// <summary>A filled box: corner X1, Y1 and size X2, Y2.</summary>
        Fill,

        /// <summary>The outline of a box.</summary>
        Frame,

        /// <summary>A line from X1, Y1 to X2, Y2.</summary>
        Line,

        /// <summary>A circle around X1, Y1 with radius X2.</summary>
        Ring,

        /// <summary>A filled arrow head pointing down: tip X1, Y1, half width X2, height Y2.</summary>
        Arrow,

        /// <summary>A text at X1, Y1 with font size <see cref="ScadaMark.Width"/>.</summary>
        Text,
    }

    /// <summary>Where a text's anchor is.</summary>
    public enum ScadaAlign
    {
        /// <summary>At its left end.</summary>
        Left,

        /// <summary>At its right end.</summary>
        Right,
    }

    /// <summary>One drawing command of the diagram, in pixels.</summary>
    public sealed class ScadaMark
    {
        /// <summary>Create it.</summary>
        public ScadaMark(ScadaMarkKind kind, double x1, double y1, double x2, double y2, string ink, double width = 1, bool dashed = false, string text = "", ScadaAlign align = ScadaAlign.Left, bool bold = false)
        {
            Kind = kind;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Ink = ink;
            Width = width;
            Dashed = dashed;
            Text = text;
            Align = align;
            Bold = bold;
        }

        /// <summary>What it is.</summary>
        public ScadaMarkKind Kind { get; }

        /// <summary>See <see cref="ScadaMarkKind"/>.</summary>
        public double X1 { get; }

        /// <summary>See <see cref="ScadaMarkKind"/>.</summary>
        public double Y1 { get; }

        /// <summary>See <see cref="ScadaMarkKind"/>.</summary>
        public double X2 { get; }

        /// <summary>See <see cref="ScadaMarkKind"/>.</summary>
        public double Y2 { get; }

        /// <summary>A colour of <see cref="Palette.ScadaInk"/>.</summary>
        public string Ink { get; }

        /// <summary>Line width, or the font size of a text.</summary>
        public double Width { get; }

        /// <summary>A dashed line.</summary>
        public bool Dashed { get; }

        /// <summary>The text.</summary>
        public string Text { get; }

        /// <summary>Where a text is anchored.</summary>
        public ScadaAlign Align { get; }

        /// <summary>A bold text.</summary>
        public bool Bold { get; }
    }

    /// <summary>
    /// The SCADA single-line diagram with its header, legend and alarm list: the port of web/js/scadadraw.js (positions,
    /// line styles, symbols) as drawing commands, pure. The kiosk's screen in the scene and the full view draw the same
    /// commands (<c>ScadaDiagram</c>). Solid in the voltage's colour = live, dashed = off but not proven dead, grey =
    /// isolated by the station's steps.
    /// </summary>
    public sealed class ScadaDrawing
    {
        /// <summary>The kiosk screen's texture, pixels (stations.js: a canvas of 1024 × 440 on 1.4 × 0.6 m).</summary>
        public const int ScreenWidth = 1024;

        /// <summary>The kiosk screen's texture height, pixels.</summary>
        public const int ScreenHeight = 440;

        private const double Bus24 = 0.3, Bus460 = 0.58, Bus240 = 0.84;

        private static readonly Dictionary<string, (double From, double To, double V)> Buses = new()
        {
            ["bus24"] = (0.04, 0.96, Bus24),
            ["bus460"] = (0.04, 0.96, Bus460),
            ["bus240"] = (0.44, 0.96, Bus240),
        };

        private static readonly Dictionary<string, (double U, double V, double End, bool Stacked)> Bays = new()
        {
            ["bus24"] = (0.78, 0.39, 0.47, true),
            ["bus460"] = (0.78, 0.67, 0.75, true),
            ["bus240"] = (0.7, 0.9, 0.97, false),
        };

        /// <summary>The diagram's share of the width with large letters; else it is 0.6.</summary>
        public const double LargeShare = 0.65;

        private readonly List<ScadaMark> _marks = new List<ScadaMark>();
        private readonly Func<string, double, bool, double> _measure;
        private readonly ScadaModel _model;
        private readonly double _w, _h, _unit, _size, _line, _least;
        private readonly bool _bright, _choosing;
        private double _ax, _ay, _aw, _ah; // the diagram's area

        private ScadaDrawing(ScadaModel model, double w, double h, bool bright, Func<string, double, bool, double> measure, bool choosing, double least)
        {
            (_model, _w, _h, _bright, _measure, _choosing, _least) = (model, w, h, bright, measure, choosing, least);
            _unit = Math.Min(w / 2, h);
            _size = _unit * 0.035;
            _line = Math.Max(2, _unit * 0.008);
        }

        /// <summary>
        /// Draws <paramref name="model"/> into <paramref name="w"/> × <paramref name="h"/> pixels. <paramref name="bright"/>
        /// is the bright half of the alarm blink (<see cref="AlarmBlink"/>); <paramref name="measure"/> gives the width of a
        /// text at a font size, bold or not; no text is smaller than <paramref name="least"/> pixels (the headset, T-531).
        /// </summary>
        public static IReadOnlyList<ScadaMark> Of(ScadaModel model, double w, double h, bool bright,
            Func<string, double, bool, double> measure, bool choosing = false, double least = 0)
        {
            var drawing = new ScadaDrawing(model, w, h, bright, measure, choosing, least);
            drawing.Draw();
            return drawing._marks;
        }

        /// <summary>Everything the drawing depends on, as one string: draw again only when it changes.</summary>
        public static string KeyOf(ScadaModel model, bool bright, bool choosing = false) =>
            string.Join("\n", new[] { ScadaView.Of(model).Key, WhereOf(model.Status, choosing), model.Blinking && !bright ? "dim" : "" }
                .Concat(model.Devices.Select(d => $"{d.State}|{d.Energised}|{d.Unproven}|{d.UnprovenBelow}|{d.Earthed}|{d.CaseId}")));

        /// <summary>The header's right side: emergency, station of the route (none while the player is <paramref name="choosing"/> one) and the running clock.</summary>
        public static string WhereOf(ScadaStatus status, bool choosing = false)
        {
            var s = status.ClockSeconds;
            var clock = double.IsNaN(s) || double.IsInfinity(s) ? "–" : HudFormat.FormatClock(s);
            var where = status.Finished ? "Route finished" : choosing ? "No station started" : $"Station {status.Station} of {status.Total}";
            return $"{(status.Emergency ? "EMERGENCY · " : "")}{where} · {clock}";
        }

        /// <summary>Splits a text into at most <paramref name="max"/> lines of <paramref name="width"/>; the last one ends with "…" if words are left.</summary>
        public static List<string> Wrap(string text, double width, int max, Func<string, double> measure)
        {
            var lines = new List<string>();
            var line = "";
            foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var next = line.Length > 0 ? $"{line} {word}" : word;
                if (line.Length == 0 || measure(next) <= width)
                {
                    line = next;
                    continue;
                }
                lines.Add(line);
                line = word;
            }
            if (line.Length > 0)
            {
                lines.Add(line);
            }
            if (lines.Count > max)
            {
                lines.RemoveRange(max, lines.Count - max);
                var last = lines[max - 1];
                while (last.Length > 1 && measure(last + "…") > width)
                {
                    last = last.Substring(0, last.Length - 1);
                }
                lines[max - 1] = last + "…";
            }
            return lines;
        }

        private readonly struct Style
        {
            public Style(string ink, bool dashed) => (Ink, Dashed) = (ink, dashed);

            public string Ink { get; }

            public bool Dashed { get; }
        }

        private void Draw()
        {
            Fill(0, 0, _w, _h, "background");
            var head = Math.Round(_h * 0.09);
            Fill(0, 0, _w, head, "panel");
            Text(_model.Title, _unit * 0.03, head / 2, 0.042, "text", bold: true);
            Text(WhereOf(_model.Status, _choosing), _w - _unit * 0.03, head / 2, 0.042,
                _model.Status.Emergency ? (_bright ? "amber" : "alert") : "text", ScadaAlign.Right, true);
            var split = Math.Round(_w * (_least > 0 ? LargeShare : 0.6));
            (_ax, _ay, _aw, _ah) = (_unit * 0.02, head + _unit * 0.02, split - _unit * 0.04, _h - head - _unit * 0.1);
            Diagram();
            Legend(_unit * 0.03, _h - _unit * 0.058, _h - _unit * 0.024);
            Alarms(split, head, _w - split, _h - head);
        }

        private double X(double u) => _ax + u * _aw;

        private double Y(double v) => _ay + v * _ah;

        private void Fill(double x, double y, double w, double h, string ink) => _marks.Add(new ScadaMark(ScadaMarkKind.Fill, x, y, w, h, ink));

        private void Frame(double x, double y, double w, double h, string ink, double width) =>
            _marks.Add(new ScadaMark(ScadaMarkKind.Frame, x, y, w, h, ink, width));

        private void Line(double x1, double y1, double x2, double y2, string ink, bool dashed = false, double wide = 1) =>
            _marks.Add(new ScadaMark(ScadaMarkKind.Line, x1, y1, x2, y2, ink, _line * wide, dashed));

        private void Line(double x1, double y1, double x2, double y2, Style style) => Line(x1, y1, x2, y2, style.Ink, style.Dashed);

        private void Text(string text, double x, double y, double scale, string ink, ScadaAlign align = ScadaAlign.Left, bool bold = false) =>
            _marks.Add(new ScadaMark(ScadaMarkKind.Text, x, y, 0, 0, ink, Px(scale), false, text, align, bold));

        /// <summary>A font size, pixels.</summary>
        private double Px(double scale) => Math.Max(_least, Math.Round(scale * _unit));

        private static string InkOf(ScadaDevice device, bool energised) =>
            energised ? (Palette.ScadaInk.ContainsKey(device.Voltage) ? device.Voltage : "text") : "dead";

        /// <summary>The line style of a device, or <paramref name="below"/> its own switch (scadadraw.js <c>look</c>).</summary>
        private static Style LookOf(ScadaDevice device, bool below = false)
        {
            if (below ? device.UnprovenBelow : device.Unproven)
            {
                return new Style(InkOf(device, true), true);
            }
            return new Style(InkOf(device, device.Energised && (!below || device.State is null or "closed")), false);
        }

        private ScadaDevice Device(string id) => _model.Device(id) ?? throw new ArgumentException($"no device '{id}' in the SCADA model");

        private void Diagram()
        {
            const double inU = 0.1, q1V = 0.1, q2V = 0.2;
            var x = X(inU);
            var feeder = Device("feeder24");
            var incoming = LookOf(feeder).Ink;
            Arrow(x, Y(0.02) + _size * 0.3, incoming);
            Text(feeder.Label, x + _size, Y(0.02) + _size * 0.2, 0.03, "text", bold: true);
            Line(x, Y(0.02) + _size * 0.5, x, Y(q1V) - _size * 1.6, incoming);
            var q1 = Device("q1");
            var (y1, below1) = Switch(q1, x, Y(q1V));
            Text(q1.Label, x + _size, Y(q1V), 0.03, "text");
            Line(x, y1, x, Y(q2V) - _size * 1.6, below1);
            var q2 = Device("q2");
            var (y2, below2) = Switch(q2, x, Y(q2V));
            Text(q2.Label, x + _size, Y(q2V), 0.03, "text");
            Flags(q2, x + _size, Y(q2V));
            Line(x, y2, x, Y(Bus24), below2);
            Bus("bus24");
            Outgoing(Device("f3"), _least > 0 ? 0.27 : 0.3, 0.39, 0.47); // with large letters its trip would run into T1's label
            Transformer("t1", "bus460", 0.52, Bus24, 0.44, Bus460, true);
            Bus("bus460");
            Outgoing(Device("f5"), 0.08, 0.67, 0.75);
            Outgoing(Device("panel"), 0.26, 0.67, 0.75); // further left than v1: its label ran into T2
            Transformer("t2", "bus240", 0.56, Bus460, 0.71, Bus240, false);
            Bus("bus240");
            if (_model.Bay is { Parent: { } parent } bay && Bays.TryGetValue(parent, out var at))
            {
                // Stacked: one line would run into the alarm list (scadadraw.js BAY).
                Outgoing(bay, at.U, at.V, at.End, at.Stacked ? bay.CaseId : $"WORK BAY {bay.CaseId}", at.Stacked ? "WORK BAY" : null);
            }
        }

        private void Bus(string id)
        {
            var device = Device(id);
            var (from, to, v) = Buses[id];
            var style = LookOf(device);
            Line(X(from), Y(v), X(to), Y(v), style.Ink, style.Dashed, 2.2);
            Text(device.Label, X(to), Y(v) - _unit * 0.025, 0.026, "muted", ScadaAlign.Right);
        }

        /// <summary>A feeder or the work bay: from the busbar through its switch to an arrow, the label on the right and <paramref name="above"/>
        /// a line over it.</summary>
        private void Outgoing(ScadaDevice device, double u, double v, double end, string? name = null, string? above = null)
        {
            var x = X(u);
            var parent = Device(device.Parent!);
            Line(x, Y(Buses[parent.Id].V), x, Y(v) - _size * 1.6, LookOf(parent)); // the stub above the switch is the busbar's
            var (y, below) = Switch(device, x, Y(v));
            Line(x, y, x, Y(end), below);
            Arrow(x, Y(end), below.Ink);
            if (device.Earthed == true)
            {
                Earth(x, (y + Y(end)) / 2);
            }
            if (above != null)
            {
                Text(above, x + _size, Y(v) - _unit * 0.034, 0.03, "text", bold: true);
            }
            Text(name ?? device.Label, x + _size, Y(v), 0.03, "text", bold: device.Kind == "bay");
            Flags(device, x + _size, Y(v));
        }

        private void Transformer(string id, string lowerId, double u, double upperV, double v, double lowerV, bool flags)
        {
            var (device, lower) = (Device(id), Device(lowerId));
            double x = X(u), y = Y(v), r = _size * 0.75;
            Line(x, Y(upperV), x, y - _size * 1.2, LookOf(device));
            foreach (var (part, cy) in new[] { (device, y - r * 0.55), (lower, y + r * 0.55) })
            {
                var style = LookOf(part);
                _marks.Add(new ScadaMark(ScadaMarkKind.Ring, x, cy, r, 0, style.Ink, _line, style.Dashed));
            }
            if (device.Flags.Count > 0)
            {
                Frame(x - r * 1.5, y - r * 1.9, r * 3, r * 3.8, "alert", _line);
            }
            Line(x, y + r * 1.55, x, Y(lowerV), LookOf(lower));
            Text(device.Label, x + _size * 1.3, y, 0.03, "text");
            if (flags)
            {
                Flags(device, x + _size * 1.3, y);
            }
        }

        /// <summary>
        /// A breaker (box: filled closed, hollow open, amber when tripped) or a disconnector (blade: straight closed, swung
        /// out open); returns where the line goes on and its style. The bay's supply side keeps the busbar's look.
        /// </summary>
        private (double Y, Style Below) Switch(ScadaDevice device, double x, double y)
        {
            var up = LookOf(device.Kind == "bay" && device.Parent != null ? Device(device.Parent) : device);
            var down = LookOf(device, true);
            if (device.Kind is "breaker" or "feeder")
            {
                Line(x, y - _size * 1.6, x, y - _size / 2, up);
                Fill(x - _size / 2, y - _size / 2, _size, _size, device.State == "closed" ? up.Ink : "background");
                Frame(x - _size / 2, y - _size / 2, _size, _size, device.State == "tripped" ? "amber" : up.Ink, _line);
                return (y + _size / 2, down);
            }
            Line(x, y - _size * 1.6, x, y - _size * 0.6, up);
            Line(x - _size * 0.4, y - _size * 0.6, x + _size * 0.4, y - _size * 0.6, up.Ink);
            var closed = device.State == "closed";
            Line(x, y + _size * 0.6, closed ? x : x + _size * 0.9, closed ? y - _size * 0.6 : y - _size * 0.5, closed ? up.Ink : "muted");
            return (y + _size * 0.6, down);
        }

        private void Arrow(double x, double y, string ink) =>
            _marks.Add(new ScadaMark(ScadaMarkKind.Arrow, x, y + _size * 0.2, _size * 0.35, _size * 0.6, ink));

        private void Earth(double x, double y)
        {
            const string ink = "ok";
            Line(x, y, x + _size, y, ink);
            Line(x + _size, y, x + _size, y + _size * 0.5, ink);
            for (var i = 0; i < 3; i++)
            {
                var half = _size * (0.5 - i * 0.15);
                Line(x + _size - half, y + _size * (0.5 + i * 0.2), x + _size + half, y + _size * (0.5 + i * 0.2), ink);
            }
        }

        private void Flags(ScadaDevice device, double x, double y)
        {
            for (var i = 0; i < device.Flags.Count; i++)
            {
                var flag = device.Flags[i];
                var ink = flag.Contains("not proven") ? "amber"
                    : flag.Contains("ISOLATED") || flag.Contains("EARTHED") || flag.Contains("LOCKED") ? "ok" : "alert";
                Text(flag, x, y + (i + 1) * _unit * 0.034, 0.026, ink, bold: true);
            }
        }

        /// <summary>v1's legend, on two lines so that it ends before the alarm list, with drawn symbols instead of characters a font may lack.</summary>
        private void Legend(double left, double y, double second)
        {
            var x = left;
            const double scale = 0.024;
            var box = _unit * 0.016;
            void Words(string text)
            {
                Text(text, x, y, scale, "muted");
                x += _measure(text, Px(scale), false) + _unit * 0.025;
            }
            void Sample(string ink, bool dashed)
            {
                Line(x, y, x + _unit * 0.055, y, ink, dashed);
                x += _unit * 0.065;
            }
            Fill(x, y - box / 2, box, box, "muted");
            x += box * 1.6;
            Words("closed");
            Frame(x, y - box / 2, box, box, "muted", 2);
            x += box * 1.6;
            Words("open (amber: tripped)");
            Sample("hv24", false);
            Words("live (colour = voltage)");
            (x, y) = (left, second);
            Sample("hv24", true);
            Words("off, not proven dead");
            Sample("dead", false);
            Words("isolated");
        }

        private void Alarms(double ax, double ay, double aw, double ah)
        {
            var pad = _unit * 0.025;
            Fill(ax, ay, aw, ah, "panel");
            Frame(ax, ay, aw, ah, "grid", 2);
            Text($"ALARMS AND EVENTS{(_model.ActiveAlarms > 0 ? $" · {_model.ActiveAlarms} active" : "")}", ax + pad,
                ay + pad + _unit * 0.02, 0.034, _model.ActiveAlarms > 0 ? "alert" : "text", bold: true);
            var y = ay + pad + _unit * 0.06;
            if (_model.Alarms.Count == 0)
            {
                Text("No alarms. All systems normal.", ax + pad, y + _unit * 0.018, 0.028, "muted");
                return;
            }
            var bottom = ay + ah - pad - _unit * 0.035;
            var width = aw - pad * 2 - _unit * 0.05;
            var shown = 0;
            foreach (var alarm in _model.Alarms)
            {
                var active = alarm.State == "active";
                var text = alarm.State is "logged" or "active" ? alarm.Text : $"{alarm.Text} ({alarm.State})";
                var lines = Wrap(text, width, _least > 0 ? 4 : 3, t => _measure(t, Px(0.03), active));
                var row = lines.Count * _unit * 0.036 + _unit * 0.016;
                if (y + row > bottom)
                {
                    break;
                }
                var tone = alarm.Severity switch { "trip" or "alarm" => "alert", "warning" => "amber", "info" => "info", _ => "text" };
                Fill(ax + pad, y, _unit * 0.025, row - _unit * 0.012,
                    active ? (_bright ? tone : "panel") : alarm.State is "cleared" or "logged" ? "grid" : tone);
                var ink = alarm.State switch { "cleared" => "muted", "logged" => "logged", "active" => tone, _ => "text" };
                for (var i = 0; i < lines.Count; i++)
                {
                    Text(lines[i], ax + pad + _unit * 0.045, y + (i + 0.5) * _unit * 0.036, 0.03, ink, bold: active);
                }
                y += row;
                shown++;
            }
            var more = _model.More + _model.Alarms.Count - shown;
            if (more > 0)
            {
                Text($"+ {more} older", ax + pad, y + _unit * 0.018, 0.024, "muted");
            }
        }
    }
}
