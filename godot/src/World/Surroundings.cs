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

        /// <summary>Side of a square of the grass with its own colour, of a tile of its texture, and of a tile of its patches, metres.</summary>
        public const double CellM = 5, GrassTileM = 3.2, PatchTileM = 37;

        /// <summary>Side of the grass texture and of the patches' picture, px.</summary>
        public const int GrassSize = 512, PatchSize = 128;

        /// <summary>Mean linear brightness of the two textures: the colours below are divided by them.</summary>
        public const double GrassMean = 0.55, PatchMean = 0.85;

        /// <summary>The grass's own colour, sRGB: green, and dry in places (`SceneLightTests` compares it with the gravel).</summary>
        public const uint Grass = 0x647343, DryGrass = 0x7c7650;

        /// <summary>Trees stay this far from the middle of the 24 kV line, the 110 kV line and the road, metres.</summary>
        public const double Clear24M = 7, Clear110M = 14, ClearRoadM = 6;

        /// <summary>The hedge stands this far from the middle of the site, metres: before the trees, so that they do not end in the haze.</summary>
        public const double HedgeM = 57;

        private const uint Wall = 0xb9b4a6, Plinth = 0x77756f, Roof = 0x5b5f61;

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
            foreach (var f in Fields)
            {
                var (nx, nz) = ((int)Math.Ceiling((f.X1 - f.X0) / CellM), (int)Math.Ceiling((f.Z1 - f.Z0) / CellM));
                var first = mesh.Vertices.Count;
                for (var i = 0; i <= nx; i++)
                {
                    for (var k = 0; k <= nz; k++)
                    {
                        var (x, z) = (f.X0 + (f.X1 - f.X0) * i / nx, f.Z0 + (f.Z1 - f.Z0) * k / nz);
                        var dry = Math.Clamp(1.5 * Noise(x / 19, z / 19, 51) + 0.5 * Noise(x / 7, z / 7, 52) - 0.55, 0, 1);
                        var tone = (0.88 + 0.24 * Noise(x / 31, z / 31, 53)) / (GrassMean * PatchMean);
                        mesh.Corner(new Vector3((float)x, (float)GrassY, (float)z), Vector3.UnitY,
                            Vector3.Lerp(SceneryMesh.Colour(Grass, tone), SceneryMesh.Colour(DryGrass, tone), (float)dry),
                            new Vector2((float)(x / GrassTileM), (float)(z / GrassTileM)));
                    }
                }
                for (var i = 0; i < nx; i++)
                {
                    for (var k = 0; k < nz; k++)
                    {
                        var a = first + i * (nz + 1) + k;
                        mesh.Triangle(a, a + 1, a + nz + 2);
                        mesh.Triangle(a, a + nz + 2, a + nz + 1);
                    }
                }
            }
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

        /// <summary>Soft lighter and darker patches over the grass, as <see cref="PaintGrass"/>, with a mean of <see cref="PatchMean"/>.</summary>
        public static byte[] PaintPatches()
        {
            const int n = PatchSize;
            var texels = new Vector3[n * n];
            for (var i = 0; i < texels.Length; i++)
            {
                var (x, y) = ((double)(i % n) / n, (double)(i / n) / n);
                var v = 0.45 * Noise(x * 6, y * 6, 61, 6) + 0.33 * Noise(x * 14, y * 14, 62, 14) + 0.22 * Noise(x * 40, y * 40, 63, 40);
                var warm = Noise(x * 9, y * 9, 64, 9) - 0.5;
                texels[i] = new Vector3((float)(1 + 0.14 * warm), 1, (float)(1 - 0.1 * warm)) * (float)(0.62 + 0.76 * v);
            }
            return Scaled(texels, PatchMean);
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

        /// <summary>Adds the building to <paramref name="mesh"/>.</summary>
        public void Draw(SceneryMesh mesh)
        {
            var (min, max) = (Building.Min, Building.Max);
            mesh.Box(min, max with { Y = 0.35f }, SceneryMesh.Colour(Plinth));
            mesh.Box(min with { Y = 0.35f } + new Vector3(0.05f, 0, 0.05f), max - new Vector3(0.05f, 0, 0.05f), SceneryMesh.Colour(Wall));
            var (low, high) = (min with { Y = max.Y } - new Vector3(0.35f, 0, 0.35f), max + new Vector3(0.35f, 0.22f, 0.35f));
            mesh.Box(low, high, SceneryMesh.Colour(Roof));
            mesh.Quad(low, low with { X = high.X }, high with { Y = low.Y }, low with { Z = high.Z }, -Vector3.UnitY, SceneryMesh.Colour(Roof, 0.6));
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
                if (IsClear(tree))
                {
                    yield return tree;
                }
            }
        }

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
