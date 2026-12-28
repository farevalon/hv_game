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

        /// <summary>Side of a square of the grass, and of a tile of its texture, metres.</summary>
        public const double CellM = 12, GrassTileM = 1.6;

        /// <summary>Side of the grass texture, px.</summary>
        public const int GrassSize = 128;

        /// <summary>Trees stay this far from the middle of the 24 kV line, the 110 kV line and the road, metres.</summary>
        public const double Clear24M = 7, Clear110M = 14, ClearRoadM = 6;

        private const uint Grass = 0x6c7647, DryGrass = 0x857f52, Leaves = 0x46582f, Needles = 0x36492f, Bark = 0x5a4c3e,
            Wall = 0xb9b4a6, Plinth = 0x77756f, Roof = 0x5b5f61;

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
        }

        /// <summary>The treeline.</summary>
        public IReadOnlyList<Plant> Trees { get; }

        /// <summary>The bushes between the fence and the trees.</summary>
        public IReadOnlyList<Plant> Bushes { get; }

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
                        var dry = 0.5 + 0.28 * Math.Sin(0.13 * x + 1.7 * Math.Sin(0.07 * z)) + 0.22 * Math.Sin(0.19 * z + 0.4 + 0.11 * x);
                        mesh.Corner(new Vector3((float)x, (float)GrassY, (float)z), Vector3.UnitY,
                            Vector3.Lerp(SceneryMesh.Colour(Grass, 1.25), SceneryMesh.Colour(DryGrass, 1.25), (float)dry)); // the texture darkens it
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

        /// <summary>The grass texture: grey blades, RGB bytes, seamless.</summary>
        public static byte[] PaintGrass()
        {
            const int n = GrassSize;
            var grey = new double[n * n];
            Array.Fill(grey, 0.62);
            for (var blade = 0; blade < 2600; blade++)
            {
                var (x, y, angle) = (Random(blade, 1) * n, Random(blade, 2) * n, (Random(blade, 3) - 0.5) * 2.4);
                var light = 0.5 + 0.5 * Random(blade, 4);
                for (var t = 0; t < 9; t++)
                {
                    var at = Wrap(y + t * Math.Cos(angle)) * n + Wrap(x + t * Math.Sin(angle));
                    grey[at] += (light - grey[at]) * 0.7;
                }
            }
            return grey.SelectMany(g => Enumerable.Repeat((byte)Math.Round(255 * Math.Clamp(g, 0, 1)), 3)).ToArray();
            static int Wrap(double v) => ((int)Math.Floor(v) % n + n) % n;
        }

        /// <summary>Adds the trees and the building to <paramref name="mesh"/>.</summary>
        public void Draw(SceneryMesh mesh)
        {
            for (var i = 0; i < Trees.Count; i++)
            {
                var (t, tone) = (Trees[i], 0.8 + 0.4 * Random(i, 11));
                var foot = new Vector3((float)t.X, 0, (float)t.Z);
                var up = Vector3.UnitY * (float)t.HeightM;
                mesh.Rod(new[] { foot, foot + up * 0.4f }, _ => (float)(0.045 * t.HeightM), SceneryMesh.Colour(Bark));
                if (t.Conifer)
                {
                    Cone(mesh, foot + up * 0.12f, foot + up * 0.65f, t.RadiusM, SceneryMesh.Colour(Needles, tone));
                    Cone(mesh, foot + up * 0.42f, foot + up, 0.68 * t.RadiusM, SceneryMesh.Colour(Needles, 1.15 * tone));
                }
                else
                {
                    Blob(mesh, foot + up * 0.6f, new Vector3((float)t.RadiusM, (float)(0.4 * t.HeightM), (float)t.RadiusM), SceneryMesh.Colour(Leaves, tone), i);
                }
            }
            var (min, max) = (Building.Min, Building.Max);
            mesh.Box(min, max with { Y = 0.35f }, SceneryMesh.Colour(Plinth));
            mesh.Box(min with { Y = 0.35f } + new Vector3(0.05f, 0, 0.05f), max - new Vector3(0.05f, 0, 0.05f), SceneryMesh.Colour(Wall));
            var (low, high) = (min with { Y = max.Y } - new Vector3(0.35f, 0, 0.35f), max + new Vector3(0.35f, 0.22f, 0.35f));
            mesh.Box(low, high, SceneryMesh.Colour(Roof));
            mesh.Quad(low, low with { X = high.X }, high with { Y = low.Y }, low with { Z = high.Z }, -Vector3.UnitY, SceneryMesh.Colour(Roof, 0.6));
        }

        /// <summary>Adds the bushes to <paramref name="mesh"/>.</summary>
        public void DrawBushes(SceneryMesh mesh)
        {
            for (var i = 0; i < Bushes.Count; i++)
            {
                var b = Bushes[i];
                Blob(mesh, new Vector3((float)b.X, (float)(0.35 * b.HeightM), (float)b.Z),
                    new Vector3((float)b.RadiusM, (float)(0.65 * b.HeightM), (float)b.RadiusM), SceneryMesh.Colour(i % 3 == 0 ? Grass : Leaves, 0.8 + 0.4 * Random(i, 21)), i + 500);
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

        private static void Cone(SceneryMesh mesh, Vector3 foot, Vector3 tip, double radius, Vector3 colour)
        {
            const int sides = 6;
            var first = mesh.Vertices.Count;
            for (var k = 0; k < sides; k++)
            {
                var (sin, cos) = MathF.SinCos(2 * MathF.PI * k / sides);
                var normal = Vector3.Normalize(new Vector3(cos, 0.4f, sin));
                mesh.Corner(foot + new Vector3(cos, 0, sin) * (float)radius, normal, colour * 0.7f);
                mesh.Corner(tip, normal, colour);
            }
            for (var k = 0; k < sides; k++)
            {
                mesh.Triangle(first + 2 * k, first + 2 * ((k + 1) % sides), first + 2 * k + 1);
            }
        }

        // An icosahedron: twelve corners, twenty faces.
        private static readonly Vector3[] Corners = MakeCorners();

        private static readonly int[] Faces =
        {
            0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 1, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 8, 3, 8, 4, 4, 8, 9, 4, 9, 5, 5, 9, 10, 5, 10, 1,
            1, 10, 6, 11, 7, 6, 11, 8, 7, 11, 9, 8, 11, 10, 9, 11, 6, 10,
        };

        private static Vector3[] MakeCorners()
        {
            var (y, r) = (1 / MathF.Sqrt(5), 2 / MathF.Sqrt(5));
            Vector3 Ring(int k, float height, float turn) => new(r * MathF.Cos(2 * MathF.PI * (k + turn) / 5), height, r * MathF.Sin(2 * MathF.PI * (k + turn) / 5));
            return new[] { Vector3.UnitY }.Concat(Enumerable.Range(0, 5).Select(k => Ring(k, y, 0)))
                .Concat(Enumerable.Range(0, 5).Select(k => Ring(k, -y, 0.5f))).Append(-Vector3.UnitY).ToArray();
        }

        /// <summary>An uneven round crown, darker below.</summary>
        private static void Blob(SceneryMesh mesh, Vector3 centre, Vector3 size, Vector3 colour, int seed)
        {
            var first = mesh.Vertices.Count;
            for (var k = 0; k < Corners.Length; k++)
            {
                var c = Corners[k];
                mesh.Corner(centre + c * size * (float)(0.85 + 0.35 * Random(seed * 16 + k, 41)), Vector3.Normalize(c / size), colour * (0.8f + 0.3f * c.Y));
            }
            for (var f = 0; f < Faces.Length; f += 3)
            {
                mesh.Triangle(first + Faces[f], first + Faces[f + 1], first + Faces[f + 2]);
            }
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
