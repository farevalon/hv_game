#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>What a part of the van is made of: one mesh and one material each.</summary>
    public enum VanFinish
    {
        /// <summary>Glossy paint, white with a yellow stripe, and the light plates.</summary>
        Paint,

        /// <summary>Black plastic, rubber, gaps and the bare wheels.</summary>
        Dull,

        /// <summary>Dark glass.</summary>
        Glass,

        /// <summary>The headlamps.</summary>
        HeadLamp,

        /// <summary>The tail lamps.</summary>
        TailLamp,
    }

    /// <summary>
    /// The team's closed van beside the gate (T-450), the shelter of a run with a thunderstorm: a small white service van
    /// without any name or brand, as a few meshes within the rules' <see cref="Shelter.Box"/>. Its shell is one curved surface; windows, gaps,
    /// lamps and cladding are pieces that lie on it. In its own space the rear doors look along the pool's +z and
    /// the ground is y = 0 (the meshes are in Unity's axes, as every <see cref="LandMesh"/>). Only to look at: the rules' box stops the player. Version 3's van: change both. Pure.
    /// </summary>
    public sealed class Van
    {
        // Drawn for this size, then scaled to the rules' box, metres.
        private const double DrawnL = 4.6, DrawnW = 1.8, DrawnH = 2.0, Rear = 4.58, Floor = 0.27, Belt = 0.98, RoofR = 0.11;

        private const uint White = 0xf1f3f4, Yellow = 0xf2c200, Black = 0x1b1d1f, Plastic = 0x33383c, Rim = 0x9aa1a6, Plate = 0xf4f2e8, Amber = 0xe07b00,
            Pane = 0x151c21;

        // From the nose (0) to the rear doors: the height of the shell's top and half its width.
        private static readonly (double S, double V)[] Top =
        {
            (0, 0.74), (0.03, 0.82), (0.1, 0.9), (0.5, 1.0), (0.98, 1.08), (1.05, 1.11), (1.72, 1.77), (1.86, 1.84), (2.1, 1.875), (2.8, 1.9),
            (4.2, 1.89), (4.45, 1.86), (4.54, 1.81), (Rear, 1.72),
        };

        private static readonly (double S, double V)[] Half =
        {
            (0, 0.66), (0.03, 0.735), (0.12, 0.785), (0.35, 0.82), (1.0, 0.83), (3.9, 0.83), (4.4, 0.82), (4.54, 0.795), (Rear, 0.76),
        };

        private static readonly double[] Wheels = { 0.86, 3.62 };

        private const double WheelR = 0.32;

        private readonly Dictionary<VanFinish, LandMesh> _meshes = ((VanFinish[])Enum.GetValues(typeof(VanFinish))).ToDictionary(f => f, _ => new LandMesh());
        private readonly Vector3 _scale;

        private Van(double length, double width, double height)
        {
            _scale = new Vector3((float)(width / DrawnW), (float)(height / DrawnH), (float)(length / DrawnL));
            Shell();
            foreach (var side in new[] { -1, 1 })
            {
                Side(side);
            }
            Nose();
            Doors();
            Under();
        }

        /// <summary>The van of the rules' <paramref name="shelter"/>.</summary>
        public static Van Of(Shelter shelter)
        {
            var (min, max) = (shelter.Box.Min, shelter.Box.Max);
            var across = Math.Abs(Math.Sin(shelter.FacingDeg * Math.PI / 180)) > 0.5; // its length lies along x
            var (x, z) = (max.X - min.X, max.Z - min.Z);
            return new Van(across ? x : z, across ? z : x, max.Y - min.Y)
            {
                Foot = ((min.X + max.X) / 2, min.Y, (min.Z + max.Z) / 2), YawDeg = shelter.FacingDeg, HalfX = x / 2, HalfZ = z / 2,
                Ground = new Extent(new Point3(min.X + 0.08, min.Y, min.Z + 0.08), new Point3(max.X - 0.08, max.Y, max.Z - 0.08)),
            };
        }

        /// <summary>Its middle on the ground, and its turn about the vertical, degrees.</summary>
        public (double X, double Y, double Z) Foot { get; private set; }

        /// <inheritdoc cref="Foot"/>
        public double YawDeg { get; private set; }

        /// <summary>Half the size of its footprint, metres.</summary>
        public double HalfX { get; private set; }

        /// <inheritdoc cref="HalfX"/>
        public double HalfZ { get; private set; }

        /// <summary>What darkens the ground: a little smaller than its box, as its body is rounded.</summary>
        public Extent Ground { get; private set; } = null!;

        /// <summary>The mesh of each finish.</summary>
        public IReadOnlyDictionary<VanFinish, LandMesh> Meshes => _meshes;

        /// <summary>The colours of <see cref="VanFinish.Paint"/> and <see cref="VanFinish.Dull"/>, whose corners have their places in it.</summary>
        public ColourSheet Colours { get; } = new ColourSheet();

        /// <summary>Its place in the pool's axes, as the builder puts it.</summary>
        public ScenePose Pose => new ScenePose(new Point3(Foot.X, Foot.Y, Foot.Z), Turn.AboutUp(YawDeg));

        // This renderer shows dark paint too light (ToneMap.Dark).
        private Vector2 Colour(uint rgb)
        {
            var c = LandMesh.Linear(rgb);
            return Colours.Of(new Vector3((float)ToneMap.Dark(c.X), (float)ToneMap.Dark(c.Y), (float)ToneMap.Dark(c.Z)));
        }

        private static double At((double S, double V)[] line, double s)
        {
            for (var i = 1; i < line.Length; i++)
            {
                if (s <= line[i].S)
                {
                    var t = Math.Clamp((s - line[i - 1].S) / (line[i].S - line[i - 1].S), 0, 1);
                    return line[i - 1].V + (line[i].V - line[i - 1].V) * t;
                }
            }
            return line[^1].V;
        }

        /// <summary>Half the shell's width at a height of its side: a little fuller at the belt, leaning in above it.</summary>
        private static double HalfAt(double s, double h)
        {
            var w = At(Half, s);
            return h > Belt ? w - 0.16 * (h - Belt) : w - 0.05 * Math.Pow((Belt - h) / 0.7, 2);
        }

        /// <summary>The highest place of the side, where the edge of roof or bonnet begins.</summary>
        private static double SideTop(double s) => At(Top, s) - RoofR;

        /// <summary>A place of the shell: across from the middle of the roof (0) over its edge to the sill (1), to the right.</summary>
        private static Vector3 Shell(double s, double v)
        {
            const double roof = 0.3, edge = 0.5;
            var (side, a) = (Math.Sign(v), Math.Abs(v));
            var top = SideTop(s);
            var flat = HalfAt(s, top) - RoofR;
            double x, y;
            if (a <= roof)
            {
                x = flat * a / roof;
                y = top + RoofR + 0.012 * (1 - Math.Pow(a / roof, 2));
            }
            else if (a <= edge)
            {
                var turn = (a - roof) / (edge - roof) * Math.PI / 2;
                (x, y) = (flat + RoofR * Math.Sin(turn), top + RoofR * Math.Cos(turn));
            }
            else
            {
                y = top + (Floor - top) * (a - edge) / (1 - edge);
                x = HalfAt(s, y);
            }
            return new Vector3((float)(side * x), (float)y, (float)s);
        }

        private static Vector3 Normal(Func<double, double, Vector3> at, double a, double b, Vector3 outside)
        {
            const double e = 0.004;
            var n = Vector3.Normalize(Vector3.Cross(at(a + e, b) - at(a - e, b), at(a, b + e) - at(a, b - e)));
            return Vector3.Dot(n, outside) < 0 ? -n : n;
        }

        private int Corner(LandMesh mesh, Vector3 p, Vector3 normal, Vector2 colour) =>
            mesh.Corner(new Vector3(p.X * _scale.X, p.Y * _scale.Y, (p.Z - (float)(DrawnL / 2) + 0.01f) * _scale.Z), normal, colour);

        private void Grid(VanFinish finish, uint colour, int columns, int rows, Func<int, int, (Vector3 At, Vector3 Normal)> place)
        {
            var (mesh, paint) = (_meshes[finish], Colour(colour));
            var first = mesh.Points.Count;
            for (var c = 0; c <= columns; c++)
            {
                for (var r = 0; r <= rows; r++)
                {
                    var (at, normal) = place(c, r);
                    Corner(mesh, at, normal, paint);
                }
            }
            for (var c = 0; c < columns; c++)
            {
                for (var r = 0; r < rows; r++)
                {
                    var a = first + c * (rows + 1) + r;
                    mesh.Triangle(a, a + 1, a + rows + 2);
                    mesh.Triangle(a, a + rows + 2, a + rows + 1);
                }
            }
        }

        private void Shell()
        {
            var along = Top.Select(p => p.S).Concat(Half.Select(p => p.S)).Concat(new[] { 0.015, 0.06, 0.22, 0.75, 1.2, 1.4, 1.6, 1.79, 1.95, 2.4, 3.2, 4.33, 4.5 })
                .Distinct().OrderBy(s => s).ToArray();
            var over = Enumerable.Range(0, 4).Select(i => 0.3 * i / 4).Concat(Enumerable.Range(0, 7).Select(i => 0.3 + 0.2 * i / 6))
                .Concat(Enumerable.Range(1, 9).Select(i => 0.5 + 0.5 * i / 9)).ToArray();
            var across = over.Skip(1).Reverse().Select(v => -v).Concat(over).ToArray();
            Grid(VanFinish.Paint, White, along.Length - 1, across.Length - 1, (c, r) =>
            {
                var (s, v) = (along[c], across[r]);
                var at = Shell(s, v);
                return (at, Normal(Shell, s, v, new Vector3(at.X, at.Y - 0.5f, 0)));
            });
            foreach (var (s, normal) in new[] { (0.0, -Vector3.UnitZ), (Rear, Vector3.UnitZ) }) // the flat nose and the rear doors
            {
                var (mesh, paint) = (_meshes[VanFinish.Paint], Colour(White));
                var middle = Corner(mesh, new Vector3(0, (float)(At(Top, s) / 2 + 0.15), (float)s), normal, paint);
                var ring = across.Select(v => Corner(mesh, Shell(s, v), normal, paint)).ToArray();
                for (var i = 0; i < ring.Length; i++)
                {
                    mesh.Triangle(middle, ring[i], ring[(i + 1) % ring.Length]);
                }
            }
        }

        /// <summary>A four-cornered piece on the side of the shell; the corners (along, height) go round it, the first two at its foot.</summary>
        private void OnSide(int side, VanFinish finish, uint colour, double lift, (double S, double H) a, (double S, double H) b, (double S, double H) c, (double S, double H) d,
            int columns = 4, int rows = 4)
        {
            Vector3 At(double s, double h) => new Vector3((float)(side * HalfAt(s, h)), (float)h, (float)s);
            Grid(finish, colour, columns, rows, (i, j) =>
            {
                var (u, v) = ((double)i / columns, (double)j / rows);
                var s = (a.S * (1 - u) + b.S * u) * (1 - v) + (d.S * (1 - u) + c.S * u) * v;
                var h = Math.Min((a.H * (1 - u) + b.H * u) * (1 - v) + (d.H * (1 - u) + c.H * u) * v, SideTop(s));
                var n = Normal(At, s, h, new Vector3(side, 0, 0));
                return (At(s, h) + n * (float)lift, n);
            });
        }

        private void Band(int side, VanFinish finish, uint colour, double lift, double from, double to, double low, double high, int columns = 0) =>
            OnSide(side, finish, colour, lift, (from, low), (to, low), (to, high), (from, high), Math.Max(columns, Math.Max(2, (int)((to - from) * 6))), 2);

        /// <summary>A gap between two panels.</summary>
        private void Gap(int side, double from, double to, double low, double high) => Band(side, VanFinish.Dull, Black, 0.004, from, to, low, high);

        private void Side(int side)
        {
            const double gap = 0.009;
            // The door's window follows the windscreen's slope, in a black frame.
            OnSide(side, VanFinish.Dull, Black, 0.003, (1.3, 1.08), (2.24, 1.08), (2.24, 1.7), (1.86, 1.7));
            OnSide(side, VanFinish.Glass, Pane, 0.007, (1.37, 1.11), (2.2, 1.11), (2.2, 1.66), (1.87, 1.66), 6);
            Gap(side, 1.2, 1.2 + gap, 0.42, 1.06);
            Gap(side, 2.3, 2.3 + gap, 0.4, 1.74);
            Gap(side, 1.2, 2.3, 0.4, 0.4 + gap);
            Band(side, VanFinish.Paint, Yellow, 0.002, 1.24, 4.42, 0.8, 0.89);
            if (side > 0) // the sliding door with its rail
            {
                Gap(side, 3.38, 3.38 + gap, 0.62, 1.74);
                Gap(side, 2.3, 3.38, 1.735, 1.735 + gap);
                Gap(side, 3.38, 4.3, 1.04, 1.055);
                Handle(side, 2.42);
            }
            Handle(side, 2.14);
            // Cladding along the sill, and the arches with the wheels in them.
            Band(side, VanFinish.Dull, Plastic, 0.005, 1.22, 3.26, Floor, 0.41);
            Band(side, VanFinish.Dull, Plastic, 0.005, 3.98, 4.55, Floor, 0.44);
            Band(side, VanFinish.Dull, Plastic, 0.012, 0.0, 0.5, Floor, 0.46, 14);
            foreach (var s in Wheels)
            {
                Arch(side, s);
                Wheel(side, s);
            }
            // The mirror, and the lamps round the corners.
            var (inner, outer) = (0.78 * side, 0.893 * side);
            Box(VanFinish.Dull, Black, (Math.Min(inner, outer), 1.1, 1.3), (Math.Max(inner, outer), 1.33, 1.4));
            OnSide(side, VanFinish.Dull, Black, 0.01, (0.0, 0.55), (0.34, 0.66), (0.34, 0.81), (0.0, 0.72), 14);
            OnSide(side, VanFinish.HeadLamp, White, 0.015, (0.0, 0.575), (0.31, 0.68), (0.31, 0.785), (0.0, 0.7), 14);
            OnSide(side, VanFinish.TailLamp, White, 0.005, (4.43, 0.76), (4.575, 0.76), (4.575, 1.08), (4.45, 1.08), 3);
            OnSide(side, VanFinish.Paint, Amber, 0.006, (1.0, 0.74), (1.1, 0.74), (1.1, 0.77), (1.0, 0.77), 1, 1);
        }

        private void Handle(int side, double s)
        {
            var x = HalfAt(s, 1.0);
            var (inner, outer) = (side * (x - 0.01), side * (x + 0.025));
            Box(VanFinish.Dull, Black, (Math.Min(inner, outer), 0.985, s - 0.07), (Math.Max(inner, outer), 1.015, s + 0.07));
        }

        private void Arch(int side, double wheel)
        {
            const int steps = 20;
            var (mesh, black) = (_meshes[VanFinish.Dull], Colour(Black));
            Vector3 At(double s, double h) => new Vector3((float)(side * (HalfAt(s, h) + 0.007)), (float)h, (float)s);
            var out1 = new Vector3(side, 0, 0);
            var middle = Corner(mesh, At(wheel, WheelR), out1, black);
            var before = -1;
            for (var i = 0; i <= steps; i++)
            {
                var a = -0.13 + (Math.PI + 0.26) * i / steps;
                var now = Corner(mesh, At(wheel + 0.385 * Math.Cos(a), Math.Max(WheelR + 0.385 * Math.Sin(a), Floor)), out1, black);
                if (before >= 0)
                {
                    mesh.Triangle(middle, before, now);
                }
                before = now;
            }
        }

        /// <summary>A tyre with a steel rim; its flank stands a little out of the arch.</summary>
        private void Wheel(int side, double s)
        {
            const double face = 0.825;
            Disc(side, s, face - 0.012, WheelR, Black, tread: 0.2);
            Disc(side, s, face - 0.004, 0.285, 0x232629);
            Disc(side, s, face, 0.205, Rim);
            for (var i = 0; i < 6; i++)
            {
                var turn = Math.PI * (2 * i + 1) / 6;
                Disc(side, s + 0.135 * Math.Cos(turn), face + 0.002, 0.034, Black, WheelR + 0.135 * Math.Sin(turn));
            }
            Disc(side, s, face + 0.004, 0.06, 0xb9bfc3);
        }

        private void Disc(int side, double s, double x, double r, uint colour, double y = WheelR, double tread = 0)
        {
            var steps = r > 0.1 ? 28 : 10;
            var (mesh, paint, normal) = (_meshes[VanFinish.Dull], Colour(colour), new Vector3(side, 0, 0));
            Vector3 P(int i, double at)
            {
                var turn = 2 * Math.PI * i / steps;
                return new Vector3((float)(side * at), (float)(y + r * Math.Sin(turn)), (float)(s + r * Math.Cos(turn)));
            }
            var middle = Corner(mesh, new Vector3((float)(side * x), (float)y, (float)s), normal, paint);
            var ring = Enumerable.Range(0, steps).Select(i => Corner(mesh, P(i, x), normal, paint)).ToArray();
            for (var i = 0; i < steps; i++)
            {
                mesh.Triangle(middle, ring[i], ring[(i + 1) % steps]);
            }
            for (var i = 0; tread > 0 && i < steps; i++)
            {
                Vector3 Out(int k) => new Vector3(0, (float)Math.Sin(2 * Math.PI * k / steps), (float)Math.Cos(2 * Math.PI * k / steps));
                var a = Corner(mesh, P(i, x), Out(i), paint);
                Corner(mesh, P(i + 1, x), Out(i + 1), paint);
                Corner(mesh, P(i + 1, x - tread), Out(i + 1), paint);
                Corner(mesh, P(i, x - tread), Out(i), paint);
                mesh.Triangle(a, a + 1, a + 2);
                mesh.Triangle(a, a + 2, a + 3);
            }
        }

        private void Box(VanFinish finish, uint colour, (double X, double Y, double Z) min, (double X, double Y, double Z) max)
        {
            Vector3 P(int x, int y, int z) => new Vector3((float)(x == 0 ? min.X : max.X), (float)(y == 0 ? min.Y : max.Y), (float)(z == 0 ? min.Z : max.Z));
            void Face(Vector3 normal, params Vector3[] c) => Grid(finish, colour, 1, 1, (i, j) => (c[i == 0 ? j : 3 - j], normal));
            Face(Vector3.UnitY, P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0));
            Face(-Vector3.UnitY, P(0, 0, 0), P(0, 0, 1), P(1, 0, 1), P(1, 0, 0));
            Face(Vector3.UnitX, P(1, 0, 0), P(1, 0, 1), P(1, 1, 1), P(1, 1, 0));
            Face(-Vector3.UnitX, P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0));
            Face(Vector3.UnitZ, P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1));
            Face(-Vector3.UnitZ, P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0));
        }

        /// <summary>A flat piece on the nose or on the rear doors.</summary>
        private void OnEnd(bool rear, VanFinish finish, uint colour, double lift, double left, double right, double low, double high, double lean = 0)
        {
            var (z, n) = rear ? (Rear + lift, Vector3.UnitZ) : (-lift, -Vector3.UnitZ);
            Grid(finish, colour, 1, 1, (i, j) => (new Vector3((float)((i == 0 ? left : right) - j * lean * Math.Sign(left + right)), (float)(j == 0 ? low : high), (float)z), n));
        }

        private void Nose()
        {
            OnEnd(false, VanFinish.Dull, Plastic, 0.003, -0.65, 0.65, Floor - 0.005, 0.47);
            OnEnd(false, VanFinish.Dull, Black, 0.003, -0.38, 0.38, 0.54, 0.66);
            for (var i = 0; i < 3; i++) // the grille's bars
            {
                OnEnd(false, VanFinish.Dull, Rim, 0.005, -0.36, 0.36, 0.56 + 0.034 * i, 0.57 + 0.034 * i);
            }
            OnEnd(false, VanFinish.Paint, Plate, 0.006, -0.24, 0.24, 0.33, 0.42);
            foreach (var side in new[] { -1, 1 })
            {
                OnEnd(false, VanFinish.Dull, Black, 0.004, side < 0 ? -0.66 : 0.39, side < 0 ? -0.39 : 0.66, 0.54, 0.72);
                OnEnd(false, VanFinish.HeadLamp, White, 0.007, side < 0 ? -0.65 : 0.42, side < 0 ? -0.42 : 0.65, 0.57, 0.7);
            }
            // The windscreen with its black edge, the wipers, and the bonnet's gap.
            Vector3 On(double s, double f) => new Vector3((float)(f * (HalfAt(s, SideTop(s)) - 0.4 * RoofR)), (float)(At(Top, s) + 0.012 * (1 - f * f) - 0.02 * Math.Pow(f, 8)), (float)s);
            void Screen(VanFinish finish, uint colour, double lift, double s0, double s1, double f0, double f1, int columns, int rows, double skew = 0) =>
                Grid(finish, colour, columns, rows, (i, j) =>
                {
                    var s = s0 + (s1 - s0) * j / rows;
                    var f = f0 + (f1 - f0) * i / columns + skew * j / rows;
                    var n = Normal(On, s, f, Vector3.UnitY);
                    return (On(s, f) + n * (float)lift, n);
                });
            Screen(VanFinish.Dull, Black, 0.004, 1.06, 1.72, -0.99, 0.99, 12, 4);
            Screen(VanFinish.Glass, Pane, 0.008, 1.1, 1.69, -0.93, 0.93, 12, 4);
            Screen(VanFinish.Dull, Black, 0.014, 1.1, 1.3, -0.75, -0.735, 1, 3, 0.55);
            Screen(VanFinish.Dull, Black, 0.014, 1.1, 1.3, 0.02, 0.035, 1, 3, 0.55);
            Screen(VanFinish.Dull, Black, 0.003, 0.985, 1.045, -0.96, 0.96, 12, 2);
        }

        private void Doors()
        {
            OnEnd(true, VanFinish.Dull, Plastic, 0.004, -0.72, 0.72, Floor - 0.005, 0.44);
            OnEnd(true, VanFinish.Dull, Black, 0.004, -0.005, 0.005, 0.44, 1.66);
            foreach (var side in new[] { -1, 1 })
            {
                double L(double a, double b) => side < 0 ? -b : a;
                double R(double a, double b) => side < 0 ? -a : b;
                OnEnd(true, VanFinish.Dull, Black, 0.004, L(0.05, 0.6), R(0.05, 0.6), 1.1, 1.6, 0.03);
                OnEnd(true, VanFinish.Glass, Pane, 0.007, L(0.085, 0.565), R(0.085, 0.565), 1.13, 1.57, 0.03);
                OnEnd(true, VanFinish.TailLamp, White, 0.005, L(0.645, 0.755), R(0.645, 0.755), 0.76, 1.06);
                OnEnd(true, VanFinish.Paint, Yellow, 0.003, L(0.02, 0.63), R(0.02, 0.63), 0.8, 0.89);
                foreach (var h in new[] { 0.62, 1.5 }) // hinges
                {
                    OnEnd(true, VanFinish.Dull, Rim, 0.008, L(0.63, 0.68), R(0.63, 0.68), h, h + 0.05);
                }
            }
            OnEnd(true, VanFinish.Dull, Black, 0.009, 0.03, 0.17, 0.98, 1.02);
            OnEnd(true, VanFinish.Dull, Black, 0.004, -0.57, -0.13, 0.545, 0.675);
            OnEnd(true, VanFinish.Paint, Plate, 0.006, -0.55, -0.15, 0.56, 0.66);
        }

        private void Under()
        {
            Box(VanFinish.Dull, Black, (-0.7, 0.17, 0.2), (0.7, Floor + 0.03, 4.4));
            // The amber lamp of a service vehicle, switched off, and the aerial's foot.
            Box(VanFinish.Dull, Black, (-0.3, 1.9, 1.98), (0.3, 1.93, 2.16));
            Box(VanFinish.Paint, Amber, (-0.29, 1.925, 1.99), (-0.12, 1.985, 2.15));
            Box(VanFinish.Paint, Amber, (0.12, 1.925, 1.99), (0.29, 1.985, 2.15));
        }
    }
}
