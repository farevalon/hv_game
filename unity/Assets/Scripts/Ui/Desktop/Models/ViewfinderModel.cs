#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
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
        /// <summary>Create it; <paramref name="covers"/>: something solid stands between the camera (first) and a joint, which then has no reading.</summary>
        public ThermalSource(double ambientCelsius, IReadOnlyList<ThermalJoint> joints, bool saved,
            Func<(double X, double Y, double Z), (double X, double Y, double Z), bool>? covers = null)
        {
            Covers = covers ?? ((_, _) => false);
            AmbientCelsius = ambientCelsius;
            Joints = joints;
            Saved = saved;
        }

        /// <summary>Temperature of the surroundings.</summary>
        public double AmbientCelsius { get; }

        /// <summary>The joints.</summary>
        public IReadOnlyList<ThermalJoint> Joints { get; }

        /// <summary>Something solid stands between the first place and the second.</summary>
        public Func<(double X, double Y, double Z), (double X, double Y, double Z), bool> Covers { get; }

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

        /// <summary>Height as a share of the view's (hud.js:152), as in version 3.</summary>
        public const double HeightShare = 0.34;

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

        /// <summary>
        /// Rain falls that infrared does not get through (docs/safety-basis.md, "Weather and thermography"): the camera gives no reading of
        /// a joint until the rain has stopped here (the pool's question at C12) or the storm has passed.
        /// </summary>
        public static bool Rains(RulesGame game) =>
            game.Weather is { } weather && !game.WeatherStopped && (HeatWeather.Of(weather.Id).Veil || game.StormActive);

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
            var rains = Rains(game);
            foreach (var station in thermal)
            {
                foreach (var spot in station.Joints)
                {
                    if (!rains && Project(spot.At, camera) is { } at && !station.Covers(camera.Eye, spot.At))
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
        public static byte[] HeatMap(ViewfinderView view) => HeatMap(view, new byte[Cells.X * Cells.Y * 3]);

        /// <summary><see cref="HeatMap(ViewfinderView)"/> into <paramref name="rgb"/>, which it returns: drawn every frame, so nothing is thrown away.</summary>
        public static byte[] HeatMap(ViewfinderView view, byte[] rgb)
        {
            var (w, h) = Cells;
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

        /// <summary>
        /// The measured joints alone as RGBA bytes, <see cref="Cells"/> pixels: clear where they warm the picture by nothing, opaque from
        /// <see cref="JointK"/> kelvin on. It lies over the picture of the whole site, which then has the same scale (<see cref="OwnScale"/>).
        /// </summary>
        public static byte[] Joints(ViewfinderView view) => Joints(view, new byte[Cells.X * Cells.Y * 4]);

        /// <summary><see cref="Joints(ViewfinderView)"/> into <paramref name="rgba"/>, which it returns.</summary>
        public static byte[] Joints(ViewfinderView view, byte[] rgba)
        {
            var (w, h) = Cells;
            var none = Thermal.ViewfinderViewFor(new List<ViewfinderSpot>(), view.AmbientC, false);
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var (u, v) = ((x + 0.5) * Cell / ImageWidth, (y + 0.5) * Cell / Height);
                    var c = Thermal.ViewfinderTemperature(u, v, view);
                    var i = (y * w + x) * 4;
                    ColourAt((c - view.MinC) / (view.MaxC - view.MinC)).CopyTo(rgba, i);
                    rgba[i + 3] = (byte)Math.Round(255 * Math.Clamp((c - Thermal.ViewfinderTemperature(u, v, none)) / JointK, 0, 1));
                }
            }
            return rgba;
        }

        /// <summary>From this rise on a measured joint covers the picture behind it, K.</summary>
        public const double JointK = 4;

        /// <summary>A measured joint is in the image.</summary>
        public static bool ShowsJoint(ViewfinderView view) => view.Spots.Any(s => s.U >= 0 && s.U <= 1 && s.V >= 0 && s.V <= 1);

        /// <summary>The ends of the station's own even scale over its air temperature, K, while a measured joint is in the image; else null.</summary>
        public static (double From, double To)? OwnScale(ViewfinderView view) =>
            ShowsJoint(view) ? (view.MinC - view.AmbientC, view.MaxC - view.AmbientC) : null;

        /// <summary>The vertical field of view, degrees, of a camera that sees just the image of <see cref="Project"/>.</summary>
        public static double HeatFovDeg(double fovDeg, double aspect) =>
            Math.Atan(Math.Tan(fovDeg * Math.PI / 360) * Thermal.ViewfinderCrop * aspect / Thermal.ViewfinderAspect) * 360 / Math.PI;

        /// <summary>
        /// The texts over the picture of the whole site (T-444): no temperature, no hottest place, and what such a picture cannot show;
        /// <paramref name="veiled"/>: the falling rain hides everything, so there is no reading and nothing to point at.
        /// </summary>
        public static IReadOnlyList<ViewfinderLine> SiteLines(ViewfinderView view, bool veiled)
        {
            var lines = new List<ViewfinderLine> { new ViewfinderLine("Shows heat, not voltage", 10, 28, 20, false, "text") };
            if (veiled)
            {
                lines.Add(new ViewfinderLine("Heavy rain: no clear picture", 10, 54, 18, false, "text"));
            }
            else
            {
                if (view.Saved)
                {
                    lines.Add(new ViewfinderLine("● Reading saved", 10, 52, 17, false, "accent-current"));
                }
                lines.Add(new ViewfinderLine(view.Hint ?? "", 10, Height - 10, 15, false, "text"));
            }
            lines.Add(new ViewfinderLine("hot", ImageWidth + 8, 20, 14, false, "text"));
            lines.Add(new ViewfinderLine("cold", ImageWidth + 8, Height - 12, 14, false, "text"));
            return lines;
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
