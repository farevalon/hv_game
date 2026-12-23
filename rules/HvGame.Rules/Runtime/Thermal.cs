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
    /// <c>thermography</c> bands. Drawing stays in the UI. The C12 viewfinder parts come with C12. Change both or
    /// neither; parity: tests/parity/viewmodels.json.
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
