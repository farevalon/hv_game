#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>
    /// What the panels need from the scene data of a run (T-418): the space each station fills, the kiosk's screen and lamp,
    /// the picture of C06 and the joints that the thermographic camera measures (C12). All places are in Unity's axes
    /// (<see cref="SceneAxes"/>). Pure; <c>SceneWorld</c> makes objects of it.
    /// </summary>
    public sealed class SceneLinks
    {
        private readonly SceneRun _run;
        private readonly HashSet<int> _saved = new HashSet<int>();
        private List<ThermalSource> _thermal;

        /// <summary>The links of <paramref name="run"/>.</summary>
        public SceneLinks(SceneRun run)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            foreach (var station in run.Stations)
            {
                Screen ??= station.Parts.FirstOrDefault(p => p.Source is SceneStationPart { Kind: SceneStationPartKind.Screen });
                Thermogram ??= Changes(station, SceneSpecial.Thermogram).Where(c => c.Part != null).Select(c => station.Part(c.Part!)).FirstOrDefault();
                if (station.Station.AlarmLamp is { } lamp)
                {
                    Lamp = station.Part(lamp.Part);
                    LampLit = lamp.Lit;
                }
            }
            _thermal = Measured();
        }

        /// <summary>The kiosk's screen, or null in a run without an emergency.</summary>
        public PlacedPart? Screen { get; }

        /// <summary>The kiosk's alarm lamp, or null.</summary>
        public PlacedPart? Lamp { get; }

        /// <summary>The lamp's colour while it is lit, "#rrggbb".</summary>
        public string LampLit { get; } = "";

        /// <summary>The part that shows the heat picture once C06's window is open, or null.</summary>
        public PlacedPart? Thermogram { get; }

        /// <summary>A place of the rules in the scene.</summary>
        public static Point3 At(double x, double y, double z) => SceneAxes.Point(new Point3(x, y, z));

        /// <summary>The place of <paramref name="part"/> now, <paramref name="ahead"/> metres before its front (+z in the file).</summary>
        public static ScenePose Before(PlacedPart part, double ahead) => SceneAxes.Pose(part.World.Of(new ScenePose(new Point3(0, 0, ahead))));

        /// <summary>The space that the parts of station <paramref name="index"/> fill; cables and the ladder do not count.</summary>
        public Extent Bounds(int index)
        {
            var points = new List<Point3>();
            foreach (var part in _run.Stations[index].Parts)
            {
                if (part.Body() is not { } box)
                {
                    points.Add(part.World.At);
                    continue;
                }
                var (w, h, d) = (box.Size.X / 2, box.Size.Y / 2, box.Size.Z / 2);
                for (var corner = 0; corner < 8; corner++)
                {
                    points.Add(box.Pose.Point(new Point3((corner & 1) == 0 ? -w : w, (corner & 2) == 0 ? -h : h, (corner & 4) == 0 ? -d : d)));
                }
            }
            return SceneAxes.Extent(new Extent(new Point3(points.Min(p => p.X), points.Min(p => p.Y), points.Min(p => p.Z)),
                new Point3(points.Max(p => p.X), points.Max(p => p.Y), points.Max(p => p.Z))));
        }

        /// <summary>An effect of a step has run: the camera keeps its reading at the joint (C12).</summary>
        public void OnEffect(int index, string target)
        {
            if (Changes(_run.Stations[index], SceneSpecial.SaveReading, target).Any())
            {
                _saved.Add(index);
                _thermal = Measured();
            }
        }

        /// <summary>The joints that the thermographic camera measures.</summary>
        public IReadOnlyList<ThermalSource> Thermal => _thermal;

        private List<ThermalSource> Measured() => _run.Stations.Select((station, i) => (Station: station, Index: i))
            .Where(s => s.Station.Entry.Thermal != null)
            .Select(s => new ThermalSource(s.Station.Entry.Thermal!.AmbientCelsius, s.Station.Entry.Thermal.Spots.Select(spot =>
            {
                var at = SceneAxes.Point(s.Station.Pose.Point(spot.At));
                return new ThermalJoint(spot.Label, spot.Celsius, (at.X, at.Y, at.Z));
            }).ToList(), _saved.Contains(s.Index))).ToList();

        /// <summary>
        /// The red pieces of the lamp, around its middle: what shines when it is lit. By look, with the share of light: the
        /// grooves are darker than the lens.
        /// </summary>
        public Dictionary<string, (ShapeMesh Mesh, double Light)> Lens()
        {
            var lens = new Dictionary<string, (ShapeMesh Mesh, double Light)>();
            if (Lamp == null)
            {
                return lens;
            }
            var shapes = new ShapeBook(_run.File);
            var middle = (Lamp.Source.Size?.Y ?? 0) / 2;
            var red = (Lamp.Source.Draw ?? new List<Drawn>()).Select(piece => (Piece: piece, Colour: Rgb(_run.File.Looks[piece.Look].Colour)))
                .Where(p => p.Colour.R > 3 * p.Colour.G).ToList();
            foreach (var (piece, colour) in red)
            {
                if (!lens.TryGetValue(piece.Look, out var part))
                {
                    lens[piece.Look] = part = (new ShapeMesh(), colour.R / (double)red.Max(p => p.Colour.R));
                }
                var at = piece.Pose.At;
                part.Mesh.Add(shapes.Mesh(piece.Shape), new ScenePose(new Point3(at.X, at.Y - middle, at.Z), piece.Pose.Turn));
            }
            return lens;
        }

        /// <summary>The lamp's middle in its own frame, metres above its place.</summary>
        public double LampMiddle => (Lamp?.Source.Size?.Y ?? 0) / 2;

        private static (int R, int G, int B) Rgb(string hex) =>
            (Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16));

        private static IEnumerable<SceneChange> Changes(StationScene station, SceneSpecial special, string? target = null) =>
            station.Station.Effects.Where(e => target == null || e.Target == target).SelectMany(e => e.Changes).Where(c => c.Special == special);
    }
}
