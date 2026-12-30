#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// The land outside the fence (T-380): grass, a gravel road to the gate, bushes, a treeline that keeps clear of the lines,
    /// and the plain auxiliary building at the end of the main cable trench. Scenery that nobody reaches: no colliders,
    /// nothing to aim at, no text. The same at every start. Pure (no Godot types).
    /// </summary>
    public sealed class Surroundings
    {
        /// <summary>The grass begins this far outside the fence, and lies this high (over the gravel around the site), metres.</summary>
        public const double GravelRimM = 1.5, GrassY = 0.02;

        /// <summary>Width of the gravel road from the gate, metres.</summary>
        public const double RoadW = 4.6;

        /// <summary>Side of a square of the grass with its own colour beside the section, how slowly the squares grow away from it, and side of a tile of the texture, metres.</summary>
        public const double CellM = 1.8, CellGrowthM = 14, GrassTileM = 3.2;

        /// <summary>Side of the grass texture, px.</summary>
        public const int GrassSize = 512;

        /// <summary>Mean linear brightness of the texture: the colours below are divided by it.</summary>
        public const double GrassMean = 0.55;

        /// <summary>The grass's own colour, sRGB: green, and dry in places (`SceneLightTests` compares it with the gravel).</summary>
        public const uint Grass = 0x647343, DryGrass = 0x7c7650, FreshGrass = 0x5b7a3a;

        /// <summary>Trees stay this far from the middle of the 24 kV line, the 110 kV line and the road, metres.</summary>
        public const double Clear24M = 7, Clear110M = 14, ClearRoadM = 6;

        /// <summary>The hedge stands this far from the middle of the site, metres: before the trees, so that they do not end in the haze.</summary>
        public const double HedgeM = 57;

        internal const uint Roof = 0x9a9c9b, RoofEdge = 0x7d8182;
        private const uint Wall = 0xf2eee4, Plinth = 0x9a9890, Door = 0xa9b0b0, Slit = 0x4f5455;

        /// <summary>The slits of the building's ventilation grille and of its door.</summary>
        private const int Slits = 9;

        /// <summary>Houses and barns far beyond the hedge: direction and distance from the middle of the site, half length and half width, metres, and the turn.</summary>
        internal static readonly (double Degrees, double Far, double Length, double Width, double Turn, uint Wall, uint Roof)[] Farm =
        {
            (201, 79, 7, 4.2, 0.4, 0x9d9584, 0x7a4636), (207.5, 84, 9, 5, 1.2, 0x83745f, 0x5f5f5e), (327, 78, 6.5, 4, -0.5, 0xa39b8b, 0x74412f),
        };

        /// <summary>A tree or bush: where it stands, its height and the radius of its crown, metres.</summary>
        public readonly record struct Plant(double X, double Z, double HeightM, double RadiusM, bool Conifer);

        /// <summary>A flat piece of land, world x and z, metres.</summary>
        public readonly record struct Field(double X0, double X1, double Z0, double Z1);

        private readonly double _half;
        private readonly double _gateX;

        /// <summary>The land around a section of half side <paramref name="half"/> whose gate is at x = <paramref name="gateX"/>.</summary>
        public Surroundings(double half, double gateX)
        {
            (_half, _gateX) = (half, gateX);
            Trees = PlantTrees().ToList();
            Bushes = PlantBushes().ToList();
            Hedge = PlantHedge().ToList();
            Tufts = PlantTufts().ToList();
        }

        /// <summary>The treeline.</summary>
        public IReadOnlyList<Plant> Trees { get; }

        /// <summary>The bushes between the fence and the trees.</summary>
        public IReadOnlyList<Plant> Bushes { get; }

        /// <summary>The undergrowth in front of the trees, almost all around: it hides where the land ends in the haze.</summary>
        public IReadOnlyList<Plant> Hedge { get; }

        /// <summary>Tall grass along the edges of the gravel.</summary>
        public IReadOnlyList<Plant> Tufts { get; }

        /// <summary>The auxiliary building (T2 and the low-voltage distribution of the diagram), where the main trench ends.</summary>
        public Box Building
        {
            get
            {
                var x = _half + 3.4;
                return new Box(new Vector3((float)x, 0, -2.2f), new Vector3((float)x + 5, 3.1f, 3.4f));
            }
        }

        /// <summary>The roof's top over the walls' top, metres.</summary>
        public const float RoofThickM = 0.22f;

        /// <summary>A box of scenery.</summary>
        public readonly record struct Box(Vector3 Min, Vector3 Max);

        /// <summary>The grass: all around except the section with its rim and the road.</summary>
        public IEnumerable<Field> Fields
        {
            get
            {
                var (far, rim) = (SiteDimensions.SurroundingsM / 2, _half + GravelRimM);
                yield return new Field(-far, -rim, -far, far);
                yield return new Field(rim, far, -far, far);
                yield return new Field(-rim, rim, -far, -rim);
                yield return new Field(-rim, _gateX - RoadW / 2, rim, far);
                yield return new Field(_gateX + RoadW / 2, rim, rim, far);
            }
        }

        /// <summary>Adds the grass to <paramref name="mesh"/>, with patches of dry grass.</summary>
        public void DrawGrass(SceneryMesh mesh)
        {
            // The same lines through all fields: no gap where two of them meet. Close to the section they are close together.
            var (left, right, rim, far) = (_gateX - RoadW / 2, _gateX + RoadW / 2, _half + GravelRimM, SiteDimensions.SurroundingsM / 2);
            var (xs, zs) = (Lines(-far, -rim, left, right, rim, far), Lines(-far, -rim, rim, far));
            foreach (var f in Fields)
            {
                var (x, z) = (xs.Where(v => v >= f.X0 && v <= f.X1).ToList(), zs.Where(v => v >= f.Z0 && v <= f.Z1).ToList());
                var first = mesh.Vertices.Count;
                foreach (var atX in x)
                {
                    foreach (var atZ in z)
                    {
                        // The texture is stretched a little here and squeezed there, so that its tiles do not line up.
                        var (u, v) = (atX + 1.1 * (Noise(atX / 8, atZ / 8, 54) - 0.5), atZ + 1.1 * (Noise(atX / 8, atZ / 8, 55) - 0.5));
                        mesh.Corner(new Vector3((float)atX, (float)GrassY, (float)atZ), Vector3.UnitY, GrassAt(atX, atZ) / (float)GrassMean,
                            new Vector2((float)(u / GrassTileM), (float)(v / GrassTileM)));
                    }
                }
                for (var i = 0; i + 1 < x.Count; i++)
                {
                    for (var k = 0; k + 1 < z.Count; k++)
                    {
                        var a = first + i * z.Count + k;
                        mesh.Triangle(a, a + 1, a + z.Count + 1);
                        mesh.Triangle(a, a + z.Count + 1, a + z.Count);
                    }
                }
            }
        }

        /// <summary>The lines of the grass mesh along one axis: <paramref name="fixedAt"/> and more between them, wider apart far away.</summary>
        private List<double> Lines(params double[] fixedAt)
        {
            var lines = new List<double>();
            for (var i = 0; i + 1 < fixedAt.Length; i++)
            {
                var (from, to) = (fixedAt[i], fixedAt[i + 1]);
                double Dense(double v) => Math.Abs(v) < _half ? v / CellM // the integral of 1 / the width of a cell
                    : Math.Sign(v) * (_half / CellM + CellGrowthM / CellM * Math.Log(1 + (Math.Abs(v) - _half) / CellGrowthM));
                var (a, b) = (Dense(from), Dense(to));
                var n = Math.Max(1, (int)Math.Ceiling(b - a));
                lines.Add(from);
                for (var k = 1; k < n; k++)
                {
                    var d = a + (b - a) * k / n;
                    var near = _half / CellM;
                    lines.Add(Math.Abs(d) < near ? d * CellM
                        : Math.Sign(d) * (_half + CellGrowthM * (Math.Exp((Math.Abs(d) - near) * CellM / CellGrowthM) - 1)));
                }
            }
            lines.Add(fixedAt[^1]);
            return lines;
        }

        /// <summary>
        /// The grass's own colour at a place, linear: large dry patches, fresh green ones, and small darker and lighter ones. The
        /// mean stays close to <see cref="Grass"/>.
        /// </summary>
        public static Vector3 GrassAt(double x, double z)
        {
            var dry = Math.Clamp(1.5 * Noise(x / 19, z / 19, 51) + 0.7 * Noise(x / 5, z / 5, 52) - 0.62, 0, 1);
            var fresh = Math.Clamp(2.2 * Noise(x / 11, z / 11, 56) - 1.2, 0, 1) * (1 - dry);
            var colour = Vector3.Lerp(SceneryMesh.Colour(Grass), SceneryMesh.Colour(DryGrass), (float)dry);
            colour = Vector3.Lerp(colour, SceneryMesh.Colour(FreshGrass), (float)(0.7 * fresh));
            return colour * (float)(0.68 + 0.26 * Noise(x / 31, z / 31, 53) + 0.24 * Noise(x / 4.3, z / 4.3, 57) + 0.16 * Noise(x / 2.1, z / 2.1, 58));
        }

        /// <summary>
        /// Adds the ragged edges of the grass where it meets the gravel, and the thin grass between the wheel tracks of the
        /// road. They lie on the gravel beside the grass, so nothing flickers.
        /// </summary>
        public void DrawEdges(SceneryMesh mesh)
        {
            const float half = 0.7f, deep = 0.32f; // metres
            var (rim, i) = (_half + GravelRimM, 0);
            void Along(double x0, double z0, double x1, double z1, Vector3 towards, IReadOnlyList<PlantPictures.Region> pictures, double least)
            {
                var (from, to) = (new Vector3((float)x0, 0, (float)z0), new Vector3((float)x1, 0, (float)z1));
                var count = (int)Math.Ceiling(Vector3.Distance(from, to) / (2 * half));
                var step = (to - from) / count;
                for (var k = 0; k < count; k++, i++)
                {
                    var middle = from + step * (k + 0.5f) + towards * (pictures == PlantPictures.Fringes ? deep - 0.02f : 0.35f * (float)(Random(i, 92) - 0.5));
                    if (Random(i, 91) >= least)
                    {
                        Vector3 Colour(Vector3 p) => GrassAt(p.X, p.Z) / (float)GrassMean;
                        var picture = pictures[k % pictures.Count];
                        mesh.Flat(middle + Vector3.UnitY * 0.012f, step / 2, towards * deep, picture, Colour(from + step * k), Colour(from + step * (k + 1)));
                    }
                }
            }
            var (left, right) = (_gateX - RoadW / 2, _gateX + RoadW / 2);
            Along(-rim, -rim, rim, -rim, Vector3.UnitZ, PlantPictures.Fringes, 0);
            Along(-rim, -rim, -rim, rim, Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(rim, -rim, rim, rim, -Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(-rim, rim, left, rim, -Vector3.UnitZ, PlantPictures.Fringes, 0);
            Along(right, rim, rim, rim, -Vector3.UnitZ, PlantPictures.Fringes, 0);
            Along(left, rim, left, HedgeM + 8, Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(right, rim, right, HedgeM + 8, -Vector3.UnitX, PlantPictures.Fringes, 0);
            Along(_gateX, rim + 1, _gateX, HedgeM + 8, Vector3.UnitX, PlantPictures.Strips, 0.25);
        }

        /// <summary>
        /// The grass texture: many short blades, green and dry ones, linear RGB with a mean of <see cref="GrassMean"/> in every
        /// channel, seamless. No blade stands out: a single dark or light spot would show as a pattern of dots.
        /// </summary>
        public static byte[] PaintGrass()
        {
            const int n = GrassSize;
            var texels = new Vector3[n * n];
            Array.Fill(texels, new Vector3(0.5f));
            for (var blade = 0; blade < 60000; blade++)
            {
                var (x, y, angle) = (Random(blade, 1) * n, Random(blade, 2) * n, 2 * Math.PI * Random(blade, 3));
                var length = 6 + 12 * Random(blade, 6);
                var clump = Noise(x / 32, y / 32, 7, n / 32);
                var light = (float)(0.3 + 0.35 * Random(blade, 4) + 0.2 * clump);
                var colour = Random(blade, 5) < 0.2 ? new Vector3(1.22f, 1.08f, 1) : new Vector3(0.95f, 1.02f, 0.98f);
                for (var t = 0.0; t < length; t++)
                {
                    var bend = angle + 0.05 * t * (Random(blade, 8) - 0.5);
                    var at = Wrap(y + t * Math.Cos(bend)) * n + Wrap(x + t * Math.Sin(bend));
                    texels[at] = Vector3.Lerp(texels[at], colour * light * (float)(0.75 + 0.5 * t / length), 0.6f);
                }
            }
            return Scaled(texels, GrassMean);
            static int Wrap(double v) => ((int)Math.Floor(v) % n + n) % n;
        }

        /// <summary>sRGB bytes of linear colours whose mean becomes <paramref name="mean"/> in every channel.</summary>
        private static byte[] Scaled(Vector3[] texels, double mean)
        {
            var sum = texels.Aggregate(Vector3.Zero, (a, b) => a + b) / texels.Length;
            byte Byte(float value, float middle)
            {
                var c = Math.Clamp(value / middle * mean, 0, 1);
                return (byte)Math.Round(255 * (c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055));
            }
            return texels.SelectMany(t => new[] { Byte(t.X, sum.X), Byte(t.Y, sum.Y), Byte(t.Z, sum.Z) }).ToArray();
        }

        /// <summary>Adds the trees and the hedge: cards that face the site, which the trainee never leaves.</summary>
        public void DrawTrees(SceneryMesh mesh)
        {
            for (var i = 0; i < Trees.Count; i++)
            {
                var t = Trees[i];
                var tone = Tone(i, 11, 0.78);
                if (t.Conifer)
                {
                    mesh.Card(Foot(t), ToSite(t), (float)(2.3 * t.RadiusM), (float)t.HeightM, Pick(PlantPictures.Conifers, i), tone);
                }
                else
                {
                    mesh.Card(Foot(t), ToSite(t), (float)(2.5 * t.RadiusM), (float)(1.06 * t.HeightM), Pick(PlantPictures.Trees, i), tone);
                }
            }
            for (var i = 0; i < Hedge.Count; i++)
            {
                mesh.Card(Foot(Hedge[i]), ToSite(Hedge[i]), (float)(2 * Hedge[i].RadiusM), (float)Hedge[i].HeightM, Pick(PlantPictures.Hedges, i), Tone(i, 12, 0.74));
            }
        }

        /// <summary>
        /// Adds the bushes and the tall grass. The trainee sees these from many sides: each is two or three crossed cards with a
        /// picture on both faces.
        /// </summary>
        public void DrawBushes(SceneryMesh mesh)
        {
            void Crossed(Plant p, int i, IReadOnlyList<PlantPictures.Region> pictures, int cards, double wide, double high, Vector3 tone)
            {
                for (var k = 0; k < 2 * cards; k++)
                {
                    var (sin, cos) = Math.SinCos(Math.PI * k / cards + Math.PI * Random(i, 13));
                    mesh.Card(Foot(p), new Vector3((float)sin, 0, (float)cos), (float)(wide * p.RadiusM), (float)(high * p.HeightM), Pick(pictures, i + k % cards), tone, 2.2f);
                }
            }
            for (var i = 0; i < Bushes.Count; i++)
            {
                Crossed(Bushes[i], i, PlantPictures.Bushes, 3, 2.6, 1.15, Tone(i, 21, 0.84));
            }
            for (var i = 0; i < Tufts.Count; i++)
            {
                Crossed(Tufts[i], i, PlantPictures.Tufts, 2, 2.2, 1, Tone(i, 22, 0.8));
            }
        }

        private static Vector3 Foot(Plant p) => new((float)p.X, -0.02f, (float)p.Z);

        private static Vector3 ToSite(Plant p) => Vector3.Normalize(new Vector3((float)-p.X, 0, (float)-p.Z));

        private static PlantPictures.Region Pick(IReadOnlyList<PlantPictures.Region> pictures, int i)
        {
            var picture = pictures[(int)(Random(i, 14) * pictures.Count) % pictures.Count];
            return Random(i, 15) < 0.5 ? picture : picture with { U0 = picture.U1, U1 = picture.U0 }; // mirrored
        }

        /// <summary>From <paramref name="least"/> to 1, some plants yellower than others.</summary>
        private static Vector3 Tone(int i, int salt, double least)
        {
            var (bright, dry) = (least + (0.98 - least) * Random(i, salt), Random(i, salt + 100));
            return new Vector3((float)(bright * (0.86 + 0.14 * dry)), (float)bright, (float)(bright * (0.95 - 0.15 * dry)));
        }

        /// <summary>
        /// Adds the building's plinth, roof, steel door and ventilation grille to <paramref name="mesh"/>, and the far houses. The
        /// door has no handle, lock or sign: nothing there is for the trainee.
        /// </summary>
        public void Draw(SceneryMesh mesh)
        {
            var (min, max) = (Building.Min, Building.Max);
            mesh.Box(min, max with { Y = PlinthM }, SceneryMesh.Colour(Plinth));
            var (low, high) = (min with { Y = max.Y } - new Vector3(0.35f, 0, 0.35f), max + new Vector3(0.35f, 0.16f, 0.35f));
            mesh.Box(low, high, SceneryMesh.Colour(RoofEdge));
            mesh.Box(low with { Y = high.Y } - new Vector3(0.04f, 0, 0.04f), high with { Y = max.Y + RoofThickM } + new Vector3(0.04f, 0, 0.04f), SceneryMesh.Colour(Roof)); // the cover's edge
            mesh.Quad(low, low with { X = high.X }, high with { Y = low.Y }, low with { Z = high.Z }, -Vector3.UnitY, SceneryMesh.Colour(RoofEdge, UnderRoof));
            var x = min.X;
            Leaf(mesh, x, new Vector2(2.0f, 3.0f), PlinthM - 0.2f, 2.3f, 0.35f);  // the door, with a louvre at its foot
            Leaf(mesh, x, new Vector2(-1.5f, -0.3f), 1.75f, 2.45f, 0.7f); // the grille
            mesh.Box(new Vector3(x - 0.02f, 0, -2.05f), new Vector3(x + 0.07f, max.Y, -1.96f), SceneryMesh.Colour(RoofEdge)); // the rain pipe
            foreach (var h in Farm)
            {
                var (sin, cos) = Math.SinCos(h.Degrees * Math.PI / 180);
                var (turn, side) = ((float)Math.Sin(h.Turn), (float)Math.Cos(h.Turn));
                mesh.House(new Vector3((float)(h.Far * sin), 0, (float)(h.Far * cos)), new Vector3(turn, 0, side), (float)h.Length, (float)h.Width, 4.4f, 3f,
                    SceneryMesh.Colour(h.Wall), SceneryMesh.Colour(h.Roof));
            }
        }

        /// <summary>
        /// The colour of a corner of <see cref="Draw"/> or of the 24 kV line as the renderer must get it. Godot's Compatibility renderer takes every surface colour as sRGB and makes it linear
        /// itself, so the linear colours of a <see cref="SceneryMesh"/> come out much too dark (measured: T-459, <c>SceneLightTests</c>). Corrected for the building's
        /// roof, rain pipe and frames, which looked black, and for the whole 24 kV line, whose parts have the colours of the stations' (T-464); the rest was tuned by its pictures. The scene data keeps the linear colours.
        /// </summary>
        public static Vector3 ForTheRenderer(Vector3 colour)
        {
            foreach (var (meant, gain) in Corrected)
            {
                if (Vector3.Distance(colour, meant) < 1e-5f)
                {
                    static float Encode(float c) => (float)(c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055);
                    return new Vector3(Encode(colour.X * gain), Encode(colour.Y * gain), Encode(colour.Z * gain));
                }
            }
            return colour;
        }

        private const double UnderRoof = 0.7;

        // The stations' copper glows a little and mirrors the sky, as their porcelain does. This one dull material cannot, so these two are lighter instead.
        private static readonly (Vector3 Colour, float Gain)[] Corrected =
        {
            (SceneryMesh.Colour(RoofEdge), 1), (SceneryMesh.Colour(Roof), 1), (SceneryMesh.Colour(RoofEdge, UnderRoof), 1), (SceneryMesh.Colour(PowerLines.SteelColour), 1),
            (SceneryMesh.Colour(PowerLines.WireColour), 1), (SceneryMesh.Colour(SitePlan.LiveColour), 1.75f), (SceneryMesh.Colour(SitePlan.InsulatorColour), 1.6f),
        };

        /// <summary>How much lighter the plaster is than the slabs' concrete (0.2).</summary>
        public const float WallGain = 3.6f;

        private const float PlinthM = 0.35f;

        /// <summary>A steel leaf in a frame on the wall that faces the site, between two z; its lowest <paramref name="louvre"/> metres have slits.</summary>
        private static void Leaf(SceneryMesh mesh, float wall, Vector2 z, float bottom, float top, float louvre)
        {
            var (frame, leaf) = (SceneryMesh.Colour(RoofEdge), SceneryMesh.Colour(Door));
            mesh.Box(new Vector3(wall - 0.03f, bottom - 0.06f, z.X - 0.07f), new Vector3(wall + 0.06f, top + 0.07f, z.Y + 0.07f), frame);
            mesh.Box(new Vector3(wall - 0.045f, bottom, z.X), new Vector3(wall + 0.06f, top, z.Y), leaf);
            var (from, step) = (bottom + 0.06f, (louvre - 0.06f) / Slits);
            for (var i = 0; i < Slits; i++)
            {
                var (y0, y1, x) = (from + i * step, from + (i + 0.55f) * step, wall - 0.047f);
                mesh.Quad(new Vector3(x, y0, z.X + 0.1f), new Vector3(x, y0, z.Y - 0.1f), new Vector3(x, y1, z.Y - 0.1f), new Vector3(x, y1, z.X + 0.1f), -Vector3.UnitX, SceneryMesh.Colour(Slit));
            }
        }

        /// <summary>Adds the building's plastered walls, with places in the texture in metres; they are darker at the foot and below the roof.</summary>
        public void DrawWalls(SceneryMesh mesh)
        {
            var (min, max) = (Building.Min + new Vector3(0.05f, 0, 0.05f), Building.Max - new Vector3(0.05f, 0, 0.05f));
            var heights = new[] { (PlinthM, 0.72f), (0.75f, 0.94f), (2.5f, 1f), (max.Y - 0.25f, 0.92f), (max.Y, 0.62f) };
            var corners = new[] { new Vector2(min.X, min.Z), new Vector2(max.X, min.Z), new Vector2(max.X, max.Z), new Vector2(min.X, max.Z) };
            for (var side = 0; side < 4; side++)
            {
                var (a, b) = (corners[side], corners[(side + 1) % 4]);
                var normal = new Vector3((b - a).Y, 0, -(b - a).X) / Vector2.Distance(a, b);
                var first = mesh.Vertices.Count;
                foreach (var (y, light) in heights)
                {
                    foreach (var p in new[] { a, b })
                    {
                        var at = new Vector3(p.X, y, p.Y);
                        mesh.Corner(at, normal, SceneryMesh.Colour(Wall) * light, MetricUv.Flat(at, normal));
                    }
                }
                for (var row = 0; row + 1 < heights.Length; row++)
                {
                    var i = first + 2 * row;
                    mesh.Triangle(i, i + 1, i + 3);
                    mesh.Triangle(i, i + 3, i + 2);
                }
            }
        }

        private IEnumerable<Plant> PlantTrees()
        {
            const int count = 86;
            for (var i = 0; i < 2 * count; i++)
            {
                var back = i >= count;
                var angle = 2 * Math.PI * (i % count + (back ? 0.5 : 0) + 0.7 * (Random(i, 5) - 0.5)) / count;
                var far = (back ? 78 : 60) + 13 * Random(i, 6);
                var conifer = Random(i, 7) < 0.4;
                var height = (conifer ? 9 : 7) + 4 * Random(i, 8);
                var tree = new Plant(far * Math.Sin(angle), far * Math.Cos(angle), height, height * (conifer ? 0.21 : 0.34 + 0.1 * Random(i, 9)), conifer);
                if (IsClear(tree) && !HidesAHouse(tree))
                {
                    yield return tree;
                }
            }
        }

        private static bool HidesAHouse(Plant p) => Farm.Any(h =>
            Math.Abs(Math.IEEERemainder(Math.Atan2(p.X, p.Z) - h.Degrees * Math.PI / 180, 2 * Math.PI)) * h.Far < h.Length + p.RadiusM
            && Math.Sqrt(p.X * p.X + p.Z * p.Z) < h.Far + h.Length + p.RadiusM);

        private IEnumerable<Plant> PlantBushes()
        {
            for (var i = 0; i < 110; i++)
            {
                var angle = 2 * Math.PI * Random(i, 31);
                var far = _half + 7 + 32 * Random(i, 32);
                var bush = new Plant(far * Math.Sin(angle), far * Math.Cos(angle), 0.6 + 0.9 * Random(i, 33), 0.5 + 0.8 * Random(i, 34), false);
                var outside = Math.Max(Math.Abs(bush.X), Math.Abs(bush.Z)) - bush.RadiusM > _half + GravelRimM + 0.5;
                var (min, max) = (Building.Min, Building.Max);
                var atBuilding = bush.X > _half && bush.X < max.X + 2 && bush.Z > min.Z - 2 && bush.Z < max.Z + 2;
                if (outside && !atBuilding && IsClear(bush))
                {
                    yield return bush;
                }
            }
        }

        private IEnumerable<Plant> PlantHedge()
        {
            // The road turns away behind the hedge: pieces across it close the view.
            for (var i = 0; i < 4; i++)
            {
                yield return new Plant(_gateX - 7.5 + 5 * i, HedgeM + 11 + Random(i, 74), 3.2 + Random(i, 75), 3.6, false);
            }
            const int count = 74;
            var towers = PowerLines.Feeder().Towers.Concat(PowerLines.Background().Towers).ToList();
            for (var i = 0; i < 2 * count; i++)
            {
                var angle = 2 * Math.PI * (i % count + (i < count ? 0 : 0.5)) / count;
                var far = HedgeM + (i < count ? 3.5 : 0) + 2 * Random(i, 71);
                var piece = new Plant(far * Math.Sin(angle), far * Math.Cos(angle), 2.5 + 1.5 * Random(i, 72), 3.2 + 0.6 * Random(i, 73), false);
                var atRoad = piece.Z > 0 && Math.Abs(piece.X - _gateX) < RoadW / 2 + 1 + piece.RadiusM;
                if (!atRoad && towers.All(t => Math.Sqrt((t.X - piece.X) * (t.X - piece.X) + (t.Z - piece.Z) * (t.Z - piece.Z)) > t.FootM + piece.RadiusM + 0.5))
                {
                    yield return piece;
                }
            }
        }

        private IEnumerable<Plant> PlantTufts()
        {
            var rim = _half + GravelRimM;
            for (var i = 0; i < 420; i++)
            {
                // Along the four sides of the gravel, then both sides of the road.
                var (along, out_) = (2 * Random(i, 81) - 1, 0.1 + 1.3 * Random(i, 82) * Random(i, 82));
                var (x, z) = (i % 6) switch
                {
                    0 => (along * rim, -rim - out_),
                    1 => (along * rim, rim + out_),
                    2 => (-rim - out_, along * rim),
                    3 => (rim + out_, along * rim),
                    var side => (_gateX + (side == 4 ? -1 : 1) * (RoadW / 2 + out_), rim + 0.3 + 14 * (along + 1)),
                };
                var tuft = new Plant(x, z, 0.16 + 0.26 * Random(i, 83), 0.16 + 0.2 * Random(i, 84), false);
                var onRoad = z > _half && Math.Abs(x - _gateX) < RoadW / 2 + 0.05;
                var (min, max) = (Building.Min, Building.Max);
                var atBuilding = x > rim && z > min.Z - 0.4 && z < max.Z + 0.4; // and the trench to it
                if (!onRoad && !atBuilding && Noise(x / 3, z / 3, 85) > 0.35) // in groups
                {
                    yield return tuft;
                }
            }
        }

        /// <summary>True if the plant leaves the road and the ground below the lines free.</summary>
        private bool IsClear(Plant p)
        {
            if (p.Z > 0 && Math.Abs(p.X - _gateX) < ClearRoadM + p.RadiusM)
            {
                return false;
            }
            return DistanceTo(PowerLines.Feeder(), p) > Clear24M + p.RadiusM && DistanceTo(PowerLines.Background(), p) > Clear110M + p.RadiusM;
        }

        /// <summary>From a plant to the middle of a line, along the ground and beyond its towers, metres.</summary>
        public static double DistanceTo(PowerLines line, Plant p)
        {
            var (a, along) = (line.Towers[0], line.Towers[0].Along);
            var (dx, dz) = (p.X - a.X, p.Z - a.Z);
            var ahead = dx * along.X + dz * along.Z;
            var across = Math.Abs(dx * along.Z - dz * along.X);
            return ahead < 0 && line.Towers.Count == 4 ? Math.Sqrt(dx * dx + dz * dz) : across; // the 24 kV line begins at its first tower
        }

        /// <summary>Smooth noise, 0-1; it repeats after <paramref name="period"/> steps if that is given.</summary>
        private static double Noise(double x, double y, int salt, int period = 0)
        {
            var (ix, iy) = ((int)Math.Floor(x), (int)Math.Floor(y));
            var (fx, fy) = (x - ix, y - iy);
            (fx, fy) = (fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy));
            double At(int i, int k) => Random(period > 0 ? i % period + 1000 * (k % period) : i + 100003 * k, salt);
            var top = At(ix, iy) + (At(ix + 1, iy) - At(ix, iy)) * fx;
            return top + (At(ix, iy + 1) + (At(ix + 1, iy + 1) - At(ix, iy + 1)) * fx - top) * fy;
        }

        /// <summary>A fixed number of 0-1 for item <paramref name="i"/>.</summary>
        private static double Random(int i, int salt)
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
}
