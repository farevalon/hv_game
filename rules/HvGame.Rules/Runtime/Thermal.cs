#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>
    /// The pure parts of web/js/thermal.js for C06 and the severity bands: the C06 thermogram data and heat map
    /// (<see cref="Thermogram"/>, <see cref="HotSpot"/>, <see cref="TemperatureAt"/>, <see cref="IronColour"/>), a
    /// case's joint reading (<see cref="JointReading"/>) and <see cref="DeltaClass"/> with the pool's
    /// <c>thermography</c> bands, and the C12 live viewfinder (<see cref="ViewfinderTemperature"/>,
    /// <see cref="ViewfinderLabels"/>, <see cref="ViewfinderTexts"/>, <see cref="ViewfinderViewFor"/> and <see cref="ViewfinderSpotRadius"/>).
    /// Drawing stays in the UI. Change both or neither; parity: tests/parity/viewmodels.json.
    /// </summary>
    public static class Thermal
    {
        /// <summary>
        /// thermal.js <c>THERMOGRAM</c>: the C06 panel through the IR window. Its temperatures illustrate the case
        /// text ("one terminal shows 78 °C"); they are an example reading, not a normative limit.
        /// </summary>
        public static readonly Thermogram Thermogram = new Thermogram(20, 80, 24.5, new[]
        {
            new Terminal("T1", 0.25, 0.3, 78.4), // the loose connection
            new Terminal("T2", 0.5, 0.3, 41.2),
            new Terminal("T3", 0.75, 0.3, 40.6),
        });

        /// <summary>"Iron" palette stops (position, r, g, b): black, purple, red, orange, yellow, white.</summary>
        private static readonly (double X, int[] Rgb)[] Iron =
        {
            (0, new[] { 0, 0, 20 }), (0.25, new[] { 90, 0, 140 }), (0.5, new[] { 205, 30, 60 }), (0.7, new[] { 250, 120, 0 }),
            (0.88, new[] { 255, 220, 40 }), (1, new[] { 255, 255, 235 }),
        };

        /// <summary>The hottest terminal, and its ΔT to the warmest other terminal (thermal.js <c>hotSpot</c>).</summary>
        public static HotSpotReading HotSpot(Thermogram? t = null)
        {
            var sorted = (t ?? Thermogram).Terminals.OrderByDescending(k => k.C).ToList();
            return new HotSpotReading(sorted[0], sorted[0].C - sorted[1].C, sorted[1]);
        }

        /// <summary>
        /// Temperature (°C) at (u, v) of the thermogram: ambient, a little warmer towards the top, plus a warm blob
        /// around each terminal (thermal.js <c>temperatureAt</c>).
        /// </summary>
        public static double TemperatureAt(double u, double v, Thermogram? t = null)
        {
            t ??= Thermogram;
            var c = t.AmbientC + 3 * (1 - v);
            foreach (var k in t.Terminals)
            {
                var du = (u - k.U) / 0.07;
                var dv = (v - k.V) / 0.05;
                var d2 = du * du + dv * dv;
                c = Math.Max(c, t.AmbientC + (k.C - t.AmbientC) * Math.Exp(-d2));
            }
            return c;
        }

        /// <summary>Iron-palette colour for x in [0, 1] (clamped) as {r, g, b} (thermal.js <c>ironColour</c>).</summary>
        public static int[] IronColour(double x)
        {
            var v = Math.Min(Math.Max(x, 0), 1);
            for (var i = 1; i < Iron.Length; i++)
            {
                var (x1, c1) = Iron[i];
                var (x0, c0) = Iron[i - 1];
                if (v <= x1)
                {
                    var f = (v - x0) / (x1 - x0);
                    return c0.Select((a, j) => (int)Game.JsRound(a + (c1[j] - a) * f)).ToArray();
                }
            }
            return Iron[Iron.Length - 1].Rgb.ToArray();
        }

        /// <summary>The hottest phase of a case's thermal block against the warmest other phase and ambient
        /// (thermal.js <c>jointReading</c>).</summary>
        public static JointReadingInfo JointReading(ThermalScene thermal)
        {
            var sorted = thermal.Phases.OrderByDescending(p => p.C).ToList();
            var hot = sorted[0];
            var reference = sorted[1];
            return new JointReadingInfo(hot, reference, hot.C - reference.C, hot.C - thermal.AmbientC, thermal.AmbientC, thermal.LoadPct);
        }

        /// <summary>
        /// Severity band for a temperature rise <paramref name="deltaK"/> over a similar component (thermal.js
        /// <c>deltaClass</c>): the first band whose upper limit holds it (<c>below_k</c> excludes the limit,
        /// <c>up_to_k</c> includes it), else the last (open) band. A joint at <paramref name="hotC"/> above
        /// <c>critical_above_c</c> is in the last band whatever its ΔT.
        /// </summary>
        public static ThermalBand DeltaClass(double deltaK, Thermography thermography, double hotC = double.NegativeInfinity)
        {
            var bands = thermography.Bands;
            var last = bands[bands.Count - 1];
            if (hotC > thermography.CriticalAboveC)
            {
                return last;
            }
            return bands.FirstOrDefault(b => (b.BelowK.HasValue && deltaK < b.BelowK.Value) || (b.UpToK.HasValue && deltaK <= b.UpToK.Value)) ?? last;
        }

        // ---- C12: live viewfinder of the thermographic camera (docs/safety-basis.md § Thermography) -------------

        /// <summary>Font size of a phase tag over its blob, px (thermal.js <c>TAG_FONT_PX</c>).</summary>
        public const int TagFontPx = 16;

        /// <summary>Font size of the readout row, px (thermal.js <c>READOUT_FONT_PX</c>).</summary>
        public const int ReadoutFontPx = 15;

        /// <summary>Gap between two phase tags, px (thermal.js <c>TAG_GAP_PX</c>).</summary>
        public const int TagGapPx = 6;

        /// <summary>Fraction of the view width the camera image covers (thermal.js <c>VIEWFINDER_CROP</c>).</summary>
        public const double ViewfinderCrop = 0.6;

        /// <summary>Width / height of the image part of the 480 × 360 viewfinder canvas (thermal.js <c>VIEWFINDER_ASPECT</c>).</summary>
        public const double ViewfinderAspect = 480 * 0.84 / 360;

        /// <summary>The text width thermal.js estimates where a context cannot measure: 0.6 × font size per character.</summary>
        public static double EstimateTextWidth(string text, double px) => text.Length * px * 0.6;

        /// <summary>
        /// Temperature (°C) at (u, v) of the viewfinder: ambient (a little warmer at the bottom) plus a blob per spot
        /// (thermal.js <c>viewfinderTemperature</c>).
        /// </summary>
        public static double ViewfinderTemperature(double u, double v, ViewfinderView view)
        {
            var c = view.AmbientC + 1.5 * v;
            foreach (var s in view.Spots)
            {
                var du = (u - s.U) / s.R;
                var dv = (v - s.V) / (s.R * view.Aspect);
                var d2 = du * du + dv * dv;
                c = Math.Max(c, view.AmbientC + (s.C - view.AmbientC) * Math.Exp(-d2));
            }
            return c;
        }

        /// <summary>A spot's blob radius in u at <paramref name="distance"/> metres from the eye: 0.18 / d, clamped (thermal.js <c>viewfinderSpotRadius</c>).</summary>
        public static double ViewfinderSpotRadius(double distance) => Math.Min(Math.Max(0.18 / distance, 0.015), 0.1);

        /// <summary>
        /// thermal.js <c>viewfinderViewFor</c> (main.js's viewfinder after the projection): the visible <paramref name="spots"/> (already in u, v),
        /// the ambient of the station they belong to and whether its reading is saved give the colour scale and the
        /// bottom hint.
        /// </summary>
        public static ViewfinderView ViewfinderViewFor(IReadOnlyList<ViewfinderSpot> spots, double ambientC, bool saved)
        {
            var hottest = spots.Select(sp => sp.C).Aggregate(ambientC + 20, Math.Max);
            var hint = saved
                ? "Reading stored with ambient and load."
                : spots.Count > 0 ? "Compare the phases. X saves the reading." : "Point the camera at the equipment.";
            return new ViewfinderView(ambientC, Math.Floor(ambientC / 10) * 10, Math.Ceiling((hottest + 5) / 10) * 10, ViewfinderAspect,
                spots.ToList(), saved, hint);
        }

        private static bool Inside(ViewfinderSpot s) => s.U >= 0 && s.U <= 1 && s.V >= 0 && s.V <= 1;

        /// <summary>
        /// Where the viewfinder writes each phase (thermal.js <c>viewfinderLabels</c>): <c>Tags</c>, the label of each
        /// visible spot above its blob (x = centre, y = baseline), pushed apart left to right so no two overlap;
        /// <c>Readouts</c>, one fixed slot per spot in the bottom row ordered by label ("L2 95.0 °C", or "L2 --" while
        /// out of the image). <paramref name="measure"/>(text, px) gives a text width (default
        /// <see cref="EstimateTextWidth"/>). Labels are ordered ordinally (thermal.js uses localeCompare; the pool's
        /// labels are phase names such as L1-L3, where both agree; tests/js/thermal.test.mjs fails if a pool
        /// <c>thermal.phases[].label</c> would sort differently).
        /// </summary>
        public static ViewfinderLabelLayout ViewfinderLabels(IReadOnlyList<ViewfinderSpot> spots, double imgW, double h, Func<string, double, double>? measure = null)
        {
            measure ??= EstimateTextWidth;
            var tags = spots.Where(Inside).OrderBy(s => s.U).Select(s => new ViewfinderText(
                s.Label, s.U * imgW, Math.Min(Math.Max(s.V * h - 22, TagFontPx + 2), h - 64), measure(s.Label, TagFontPx))).ToList();
            // Sweep right, then back left from the image edge, keeping the gap; a row that cannot fit starts at the left edge.
            for (var i = 1; i < tags.Count; i++)
            {
                var min = tags[i - 1].X + (tags[i - 1].W + tags[i].W) / 2 + TagGapPx;
                if (tags[i].X < min)
                {
                    tags[i].X = min;
                }
            }
            for (var i = tags.Count - 1; i >= 0; i--)
            {
                var max = i == tags.Count - 1 ? imgW - 4 - tags[i].W / 2 : tags[i + 1].X - (tags[i].W + tags[i + 1].W) / 2 - TagGapPx;
                if (tags[i].X > max)
                {
                    tags[i].X = max;
                }
            }
            for (var i = 0; i < tags.Count; i++)
            {
                var min = i == 0 ? 4 + tags[0].W / 2 : tags[i - 1].X + (tags[i - 1].W + tags[i].W) / 2 + TagGapPx;
                if (tags[i].X < min)
                {
                    tags[i].X = min;
                }
            }
            var ordered = spots.OrderBy(s => s.Label, StringComparer.Ordinal).ToList();
            var slot = imgW / Math.Max(ordered.Count, 1);
            var readouts = ordered.Select((s, i) =>
            {
                var text = Inside(s) ? $"{s.Label} {Fixed1(s.C)} °C" : $"{s.Label} --";
                return new ViewfinderText(text, (i + 0.5) * slot, h - 36, measure(text, ReadoutFontPx), s.Label);
            }).ToList();
            return new ViewfinderLabelLayout(tags, readouts);
        }

        /// <summary>
        /// Every text thermal.js <c>drawViewfinder</c> writes on a <paramref name="w"/> × <paramref name="h"/> canvas, in
        /// its order and at its anchor (x, y; tags and readouts centred, the rest left-aligned): the phase tags, the
        /// readout row, "Max …" (or "Background …"), the ΔT between the hottest and the warmest other visible spot,
        /// "● Reading saved", the hint, the scale labels and "°C". No classification: the player does that. The heat
        /// map itself is <see cref="ViewfinderTemperature"/> through <see cref="IronColour"/>, cell by cell.
        /// </summary>
        public static List<ViewfinderText> ViewfinderTexts(ViewfinderView view, double w, double h, Func<string, double, double>? measure = null)
        {
            var scaleW = Game.JsRound(w * 0.16);
            var imgW = w - scaleW;
            var visible = view.Spots.Where(Inside).OrderByDescending(s => s.C).ToList();
            var layout = ViewfinderLabels(view.Spots, imgW, h, measure);
            var texts = new List<ViewfinderText>();
            texts.AddRange(layout.Tags);
            texts.AddRange(layout.Readouts);
            texts.Add(visible.Count > 0
                ? new ViewfinderText($"Max {Fixed1(visible[0].C)} °C ({visible[0].Label})", 10, 28)
                : new ViewfinderText($"Background {Fixed0(view.AmbientC)} °C", 10, 28));
            if (visible.Count > 1)
            {
                texts.Add(new ViewfinderText($"ΔT {Fixed1(visible[0].C - visible[1].C)} K vs {visible[1].Label}", 10, 52));
            }
            if (view.Saved)
            {
                texts.Add(new ViewfinderText("● Reading saved", 10, visible.Count > 1 ? 76 : 52));
            }
            texts.Add(new ViewfinderText(view.Hint ?? "", 10, h - 10));
            var barX = imgW + 8;
            const double barW = 16;
            const double top = 30;
            var bottom = h - 30;
            var span = view.MaxC - view.MinC;
            var stepC = span > 60 ? 20 : 10;
            for (var c = Math.Ceiling(view.MinC / stepC) * stepC; c <= view.MaxC; c += stepC)
            {
                var y = bottom - (c - view.MinC) / span * (bottom - top);
                texts.Add(new ViewfinderText(Game.Num(c), barX + barW + 6, y + 5));
            }
            texts.Add(new ViewfinderText("°C", barX, top - 10));
            return texts;
        }

        /// <summary>JavaScript's <c>toFixed(1)</c> for the temperatures shown.</summary>
        public static string Fixed1(double value) => value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);

        private static string Fixed0(double value) => value.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The thermogram's data (thermal.js <c>THERMOGRAM</c>).</summary>
    public sealed class Thermogram
    {
        /// <summary>Create a thermogram.</summary>
        public Thermogram(double minC, double maxC, double ambientC, IReadOnlyList<Terminal> terminals)
        {
            MinC = minC;
            MaxC = maxC;
            AmbientC = ambientC;
            Terminals = terminals;
        }

        /// <summary>Bottom of the colour scale, °C.</summary>
        public double MinC { get; }

        /// <summary>Top of the colour scale, °C.</summary>
        public double MaxC { get; }

        /// <summary>Panel surface away from the terminals, °C.</summary>
        public double AmbientC { get; }

        /// <summary>The terminal row seen through the IR window.</summary>
        public IReadOnlyList<Terminal> Terminals { get; }

        /// <summary>A temperature as a position on the colour scale (0 = <see cref="MinC"/>, 1 = <see cref="MaxC"/>).</summary>
        public double Norm(double c) => (c - MinC) / (MaxC - MinC);
    }

    /// <summary>A terminal of the thermogram: label, position (u, v in [0, 1], v = 0 at the top) and temperature.</summary>
    public sealed class Terminal
    {
        /// <summary>Create a terminal.</summary>
        public Terminal(string label, double u, double v, double c)
        {
            Label = label;
            U = u;
            V = v;
            C = c;
        }

        /// <summary>Label, e.g. T1.</summary>
        public string Label { get; }

        /// <summary>Horizontal position in the image, 0 to 1.</summary>
        public double U { get; }

        /// <summary>Vertical position in the image, 0 (top) to 1.</summary>
        public double V { get; }

        /// <summary>Temperature, °C.</summary>
        public double C { get; }
    }

    /// <summary>The hottest terminal with its ΔT to the warmest other one (thermal.js <c>hotSpot</c>).</summary>
    public sealed class HotSpotReading
    {
        internal HotSpotReading(Terminal hot, double deltaK, Terminal neighbour)
        {
            Hot = hot;
            DeltaK = deltaK;
            Neighbour = neighbour;
        }

        /// <summary>The hottest terminal.</summary>
        public Terminal Hot { get; }

        /// <summary>Its rise over the warmest other terminal, K.</summary>
        public double DeltaK { get; }

        /// <summary>The warmest other terminal.</summary>
        public Terminal Neighbour { get; }
    }

    /// <summary>A case's joint reading (thermal.js <c>jointReading</c>).</summary>
    public sealed class JointReadingInfo
    {
        internal JointReadingInfo(PhaseReading hot, PhaseReading reference, double deltaK, double aboveAmbientK, double ambientC, double loadPct)
        {
            Hot = hot;
            Reference = reference;
            DeltaK = deltaK;
            AboveAmbientK = aboveAmbientK;
            AmbientC = ambientC;
            LoadPct = loadPct;
        }

        /// <summary>The hottest phase.</summary>
        public PhaseReading Hot { get; }

        /// <summary>The warmest other phase.</summary>
        public PhaseReading Reference { get; }

        /// <summary>Hot minus reference, K.</summary>
        public double DeltaK { get; }

        /// <summary>Hot minus ambient, K.</summary>
        public double AboveAmbientK { get; }

        /// <summary>Ambient, °C.</summary>
        public double AmbientC { get; }

        /// <summary>Load, % of rated.</summary>
        public double LoadPct { get; }
    }
}

