#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>A joint the camera measures, where it is in the scene.</summary>
    public readonly struct ThermalJoint
    {
        /// <summary>Create it.</summary>
        public ThermalJoint(string label, double celsius, (double X, double Y, double Z) at)
        {
            Label = label;
            Celsius = celsius;
            At = at;
        }

        /// <summary>Its phase.</summary>
        public string Label { get; }

        /// <summary>Its temperature.</summary>
        public double Celsius { get; }

        /// <summary>Its place in the world (the same axes as the camera).</summary>
        public (double X, double Y, double Z) At { get; }
    }

    /// <summary>What the camera sees at a station.</summary>
    public sealed class ThermalSource
    {
        /// <summary>Create it.</summary>
        public ThermalSource(double ambientCelsius, IReadOnlyList<ThermalJoint> joints, bool saved)
        {
            AmbientCelsius = ambientCelsius;
            Joints = joints;
            Saved = saved;
        }

        /// <summary>Temperature of the surroundings.</summary>
        public double AmbientCelsius { get; }

        /// <summary>The joints.</summary>
        public IReadOnlyList<ThermalJoint> Joints { get; }

        /// <summary>The scan is done: the reading is stored.</summary>
        public bool Saved { get; }
    }

    /// <summary>The camera the viewfinder looks through, in the axes of the scene.</summary>
    public readonly struct ViewfinderCamera
    {
        /// <summary>Create it.</summary>
        public ViewfinderCamera((double X, double Y, double Z) eye, (double X, double Y, double Z) right, (double X, double Y, double Z) up, (double X, double Y, double Z) forward, double fovDeg, double aspect)
        {
            Eye = eye;
            Right = right;
            Up = up;
            Forward = forward;
            FovDeg = fovDeg;
            Aspect = aspect;
        }

        /// <summary>The eye.</summary>
        public (double X, double Y, double Z) Eye { get; }

        /// <summary>Unit vector to the right.</summary>
        public (double X, double Y, double Z) Right { get; }

        /// <summary>Unit vector up.</summary>
        public (double X, double Y, double Z) Up { get; }

        /// <summary>Unit vector ahead.</summary>
        public (double X, double Y, double Z) Forward { get; }

        /// <summary>Vertical field of view, degrees.</summary>
        public double FovDeg { get; }

        /// <summary>Width / height of the view.</summary>
        public double Aspect { get; }
    }

    /// <summary>One text of the viewfinder on its 480 × 360 canvas, with its look.</summary>
    public readonly struct ViewfinderLine
    {
        /// <summary>Create it.</summary>
        public ViewfinderLine(string text, double x, double y, int px, bool centred, string token, bool row = false)
        {
            Text = text;
            X = x;
            Y = y;
            Px = px;
            Centred = centred;
            Token = token;
            Row = row;
        }

        /// <summary>One of the readout row, which has a dark band behind it.</summary>
        public bool Row { get; }

        /// <summary>The text.</summary>
        public string Text { get; }

        /// <summary>Anchor x: the centre if <see cref="Centred"/>, else the left edge.</summary>
        public double X { get; }

        /// <summary>Baseline y.</summary>
        public double Y { get; }

        /// <summary>Font size.</summary>
        public int Px { get; }

        /// <summary>True for the phase tags and the readout row.</summary>
        public bool Centred { get; }

        /// <summary>Colour token (<see cref="Palette"/>).</summary>
        public string Token { get; }
    }

    /// <summary>
    /// C12's live viewfinder of the thermographic camera in hand (main.js:165 <c>viewfinderView</c>, thermal.js
    /// <c>drawViewfinder</c>): projects the measured joints of the run's thermal stations into the central part of the
    /// view and hands them to the rules' twins (<see cref="Thermal.ViewfinderViewFor"/>,
    /// <see cref="Thermal.ViewfinderTemperature"/>, <see cref="Thermal.ViewfinderTexts"/>). Display only and pure;
    /// <c>ViewfinderPanel</c> draws it.
    /// </summary>
    public static class ViewfinderModel
    {
        /// <summary>The tool that has a viewfinder.</summary>
        public const string Tool = "thermal_camera";

        /// <summary>Canvas width (hud.js:135).</summary>
        public const int Width = 480;

        /// <summary>Canvas height.</summary>
        public const int Height = 360;

        /// <summary>Side of a heat map cell, canvas pixels (thermal.js <c>drawViewfinder</c>).</summary>
        public const int Cell = 6;

        /// <summary>Width of the image part (the rest is the colour scale), canvas pixels.</summary>
        public static readonly int ImageWidth = Width - (int)Math.Round(Width * 0.16);

        /// <summary>Cells of the heat map across and down.</summary>
        public static readonly (int X, int Y) Cells = ((ImageWidth + Cell - 1) / Cell, Height / Cell);

        private static readonly byte[][] Iron =
            Enumerable.Range(0, 256).Select(i => Thermal.IronColour(i / 255.0).Select(c => (byte)c).ToArray()).ToArray();

        /// <summary>What the viewfinder shows from <paramref name="camera"/>, or null unless the camera is in hand.</summary>
        public static ViewfinderView? Of(RulesGame game, IEnumerable<ThermalSource> stations, ViewfinderCamera camera)
        {
            if (game.Held != Tool)
            {
                return null;
            }
            var thermal = stations.ToList();
            var spots = new List<ViewfinderSpot>();
            ThermalSource? source = null;
            foreach (var station in thermal)
            {
                foreach (var spot in station.Joints)
                {
                    if (Project(spot.At, camera) is { } at)
                    {
                        spots.Add(new ViewfinderSpot(spot.Label, at.U, at.V, Thermal.ViewfinderSpotRadius(at.Distance), spot.Celsius));
                        source = station;
                    }
                }
            }
            var ambient = source?.AmbientCelsius ?? thermal.FirstOrDefault()?.AmbientCelsius ?? 20; // main.js:184
            return Thermal.ViewfinderViewFor(spots, ambient, source?.Saved ?? false);
        }

        /// <summary>
        /// A world point in the image (u, v; v = 0 at the top) and its distance from the eye, or null behind the camera
        /// or more than 0.1 outside the image (main.js:174-178).
        /// </summary>
        public static (double U, double V, double Distance)? Project((double X, double Y, double Z) point, ViewfinderCamera camera)
        {
            var d = (X: point.X - camera.Eye.X, Y: point.Y - camera.Eye.Y, Z: point.Z - camera.Eye.Z);
            double Along((double X, double Y, double Z) axis) => d.X * axis.X + d.Y * axis.Y + d.Z * axis.Z;
            var depth = Along(camera.Forward);
            if (depth <= 0)
            {
                return null;
            }
            var half = depth * Math.Tan(camera.FovDeg * Math.PI / 360);
            var cropY = Thermal.ViewfinderCrop * camera.Aspect / Thermal.ViewfinderAspect;
            var u = (Along(camera.Right) / (half * camera.Aspect) / Thermal.ViewfinderCrop + 1) / 2;
            var v = (1 - Along(camera.Up) / half / cropY) / 2;
            return u < -0.1 || u > 1.1 || v < -0.1 || v > 1.1 ? null : ((double, double, double)?)(u, v, Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z));
        }

        /// <summary>The heat map as RGB bytes, <see cref="Cells"/> pixels, row by row from the top.</summary>
        public static byte[] HeatMap(ViewfinderView view)
        {
            var (w, h) = Cells;
            var rgb = new byte[w * h * 3];
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var c = Thermal.ViewfinderTemperature((x + 0.5) * Cell / ImageWidth, (y + 0.5) * Cell / Height, view);
                    ColourAt((c - view.MinC) / (view.MaxC - view.MinC)).CopyTo(rgb, (y * w + x) * 3);
                }
            }
            return rgb;
        }

        /// <summary>The iron palette at <paramref name="x"/> (0 to 1, clamped) as RGB bytes.</summary>
        public static byte[] ColourAt(double x) => Iron[(int)Math.Round(Math.Min(Math.Max(x, 0), 1) * 255)];

        /// <summary>
        /// The texts of <see cref="Thermal.ViewfinderTexts"/> with thermal.js's font sizes: tags, readouts, "Max", ΔT,
        /// "Reading saved", the hint, then the scale.
        /// </summary>
        public static IReadOnlyList<ViewfinderLine> Lines(ViewfinderView view, Func<string, double, double>? measure = null)
        {
            var visible = view.Spots.Count(s => s.U >= 0 && s.U <= 1 && s.V >= 0 && s.V <= 1);
            var looks = new List<(int Px, bool Centred, string Token)>();
            looks.AddRange(Enumerable.Repeat((Thermal.TagFontPx, true, "text"), visible));
            looks.AddRange(Enumerable.Repeat((Thermal.ReadoutFontPx, true, "text"), view.Spots.Count));
            looks.Add((20, false, "text"));
            if (visible > 1)
            {
                looks.Add((17, false, "text"));
            }
            if (view.Saved)
            {
                looks.Add((17, false, "accent-current"));
            }
            looks.Add((15, false, "text"));
            return Thermal.ViewfinderTexts(view, Width, Height, measure).Select((t, i) =>
            {
                var (px, centred, token) = i < looks.Count ? looks[i] : (14, false, "text"); // the scale
                return new ViewfinderLine(t.Text, t.X, t.Y, px, centred, token, i >= visible && i < visible + view.Spots.Count);
            }).ToList();
        }

        /// <summary>
        /// True in extreme heat and in snow: no source gives temperatures of the equipment on such days (docs/weather.md), so the
        /// viewfinder shows no absolute value, only differences.
        /// </summary>
        public static bool OnlyDifferences(RulesGame game) => game.Weather?.Id is "extreme_heat" or "snow";

        /// <summary>
        /// The texts of <see cref="Lines"/> without any temperature: the phase tags, the hottest joint, how much hotter it is at least, and
        /// a scale from cold to hot. The words are those of the pool's reading on such a day.
        /// </summary>
        public static IReadOnlyList<ViewfinderLine> Differences(ViewfinderView view, Func<string, double, double>? measure = null)
        {
            var spots = view.Spots.Where(s => s.U >= 0 && s.U <= 1 && s.V >= 0 && s.V <= 1).OrderByDescending(s => s.C).ToList();
            var lines = Thermal.ViewfinderLabels(view.Spots, ImageWidth, Height, measure).Tags
                .Select(t => new ViewfinderLine(t.Text, t.X, t.Y, Thermal.TagFontPx, true, "text")).ToList();
            var by = spots.Count > 1 ? (int)Math.Floor(spots[0].C - spots[1].C + 1e-9) : 0;
            var head = spots.Count == 0 ? "No joint in view" : by > 0 ? $"Hottest: {spots[0].Label}" : "No clear difference";
            lines.Add(new ViewfinderLine(head, 10, 28, 20, false, "text"));
            if (by > 0)
            {
                var others = string.Join(" and ", spots.Skip(1).Select(s => s.Label).OrderBy(l => l, StringComparer.Ordinal));
                lines.Add(new ViewfinderLine($"{spots[0].Label}: at least {by} K hotter than {others}", ImageWidth / 2.0, Height - 36,
                    Thermal.ReadoutFontPx, true, "text", row: true));
            }
            if (view.Saved)
            {
                lines.Add(new ViewfinderLine("● Reading saved", 10, 52, 17, false, "accent-current"));
            }
            lines.Add(new ViewfinderLine(view.Hint ?? "", 10, Height - 10, 15, false, "text"));
            lines.Add(new ViewfinderLine("hot", ImageWidth + 8, 20, 14, false, "text"));
            lines.Add(new ViewfinderLine("cold", ImageWidth + 8, Height - 12, 14, false, "text"));
            return lines;
        }
    }
}
