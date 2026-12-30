#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The land outside the fence (T-417) from scene.json's <c>surroundings</c> as a few meshes, each one draw call: the grass with its ragged
    /// edges, the plants as cards with a picture, the building, the far houses and the overhead lines. Scenery only: no collider, nothing to aim
    /// at, and no live part for the rules. How a plant becomes a card is version 3's <c>Surroundings</c>, with its fixed numbers. Pure.
    /// </summary>
    public sealed class Land
    {
        /// <summary>Kinds of tone among the plants: a mesh each, as the tone is the material's colour.</summary>
        public const int Tones = 4;

        /// <summary>Side of a tile of the grass picture, metres.</summary>
        public const double GrassTileM = 3.2;

        /// <summary>Mean linear brightness of the grass picture; the colours are divided by it.</summary>
        public const double GrassMean = 0.55;

        /// <summary>Lines are drawn at least this thick for each metre of distance: about a pixel, else they would flicker.</summary>
        public const double ThicknessPerM = 0.0016;

        private readonly SceneSurroundings _land;

        /// <summary>The land of a scene.</summary>
        public Land(SceneFile scene)
        {
            _land = scene.Surroundings;
            for (var i = 0; i < Tones; i++)
            {
                Plants.Add(new LandMesh());
            }
            MakeGrass();
            MakeEdges();
            MakeTrees();
            MakeBushes();
            Coloured(_land.Building.TrimAndFarHouses);
            MakeWalls();
            Draw(_land.Lines.Feeder24kv, kind => GroundLook.Of(kind) == GroundKind.Line ? Line : Solid);
            Draw(_land.Lines.Background110kv, _ => Line); // far away in the haze: no snow is drawn on it, as in version 3
        }

        /// <summary>The grass; its places in the picture are the pool's x and z, metres.</summary>
        public LandMesh Grass { get; } = new LandMesh();

        /// <summary>The ragged edges of the grass on the gravel, from <see cref="PlantPictures"/>.</summary>
        public LandMesh Edges { get; } = new LandMesh();

        /// <summary>The plants by tone (<see cref="Tone"/>), from <see cref="PlantPictures"/>.</summary>
        public List<LandMesh> Plants { get; } = new List<LandMesh>();

        /// <summary>The building, the houses and the towers of the feeder in the colours of <see cref="Colours"/>: what may be snowy.</summary>
        public LandMesh Solid { get; } = new LandMesh();

        /// <summary>The building's plastered walls (T-476), with places in the picture of the plaster in metres: to the right as seen from outside, and the height.</summary>
        public LandMesh Walls { get; } = new LandMesh();

        /// <summary>The wires and insulators, on which no snow lies (<see cref="GroundKind.Line"/>), and the line far away, in the same colours.</summary>
        public LandMesh Line { get; } = new LandMesh();

        /// <summary>Every drawn part of the lines: its name, what it is and its corners in <see cref="Solid"/> or <see cref="Line"/>, from the first up to the last, without it.</summary>
        public List<(string Name, LineKind Kind, LandMesh Mesh, int From, int To)> LineParts { get; } = new List<(string, LineKind, LandMesh, int, int)>();

        /// <summary>The corners of <see cref="Line"/> that are conductors with load current: from the first up to the last, without it.</summary>
        public List<(int From, int To)> Conductors { get; } = new List<(int, int)>();

        /// <summary>The colours of <see cref="Solid"/> and <see cref="Line"/>.</summary>
        public ColourSheet Colours { get; } = new ColourSheet();

        /// <summary>The building, the houses and the lines as the thermographic camera sees them: only the conductors carry a load.</summary>
        public HeatMesh Heat(HeatWeather weather, Point3 toSun)
        {
            var mesh = new HeatMesh(weather, toSun);
            bool Live(int corner) => Conductors.Exists(c => corner >= c.From && corner < c.To);
            mesh.Add(Solid, new SceneHeat(HeatKind.Unloaded), _ => true);
            mesh.Add(Walls, new SceneHeat(HeatKind.Unloaded), _ => true);
            mesh.Add(Line, new SceneHeat(HeatKind.Unloaded), i => !Live(i));
            mesh.Add(Line, new SceneHeat(HeatKind.Conductor), Live);
            return mesh;
        }

        /// <summary>
        /// The colour of the meadow as version 3 shows it, on average, for a linear colour of the file (T-475): dark, because its renderer takes the corners of the mesh, which
        /// hold the colour over <see cref="GrassMean"/>, as sRGB.
        /// </summary>
        public static Vector3 Meadow(Vector3 colour) => LandMesh.Written(colour / (float)GrassMean) * (float)GrassMean * InTheSun;

        /// <summary>
        /// Red and blue a little darker than in version 3, whose sun adds less to dark colours than light does: between the sun and the shade (T-475). Not so the green, which was 4 to 14
        /// of 255 too low in the pictures: the meadow was brown.
        /// </summary>
        private static readonly Vector3 InTheSun = new Vector3(0.85f, 1.02f, 0.85f);

        /// <summary>
        /// The walls against what the scene file says: version 3 divides the slabs' colour by the mean of their patches (<see cref="SurfacePictures.Mean"/>), which the walls do not have,
        /// and the rest is measured in its pictures (T-475: 138 142 136 in the middle of the wall in the shade).
        /// </summary>
        public const double WallLight = 1.35;

        /// <summary>The colour of the walls on the picture of their look, linear, without that picture and its tint, where they are lightest.</summary>
        public Vector3 WallColour => LandMesh.Written(Wall(Shades.OrderByDescending(s => s.Colour.Y).First().Height)) * (float)(_land.Building.WallsGain * WallLight);

        /// <summary>How high the walls reach, metres.</summary>
        public float WallTopM => Shades[^1].Height;

        /// <summary>
        /// The light on the walls from the ground up to <see cref="WallTopM"/> as <paramref name="rows"/> gray bytes for Unity's detail map (twice the value times the
        /// picture): darker at the foot and below the roof.
        /// </summary>
        public byte[] WallShade(int rows)
        {
            var most = WallColour.Y / (float)(_land.Building.WallsGain * WallLight);
            return Enumerable.Range(0, rows).Select(i => (byte)Math.Round(127.5 * LandMesh.Written(Wall((i + 0.5f) / rows * WallTopM)).Y / most)).ToArray();
        }

        // The colours of the walls by height, from the lowest.
        private List<(float Height, Vector3 Colour)> Shades => _shades ??= _land.Building.Walls.Points
            .Select((p, i) => ((float)p.Y, LandMesh.Of(_land.Building.Walls.Palette[_land.Building.Walls.Colours[i]]))).Distinct().OrderBy(s => s.Item1).ToList();

        private List<(float Height, Vector3 Colour)>? _shades;

        private Vector3 Wall(float height)
        {
            var above = Shades.FindIndex(s => s.Height >= height);
            if (above <= 0)
            {
                return Shades[above < 0 ? Shades.Count - 1 : 0].Colour;
            }
            var (low, high) = (Shades[above - 1], Shades[above]);
            return Vector3.Lerp(low.Colour, high.Colour, (height - low.Height) / (high.Height - low.Height));
        }

        private void MakeWalls()
        {
            var walls = _land.Building.Walls;
            for (var i = 0; i < walls.Triangles.Count; i += 3)
            {
                var corners = new[] { walls.Triangles[i], walls.Triangles[i + 1], walls.Triangles[i + 2] }.Select(c => LandMesh.Of(walls.Points[c])).ToList();
                var normal = Vector3.Normalize(Vector3.Cross(corners[2] - corners[0], corners[1] - corners[0]));
                var right = Vector3.Cross(Vector3.UnitY, normal);
                var at = corners.Select(p => Walls.Corner(p, normal, new Vector2(Vector3.Dot(p, right), p.Y))).ToList();
                Walls.Triangle(at[0], at[1], at[2]);
            }
        }

        /// <summary>The linear colour of a kind of tone: darker or lighter, greener or yellower.</summary>
        public static Vector3 Tone(int kind)
        {
            var (bright, dry) = (kind / 2 == 0 ? 0.83 : 0.93, kind % 2 == 0 ? 0.25 : 0.75);
            return LandMesh.Written(new Vector3((float)(bright * (0.86 + 0.14 * dry)), (float)bright, (float)(bright * (0.95 - 0.15 * dry))));
        }

        private void MakeGrass()
        {
            foreach (var f in _land.Grass.Fields)
            {
                int At(double x, double z) => Grass.Corner(new Vector3((float)x, (float)_land.Grass.Y, (float)z), Vector3.UnitY, new Vector2((float)x, (float)z));
                var (a, b, c, d) = (At(f.X0, f.Z0), At(f.X1, f.Z0), At(f.X1, f.Z1), At(f.X0, f.Z1));
                Grass.Triangle(a, b, c);
                Grass.Triangle(a, c, d);
            }
        }

        // Where a field ends on the gravel; not at the land's end and not where two fields meet.
        private void MakeEdges()
        {
            const float half = 0.7f, deep = 0.32f; // metres
            const double end = 65; // behind the hedge
            var i = 0;
            var fields = _land.Grass.Fields;
            var far = fields.Max(f => f.X1);
            void Along(double x0, double z0, double x1, double z1, Vector3 towards, IReadOnlyList<PlantPictures.Region> pictures, double least)
            {
                var (from, to) = (new Vector3((float)x0, 0, (float)z0), new Vector3((float)x1, 0, (float)z1));
                var count = (int)Math.Ceiling(Vector3.Distance(from, to) / (2 * half));
                var step = (to - from) / count;
                for (var k = 0; k < count; k++, i++)
                {
                    var aside = pictures == PlantPictures.Fringes ? deep - 0.02f : 0.35f * (float)(Random(i, 92) - 0.5);
                    if (Random(i, 91) >= least)
                    {
                        Edges.Flat(from + step * (k + 0.5f) + towards * aside + Vector3.UnitY * 0.012f, step / 2, towards * deep, pictures[k % pictures.Count]);
                    }
                }
            }
            // The two long fields lie beside the site; the others are between them.
            var (west, east) = (fields.Where(f => f.X0 == -far).Max(f => f.X1), fields.Where(f => f.X1 == far).Min(f => f.X0));
            var between = fields.Where(f => f.X0 >= west && f.X1 <= east).ToList();
            var north = between.Where(f => f.Z0 == -far).Max(f => f.Z1);
            var south = between.Where(f => f.Z1 == far).Min(f => f.Z0);
            var road = between.Where(f => f.Z1 == far).OrderBy(f => f.X0).ToList();
            var (left, right) = (road[0].X1, road[1].X0);
            Along(west, north, east, north, Vector3.UnitZ, PlantPictures.Fringes, 0);
            Along(west, north, west, south, Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(east, north, east, south, -Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(west, south, left, south, -Vector3.UnitZ, PlantPictures.Fringes, 0);
            Along(right, south, east, south, -Vector3.UnitZ, PlantPictures.Fringes, 0);
            Along(left, south, left, end, Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(right, south, right, end, -Vector3.UnitX, PlantPictures.Fringes, 0);
            Along((left + right) / 2, south + 1, (left + right) / 2, end, Vector3.UnitX, PlantPictures.Strips, 0.25); // between the wheel tracks
        }

        private void MakeTrees()
        {
            void Facing(IReadOnlyList<Plant> plants, int salt, double wide, double high, IReadOnlyList<PlantPictures.Region> pictures)
            {
                for (var i = 0; i < plants.Count; i++)
                {
                    var p = plants[i];
                    var front = Vector3.Normalize(new Vector3((float)-p.X, 0, (float)-p.Z)); // the trainee never leaves the site
                    Plants[Kind(i, salt)].Card(Foot(p), front, (float)(wide * p.CrownRadius), (float)(high * p.Height), Pick(pictures, i));
                }
            }
            Facing(_land.Conifers, 31, 2.3, 1, PlantPictures.Conifers);
            Facing(_land.Trees, 11, 2.5, 1.06, PlantPictures.Trees);
            Facing(_land.Hedge, 12, 2, 1, PlantPictures.Hedges);
        }

        // Seen from many sides: each is two or three crossed cards with a picture on both faces.
        private void MakeBushes()
        {
            void Crossed(IReadOnlyList<Plant> plants, int salt, IReadOnlyList<PlantPictures.Region> pictures, int cards, double wide, double high)
            {
                for (var i = 0; i < plants.Count; i++)
                {
                    for (var k = 0; k < 2 * cards; k++)
                    {
                        var turn = Math.PI * k / cards + Math.PI * Random(i, 13);
                        Plants[Kind(i, salt)].Card(Foot(plants[i]), new Vector3((float)Math.Sin(turn), 0, (float)Math.Cos(turn)),
                            (float)(wide * plants[i].CrownRadius), (float)(high * plants[i].Height), Pick(pictures, i + k % cards), 2.2f);
                    }
                }
            }
            Crossed(_land.Bushes, 21, PlantPictures.Bushes, 3, 2.6, 1.15);
            Crossed(_land.TallGrass, 22, PlantPictures.Tufts, 2, 2.2, 1);
        }

        private void Coloured(SceneMesh mesh)
        {
            Vector3 Colour(int corner) => Trim(LandMesh.Of(mesh.Palette[mesh.Colours[corner]]));
            for (var i = 0; i < mesh.Triangles.Count; i += 3)
            {
                var (a, b, c) = (mesh.Triangles[i], mesh.Triangles[i + 1], mesh.Triangles[i + 2]);
                var (p, q, r) = (LandMesh.Of(mesh.Points[a]), LandMesh.Of(mesh.Points[b]), LandMesh.Of(mesh.Points[c]));
                var normal = Vector3.Normalize(Vector3.Cross(r - p, q - p)); // clockwise from outside, right-handed
                var uvs = Colours.Of(Colour(a), Colour(b), Colour(c));
                Solid.Triangle(Solid.Corner(p, normal, uvs[0]), Solid.Corner(q, normal, uvs[1]), Solid.Corner(r, normal, uvs[2]));
            }
        }

        // The roof and the frames, which version 3 corrects for its renderer (Surroundings.ForTheRenderer there).
        private const uint Roof = 0x9a9c9b, Frame = 0x7d8182;
        private static readonly Vector3[] AsWritten = { LandMesh.Linear(Roof), LandMesh.Linear(Frame), LandMesh.Linear(Frame) * 0.7f };

        /// <summary>The colour that version 3 shows for one of the building and the houses (T-475): the roof and the frames in their own, all others darker.</summary>
        public static Vector3 Trim(Vector3 colour) => AsWritten.Any(own => Vector3.Distance(colour, own) < 1e-3f) ? colour : LandMesh.Written(colour);

        /// <summary>How much lighter version 3 draws the feeder's copper and porcelain: this dull material neither glows nor mirrors the sky.</summary>
        public const float LiveGain = 1.75f, InsulatorGain = 1.6f;

        // Draws each part of a line into the mesh that `into` gives for its kind.
        private void Draw(PowerLine line, Func<LineKind, LandMesh> into)
        {
            const int steps = 12;
            void Part(string name, LineKind kind, Action<LandMesh> draw)
            {
                var mesh = into(kind);
                var first = mesh.Points.Count;
                draw(mesh);
                LineParts.Add((name, kind, mesh, first, mesh.Points.Count));
            }
            var steel = Colours.Of(Paint(line.Steel));
            foreach (var tower in line.Towers)
            {
                Part("Tower", LineKind.Steel, mesh =>
                {
                    foreach (var bar in line.Tower.Members)
                    {
                        var ends = new[] { LandMesh.Of(tower.Pose.Point(bar.From)), LandMesh.Of(tower.Pose.Point(bar.To)) };
                        mesh.Rod(ends, i => Thickness(ends[i], bar.Thickness), steel);
                    }
                });
            }
            foreach (var wire in line.Wires)
            {
                var points = Enumerable.Range(0, steps + 1).Select(i => Hanging(wire, (float)i / steps)).ToList();
                Part(wire.Name, LineKind.Conductor, mesh =>
                    mesh.Rod(points, i => Thickness(points[i], wire.Live ? 0.03 : 0.02), Colours.Of(wire.Live ? Paint(line.Live) * LiveGain : Paint(line.Earth))));
                if (wire.Live)
                {
                    Conductors.Add((LineParts[^1].From, LineParts[^1].To));
                }
            }
            foreach (var s in line.Strings)
            {
                var (from, to) = (LandMesh.Of(s.From), LandMesh.Of(s.To));
                var close = from.Length() < 40;
                var rings = close ? 9 : 2; // wide and narrow in turn: four sheds
                Part("Insulator string", LineKind.Insulator, mesh => mesh.Rod(Enumerable.Range(0, rings).Select(i => Vector3.Lerp(from, to, i / (rings - 1f))).ToList(),
                    i => (float)(s.DiameterM * (!close ? 1 : i % 8 == 0 ? 0.1 : i % 2 == 0 ? 0.4 : 1)), Colours.Of(Paint(line.Insulator) * InsulatorGain), close ? 6 : 3));
            }
        }

        /// <summary>The point of a wire at <paramref name="t"/>, 0 to 1 (docs/scene-data.md).</summary>
        public static Vector3 Hanging(LineWire wire, float t) =>
            Vector3.Lerp(LandMesh.Of(wire.From), LandMesh.Of(wire.To), t) - new Vector3(0, (float)(4 * wire.SagM * t * (1 - t)), 0);

        private static Vector3 Paint(string hex) => LandMesh.Linear(hex);

        private static float Thickness(Vector3 p, double real) => (float)Math.Max(real, ThicknessPerM * Math.Sqrt(p.X * p.X + p.Z * p.Z));

        private static Vector3 Foot(Plant p) => new Vector3((float)p.X, -0.02f, (float)p.Z);

        private static int Kind(int i, int salt) => (Random(i, salt) < 0.5 ? 0 : 2) + (Random(i, salt + 100) < 0.5 ? 0 : 1);

        private static PlantPictures.Region Pick(IReadOnlyList<PlantPictures.Region> pictures, int i)
        {
            var picture = pictures[(int)(Random(i, 14) * pictures.Count) % pictures.Count];
            return Random(i, 15) < 0.5 ? picture : picture.Mirrored;
        }

        /// <summary>A fixed number of 0-1 for item <paramref name="i"/>.</summary>
        internal static double Random(int i, int salt)
        {
            unchecked
            {
                var h = (uint)i * 374761393u + (uint)salt * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return (h ^ (h >> 13)) / 4294967296.0;
            }
        }
    }

    /// <summary>What a drawn part of a line is; it decides whether snow lies on it (<see cref="SnowPlan.Holds(LineKind)"/>). Version 3's enum of the same name.</summary>
    public enum LineKind
    {
        /// <summary>The lattice towers.</summary>
        Steel,

        /// <summary>Every wire: the live phases and jumpers, and the earth wire.</summary>
        Conductor,

        /// <summary>The strings of insulator sheds.</summary>
        Insulator,
    }

    /// <summary>The pictures of the grass (T-417), as version 3's <c>Surroundings</c> paints them. Pure, and slow enough for a thread of its own.</summary>
    public static class LandPictures
    {
        /// <summary>Side of the grass picture, pixels.</summary>
        public const int GrassSize = 512;

        /// <summary>Side of the picture of the patches, pixels.</summary>
        public const int PatchSize = 512;

        /// <summary>How much of the colour comes from the patches; the blades keep the rest.</summary>
        public const float PatchShare = 0.4f;

        /// <summary>
        /// Many short blades, green and dry ones, RGBA in sRGB with a linear mean of <see cref="Land.GrassMean"/> in every channel, seamless. No
        /// blade stands out: a single dark or light spot would show as a pattern of dots.
        /// </summary>
        public static byte[] Grass()
        {
            const int n = GrassSize;
            static int Wrap(double v) => ((int)Math.Floor(v) % n + n) % n;
            var texels = new Vector3[n * n];
            for (var i = 0; i < texels.Length; i++)
            {
                texels[i] = new Vector3(0.5f, 0.5f, 0.5f);
            }
            for (var blade = 0; blade < 60000; blade++)
            {
                var (x, y, angle) = (Land.Random(blade, 1) * n, Land.Random(blade, 2) * n, 2 * Math.PI * Land.Random(blade, 3));
                var length = 6 + 12 * Land.Random(blade, 6);
                var light = (float)(0.3 + 0.35 * Land.Random(blade, 4) + 0.2 * Noise(x / 32, y / 32, 7, n / 32));
                var colour = Land.Random(blade, 5) < 0.2 ? new Vector3(1.22f, 1.08f, 1) : new Vector3(0.95f, 1.02f, 0.98f);
                var turn = Land.Random(blade, 8) - 0.5;
                for (var t = 0.0; t < length; t++)
                {
                    var bend = angle + 0.05 * t * turn;
                    var at = Wrap(y + t * Math.Cos(bend)) * n + Wrap(x + t * Math.Sin(bend));
                    texels[at] = Vector3.Lerp(texels[at], colour * light * (float)(0.75 + 0.5 * t / length), 0.6f);
                }
            }
            var sum = Vector3.Zero;
            foreach (var t in texels)
            {
                sum += t;
            }
            var gain = Vector3.One * (float)Land.GrassMean * texels.Length / sum;
            return Bytes(texels.Select(t => t * gain), 255);
        }

        /// <summary>
        /// The large patches of dry and fresh grass over the land from −<paramref name="half"/> to <paramref name="half"/> metres each way (the
        /// lowest row is the lowest z), drawn over the grass with an opacity of <see cref="PatchShare"/>. <paramref name="grass"/> are the
        /// file's three colours: grass, dry, fresh.
        /// </summary>
        public static byte[] Patches(IReadOnlyList<string> grass, double half)
        {
            var (own, dry, fresh) = (LandMesh.Linear(grass[0]), LandMesh.Linear(grass[1]), LandMesh.Linear(grass[2]));
            return Bytes(Enumerable.Range(0, PatchSize * PatchSize).Select(i =>
            {
                double x = ((i % PatchSize + 0.5) / PatchSize * 2 - 1) * half, z = ((i / PatchSize + 0.5) / PatchSize * 2 - 1) * half;
                return (Land.Meadow(GrassAt(x, z, own, dry, fresh)) - Land.Meadow(own) * (1 - PatchShare)) / PatchShare;
            }), (byte)Math.Round(255 * PatchShare));
        }

        /// <summary>The grass's colour at a place, linear: large dry patches, fresh green ones, and small darker and lighter ones.</summary>
        public static Vector3 GrassAt(double x, double z, Vector3 own, Vector3 dryGrass, Vector3 freshGrass)
        {
            var dry = Math.Clamp(1.5 * Noise(x / 19, z / 19, 51) + 0.7 * Noise(x / 5, z / 5, 52) - 0.62, 0, 1);
            var fresh = Math.Clamp(2.2 * Noise(x / 11, z / 11, 56) - 1.2, 0, 1) * (1 - dry);
            var colour = Vector3.Lerp(Vector3.Lerp(own, dryGrass, (float)dry), freshGrass, (float)(0.7 * fresh));
            return colour * (float)(0.68 + 0.26 * Noise(x / 31, z / 31, 53) + 0.24 * Noise(x / 4.3, z / 4.3, 57) + 0.16 * Noise(x / 2.1, z / 2.1, 58));
        }

        private static byte[] Bytes(IEnumerable<Vector3> colours, byte alpha) =>
            colours.SelectMany(c => new[] { LandMesh.Byte(c.X), LandMesh.Byte(c.Y), LandMesh.Byte(c.Z), alpha }).ToArray();

        // Smooth noise, 0-1; it repeats after `period` steps if that is given.
        private static double Noise(double x, double y, int salt, int period = 0)
        {
            var (ix, iy) = ((int)Math.Floor(x), (int)Math.Floor(y));
            var (fx, fy) = (x - ix, y - iy);
            (fx, fy) = (fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy));
            double At(int i, int k) => Land.Random(period > 0 ? i % period + 1000 * (k % period) : i + 100003 * k, salt);
            var top = At(ix, iy) + (At(ix + 1, iy) - At(ix, iy)) * fx;
            return top + (At(ix, iy + 1) + (At(ix + 1, iy + 1) - At(ix, iy + 1)) * fx - top) * fy;
        }
    }
}