namespace HvGame.Rules
{
    /// <summary>A measured joint in the viewfinder (thermal.js <c>view.spots</c>): label, image position (u, v in [0, 1],
    /// v = 0 at the top; outside = off the image), blob radius r in u, and temperature.</summary>
    public sealed class ViewfinderSpot
    {
        /// <summary>Create a spot.</summary>
        public ViewfinderSpot(string label, double u, double v, double r, double c)
        {
            Label = label;
            U = u;
            V = v;
            R = r;
            C = c;
        }

        /// <summary>Phase label, e.g. L2.</summary>
        public string Label { get; }

        /// <summary>Horizontal position, 0 to 1 inside the image.</summary>
        public double U { get; }

        /// <summary>Vertical position, 0 (top) to 1 inside the image.</summary>
        public double V { get; }

        /// <summary>Blob radius in u.</summary>
        public double R { get; }

        /// <summary>Temperature, °C.</summary>
        public double C { get; }
    }

    /// <summary>What the viewfinder shows (thermal.js <c>drawViewfinder</c>'s <c>view</c>).</summary>
    public sealed class ViewfinderView
    {
        /// <summary>Create a view.</summary>
        public ViewfinderView(double ambientC, double minC, double maxC, double aspect, List<ViewfinderSpot> spots, bool saved, string? hint)
        {
            AmbientC = ambientC;
            MinC = minC;
            MaxC = maxC;
            Aspect = aspect;
            Spots = spots;
            Saved = saved;
            Hint = hint;
        }

