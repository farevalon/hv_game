#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// Things that are drawn together and move, hide and change their look together: the site, the fixed parts of a station, a
    /// group, a part that an effect changes, a cable that a step puts on or takes off, a ladder. One mesh per look is enough for
    /// each (<see cref="Meshes"/>): a station has about 100 pieces. Pure, in the pool's axes.
    /// </summary>
    public sealed class SceneDrawing
    {
        private readonly Func<ScenePose> _pose;
        private readonly Func<bool> _shown;
        private readonly Func<string?> _look;
        private readonly List<(Drawn What, ScenePose At)> _pieces = new List<(Drawn, ScenePose)>(); // in its own frame
        private readonly List<(SceneSign Sign, ScenePose At)> _signs = new List<(SceneSign, ScenePose)>();

        private SceneDrawing(string name, Func<ScenePose> pose, Func<bool>? shown = null, Func<string?>? look = null)
        {
            Name = name;
            _pose = pose;
            _shown = shown ?? (() => true);
            _look = look ?? (() => null);
        }

        /// <summary>A name for the scene.</summary>
        public string Name { get; }

        /// <summary>Where it is now, in the world.</summary>
        public ScenePose Pose => _pose();

        /// <summary>It is seen now.</summary>
        public bool Shown => _shown();

        /// <summary>The look that everything in it has now instead of its own, or null.</summary>
        public string? Look => _look();

        /// <summary>The signs in it that have a text, with their boards' places.</summary>
        public IReadOnlyList<(SceneSign Sign, ScenePose At)> Signs => _signs;

        /// <summary>It stands on the ground and never moves: the site, and the fixed parts of a station.</summary>
        public bool OnGround { get; private set; }

        /// <summary>The number of pieces.</summary>
        public int Pieces => _pieces.Count;

        /// <summary>
        /// The pieces joined into one mesh per look, in its own frame. Puffs of smoke are not among them: each must turn to the
        /// camera (<see cref="Puffs"/>).
        /// </summary>
        public Dictionary<string, ShapeMesh> Meshes(ShapeBook shapes)
        {
            var meshes = new Dictionary<string, ShapeMesh>();
            foreach (var (what, at) in _pieces.Where(p => !shapes.IsPuff(p.What.Shape)))
            {
                if (!meshes.TryGetValue(what.Look, out var mesh))
                {
                    mesh = meshes[what.Look] = new ShapeMesh();
                }
                mesh.Add(shapes.Mesh(what.Shape), at);
            }
            return meshes;
        }

        /// <summary>
        /// The pieces as the thermographic camera sees them (T-444, T-445), in its own frame: everything solid, and the wire mesh of the fence, which
        /// is drawn apart because one looks through it. Without the puffs, the pictures and what has no heat in the file.
        /// </summary>
        public (HeatMesh Solid, HeatMesh Fence) Heat(ShapeBook shapes, SceneFile scene, HeatWeather weather)
        {
            var (solid, fence) = (new HeatMesh(weather, scene.Light.ToSun), new HeatMesh(weather, scene.Light.ToSun));
            foreach (var (what, at) in _pieces)
            {
                if (what.Heat != null && !shapes.IsPuff(what.Shape) && scene.Heat[what.Heat] is { Kind: not HeatKind.Thermogram } mark)
                {
                    (scene.Looks[what.Look].Surface == SceneSurface.ChainLink ? fence : solid).Add(shapes.Mesh(what.Shape), what.Pose, at, Pose, mark);
                }
            }
            return (solid, fence);
        }

        /// <summary>The pieces on which snow lies (<see cref="SnowPlan.On"/>) as one mesh in its own frame; U is 1 where a rim hangs over the edge, else 0.</summary>
        public ShapeMesh Snow(ShapeBook shapes, SceneFile scene)
        {
            var mesh = new ShapeMesh();
            foreach (var (what, at) in _pieces)
            {
                if (!shapes.IsPuff(what.Shape) && SnowPlan.On(scene, what) is var kind && kind != SnowKind.None)
                {
                    mesh.AddMarked(shapes.Mesh(what.Shape), at, kind == SnowKind.Rim ? 1 : 0);
                }
            }
            return mesh;
        }

        /// <summary>The puffs of smoke: shape, look and place in its own frame.</summary>
        public IEnumerable<(string Shape, string Look, Point3 At)> Puffs(ShapeBook shapes) =>
            _pieces.Where(p => shapes.IsPuff(p.What.Shape)).Select(p => (p.What.Shape, p.What.Look, p.At.At));

        /// <summary>What is drawn of a station.</summary>
        public static List<SceneDrawing> Of(StationScene station)
        {
            var changed = new HashSet<string>(station.Station.Effects.SelectMany(e => e.Changes).Where(c => c.Part != null).Select(c => c.Part!));
            // Its picture comes with the thermal views (T-418); an empty white board would say something wrong.
            var pictures = new HashSet<string>(station.Station.Effects.SelectMany(e => e.Changes)
                .Where(c => c.Special == SceneSpecial.Thermogram && c.Part != null).Select(c => c.Part!));
            var fixedParts = new SceneDrawing("Fixed", () => station.Pose) { OnGround = true };
            fixedParts.Add(station.Station.Details, ScenePose.Origin);
            foreach (var piece in station.Station.Cables.Pieces)
            {
                fixedParts.Add(piece.Draw, ScenePose.Origin);
            }
            var all = new List<SceneDrawing> { fixedParts };
            var groups = station.Groups.ToDictionary(g => g, g => new SceneDrawing(g.Id, () => station.Pose.Of(g.Local), () => g.Shown));
            all.AddRange(groups.Values);
            foreach (var part in station.Parts.Where(p => !pictures.Contains(p.Id)))
            {
                if (changed.Contains(part.Id) || (part.Source is SceneStationPart { Hidden: true }))
                {
                    var own = new SceneDrawing(part.Id, () => part.World, () => part.Shown, () => part.Look);
                    own.Add(part, ScenePose.Origin);
                    all.Add(own);
                }
                else
                {
                    (part.Group == null ? fixedParts : groups[part.Group]).Add(part, part.Local);
                }
            }
            foreach (var cables in station.Station.Connections.GroupBy(c => (c.Until, c.After)))
            {
                if (cables.Key == (null, null))
                {
                    foreach (var cable in cables)
                    {
                        fixedParts.Add(cable.Draw, ScenePose.Origin);
                    }
                    continue;
                }
                var one = cables.First();
                var own = new SceneDrawing($"Connections until {one.Until ?? "-"} after {one.After ?? "-"}", () => station.Pose,
                    () => station.ShownConnections().Contains(one));
                foreach (var cable in cables)
                {
                    own.Add(cable.Draw, ScenePose.Origin);
                }
                all.Add(own);
            }
            foreach (var ladder in station.Ladders)
            {
                var own = new SceneDrawing($"Ladder {ladder.Source.Target}", () => ladder.World);
                own.Add(ladder.Source.Draw, ScenePose.Origin);
                all.Add(own);
            }
            all.RemoveAll(d => d._pieces.Count == 0);
            return all;
        }

        /// <summary>The yellow line on the ground. On its own: a run without the guided route hides it (T-446).</summary>
        public static SceneDrawing RouteLine(SiteScene site)
        {
            var line = new SceneDrawing("Route line", () => ScenePose.Origin) { OnGround = true };
            foreach (var part in site.Parts.Where(IsRoute))
            {
                line.Add(part, part.Local);
            }
            return line;
        }

        private static bool IsRoute(PlacedPart part) => part.Source is SceneSitePart { Kind: SceneSitePartKind.Route };

        /// <summary>What is drawn of the site in every run but the <see cref="RouteLine"/>; the trench covers are extra (<see cref="Trench"/>), and the props are model files.</summary>
        public static SceneDrawing Of(SceneFile scene, SiteScene site)
        {
            var all = new SceneDrawing("Site", () => ScenePose.Origin) { OnGround = true };
            foreach (var part in site.Parts.Where(p => !IsRoute(p)))
            {
                all.Add(part, part.Local);
            }
            all.Add(scene.Site.Details, ScenePose.Origin);
            foreach (var sign in scene.Site.Signs)
            {
                all.Add(sign.Draw, sign.Pose);
                all._signs.Add((sign.Sign, sign.Pose));
            }
            foreach (var piece in scene.Cables.Pieces)
            {
                all.Add(piece.Draw, ScenePose.Origin);
            }
            return all;
        }

        /// <summary>The covers of the cable trench of a run and their joints: one mesh per look, in the world.</summary>
        public static Dictionary<string, ShapeMesh> Trench(SceneFile scene, IReadOnlyList<string> cases, string? emergency)
        {
            var trench = scene.Cables.Trench;
            var covers = TrenchCovers.For(scene, cases, emergency);
            var (concrete, joints) = (new ShapeMesh(), new ShapeMesh());
            foreach (var c in covers)
            {
                concrete.Add(ShapeMesh.OfBox(new Point3(c.X1 - c.X0, trench.CoverM, c.Z1 - c.Z0)),
                    new ScenePose(new Point3((c.X0 + c.X1) / 2, trench.CoverM / 2, (c.Z0 + c.Z1) / 2)));
            }
            foreach (var (x, z, w, d) in TrenchCovers.Joints(covers))
            {
                joints.Add(ShapeMesh.OfBox(new Point3(w, JointM, d)), new ScenePose(new Point3(x, trench.CoverM + JointM / 2, z)));
            }
            return new Dictionary<string, ShapeMesh> { [trench.Look] = concrete, [trench.JointLook] = joints };
        }

        private const double JointM = 0.0004;

        private void Add(PlacedPart part, ScenePose at)
        {
            Add(part.Source.Draw ?? new List<Drawn>(), at);
            if (part.Source is SceneStationPart { Sign: { } sign })
            {
                _signs.Add((sign, at));
            }
        }

        private void Add(IEnumerable<Drawn> pieces, ScenePose at)
        {
            foreach (var piece in pieces)
            {
                _pieces.Add((piece, at.Of(piece.Pose)));
            }
        }
    }

    /// <summary>The meshes of the scene's shapes, each made once.</summary>
    public sealed class ShapeBook
    {
        private readonly SceneFile _scene;
        private readonly Dictionary<string, ShapeMesh> _meshes = new Dictionary<string, ShapeMesh>();

        /// <summary>The shapes of a scene.</summary>
        public ShapeBook(SceneFile scene) => _scene = scene;

        /// <summary>The mesh of a shape by its name.</summary>
        public ShapeMesh Mesh(string shape)
        {
            if (!_meshes.TryGetValue(shape, out var mesh))
            {
                mesh = _meshes[shape] = ShapeMesh.Of(_scene.Shapes[shape]);
            }
            return mesh;
        }

        /// <summary>The shape is a puff of smoke.</summary>
        public bool IsPuff(string shape) => _scene.Shapes[shape] is PuffShape;
    }
}