        /// <summary>Background temperature, °C.</summary>
        public double AmbientC { get; }

        /// <summary>Bottom of the colour scale, °C.</summary>
        public double MinC { get; }

        /// <summary>Top of the colour scale, °C.</summary>
        public double MaxC { get; }

        /// <summary>Width / height of the image part.</summary>
        public double Aspect { get; }

        /// <summary>The joints in view.</summary>
        public List<ViewfinderSpot> Spots { get; }

        /// <summary>The reading is stored.</summary>
        public bool Saved { get; }

        /// <summary>Bottom line, or null.</summary>
        public string? Hint { get; }

        /// <summary>A temperature as a position on the colour scale (0 = <see cref="MinC"/>, 1 = <see cref="MaxC"/>).</summary>
        public double Norm(double c) => (c - MinC) / (MaxC - MinC);
    }

    /// <summary>A text of the viewfinder at its anchor (x, y in px of the canvas) with its width w (0 where not measured).</summary>
    public sealed class ViewfinderText
    {
        /// <summary>Create a text.</summary>
        public ViewfinderText(string text, double x, double y, double w = 0, string? label = null)
        {
            Text = text;
            X = x;
            Y = y;
            W = w;
            Label = label ?? text;
        }

        /// <summary>The text (a tag's text is the phase label).</summary>
        public string Text { get; }

        /// <summary>The phase a tag or readout belongs to (the text itself for other texts).</summary>
        public string Label { get; }

        /// <summary>Anchor x: the centre for tags and readouts, the left edge otherwise.</summary>
        public double X { get; internal set; }

        /// <summary>Baseline y.</summary>
        public double Y { get; }

        /// <summary>Measured width, px (tags and readouts).</summary>
        public double W { get; }
    }

    /// <summary>thermal.js <c>viewfinderLabels</c>: the phase tags over the blobs and the readout row.</summary>
    public sealed class ViewfinderLabelLayout
    {
        internal ViewfinderLabelLayout(List<ViewfinderText> tags, List<ViewfinderText> readouts)
        {
            Tags = tags;
            Readouts = readouts;
        }

        /// <summary>One per visible spot, left to right.</summary>
        public List<ViewfinderText> Tags { get; }

        /// <summary>One per spot, ordered by label.</summary>
        public List<ViewfinderText> Readouts { get; }
    }
}
