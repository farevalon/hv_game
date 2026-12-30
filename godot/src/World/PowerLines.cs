#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static HvGame.World.SiteDimensions;

namespace HvGame.World
{
    /// <summary>What a drawn part of a line is; it decides whether snow lies on it (<see cref="SnowPlan.Holds(LineKind)"/>).</summary>
    public enum LineKind
    {
        /// <summary>The lattice towers.</summary>
        Steel,

        /// <summary>Every wire: the live phases and jumpers, and the earth wire.</summary>
        Conductor,

        /// <summary>The strings of insulator sheds.</summary>
        Insulator,
    }

    /// <summary>
    /// The overhead lines (T-380): the 24 kV line that feeds the section, from the horizon over four lattice towers and the
    /// south fence to the portal, where jumpers join it to the conductors of transformer T1, and a 110 kV line far away in the
    /// haze that has nothing to do with the section.
    /// <para>
    /// Scenery only: no collider, no aim target, no live part for the rules. Inside the fence the last span hangs higher above
    /// a raised hand, also on a ladder, than the pool's 24 kV warning distance, so nobody can come near it and the rules need
    /// not know it (PowerLineTests checks every slot and ladder). The sizes are for the picture, not safety values.
    /// </para>
    /// Pure (no Godot types).
    /// </summary>
    public sealed class PowerLines
    {
        /// <summary>Colours of steel, of grey conductors and of glazed insulators (sRGB).</summary>
        public const uint SteelColour = 0x868d92, WireColour = 0x565b60;

        /// <summary>
        /// Lines are drawn at least this thick for each metre of distance: about a pixel, else they would flicker.
        /// </summary>
        public const double ThicknessPerM = 0.0016;

        /// <summary>Points along a span.</summary>
        public const int SpanSteps = 12;

        /// <summary>How far a tension string reaches from the portal's beam or a tower's arm, and a hanging one down, metres.</summary>
        public const double StringM = 0.45;

        /// <summary>A wire from one support to the next, hanging as a parabola.</summary>
        /// <param name="Name">What it is.</param>
        /// <param name="Live">False for the earth wire.</param>
        /// <param name="From">One end.</param>
        /// <param name="To">The other end.</param>
        /// <param name="SagM">How far its middle hangs below the straight line, metres.</param>
        public sealed record Wire(string Name, bool Live, Vector3 From, Vector3 To, double SagM)
        {
            /// <summary>The point at <paramref name="t"/> (0-1).</summary>
            public Vector3 At(double t) => Vector3.Lerp(From, To, (float)t) - new Vector3(0, (float)(4 * SagM * t * (1 - t)), 0);

            /// <summary>The wire as points.</summary>
            public List<Vector3> Points => Enumerable.Range(0, SpanSteps + 1).Select(i => At((double)i / SpanSteps)).ToList();
        }

        /// <summary>A cross-arm: its height and how far it reaches to each side, metres.</summary>
        public readonly record struct Arm(double Y, double Left, double Right);

        /// <summary>A lattice tower at (x, z) whose line goes along <paramref name="Along"/> (a unit vector, x and z).</summary>
        public sealed record Tower(double X, double Z, (double X, double Z) Along, double HeightM, double FootM, double TopM, IReadOnlyList<Arm> Arms)
        {
            /// <summary>A point <paramref name="side"/> metres to the right of the tower's middle at height <paramref name="y"/>.</summary>
            public Vector3 At(double side, double y, double along = 0) =>
                new((float)(X - Along.Z * side + Along.X * along), (float)y, (float)(Z + Along.X * side + Along.Z * along));

            /// <summary>Half the width of the shaft at height <paramref name="y"/>.</summary>
            public double HalfAt(double y) => (FootM + (TopM - FootM) * Math.Min(1, y / HeightM)) / 2;
        }

        /// <summary>A string of insulator sheds.</summary>
        public readonly record struct InsulatorString(Vector3 From, Vector3 To, double DiameterM);

        /// <summary>One drawn part: its name, what it is, a point on it and how to draw it.</summary>
        public sealed record Part(string Name, LineKind Kind, Vector3 At, Action<SceneryMesh> Draw);

        private readonly List<Tower> _towers = new();
        private readonly List<Wire> _wires = new();
        private readonly List<InsulatorString> _strings = new();

        /// <summary>The towers.</summary>
        public IReadOnlyList<Tower> Towers => _towers;

        /// <summary>The conductors and earth wires.</summary>
        public IReadOnlyList<Wire> Wires => _wires;

        /// <summary>The insulator strings.</summary>
        public IReadOnlyList<InsulatorString> Strings => _strings;

        private uint _phase = WireColour;

        private PowerLines()
        {
        }

        // Where the 24 kV phases (x of the bushings: left, middle, right) hang on a tower: to the right of its middle, and height.
        private static readonly (double Side, double Y)[] Phases24 = { (-1.4, 10.2), (-1.0, 11.5), (1.4, 10.2) };

        /// <summary>
        /// The 24 kV line. The first tower stands 9 m outside the south fence, a little to the side, so that from the start the
        /// line passes between the numbered markers of the stations and not behind them.
        /// </summary>
        public static PowerLines Feeder()
        {
            var line = new PowerLines { _phase = SitePlan.LiveColour }; // bare and live, as the portal's conductors
            var (sin, cos) = Math.SinCos(19 * Math.PI / 180);
            var along = (X: sin, Z: -cos);
            var arms = new[] { new Arm(10.2, 1.5, 1.5), new Arm(11.5, 1.1, 0) };
            for (var i = 0; i < 4; i++)
            {
                line._towers.Add(new Tower(5 + along.X * 34 * i, -19 + along.Z * 34 * i, along, 13, 1.7, 0.45, arms));
            }
            var beam = PortalZ - BeamSize / 2;
            var first = line._towers[0];
            for (var p = 0; p < Phases24.Length; p++)
            {
                var (side, y) = Phases24[p];
                // The portal: a tension string on the beam's back, and the jumper under the beam to the conductor there.
                var clamp = new Vector3((float)BushingXs[p], (float)(BeamY + 0.75 * BeamSize), (float)(beam - StringM));
                line._strings.Add(new InsulatorString(new Vector3(clamp.X, (float)(BeamY + BeamSize / 2), (float)beam), clamp, 0.13));
                line._wires.Add(new Wire("24 kV jumper", true, clamp, new Vector3(clamp.X, (float)(ConductorY + ConductorSize / 2), (float)PortalZ), 0.12));
                // The first tower holds the pull of both spans.
                var near = first.At(side, y, -StringM);
                line._wires.Add(new Wire("24 kV last span", true, clamp, near, 0.35));
                var last = first.At(side, y, StringM);
                line._strings.Add(new InsulatorString(first.At(side, y), near, 0.16));
                line._strings.Add(new InsulatorString(first.At(side, y), last, 0.16));
                line._wires.Add(new Wire("24 kV jumper", true, near, last, 0.5));
                line.Continue("24 kV line", 1, last, side, y, 0.6, 0.9, 0.18);
            }
            line._wires.Add(new Wire("Earth wire", false, new Vector3(0, (float)(BeamY + BeamSize), (float)PortalZ), first.At(0, first.HeightM), 0.2));
            line.Continue("Earth wire", 1, first.At(0, first.HeightM), 0, first.HeightM, 0, 0.7, 0);
            return line;
        }

        /// <summary>A 110 kV line that passes the section at 72 m in the north-west, not connected to it.</summary>
        public static PowerLines Background()
        {
            var line = new PowerLines();
            var along = (X: 0.682, Z: 0.7314);
            var arms = new[] { new Arm(22, 8.6, 8.6) };
            for (var i = -2; i <= 2; i++)
            {
                line._towers.Add(new Tower(-52.7 + along.X * 60 * i, 49.1 + along.Z * 60 * i, along, 29, 4.6, 0.7, arms));
            }
            foreach (var side in new[] { -8.4, -5.8, -3.2, 3.2, 5.8, 8.4 })
            {
                var start = line._towers[0].At(side, 22 - 1.5);
                line._strings.Add(new InsulatorString(line._towers[0].At(side, 22), start, 0.3));
                line.Continue("110 kV line", 1, start, side, 22, 1.5, 1.6, 0.3, beyond: false);
            }
            line.Continue("Earth wire", 1, line._towers[0].At(0, 29), 0, 29, 0, 1.2, 0, beyond: false);
            return line;
        }

        /// <summary>Hangs a wire from <paramref name="from"/> on the towers from number <paramref name="next"/> on and one span beyond the last.</summary>
        private void Continue(string name, int next, Vector3 from, double side, double y, double drop, double sag, double diameter, bool beyond = true)
        {
            for (var i = next; i < _towers.Count; i++)
            {
                var clamp = _towers[i].At(side, y - drop);
                if (drop > 0)
                {
                    _strings.Add(new InsulatorString(_towers[i].At(side, y), clamp, diameter));
                }
                _wires.Add(new Wire(name, name != "Earth wire", from, clamp, sag));
                from = clamp;
            }
            if (beyond)
            {
                _wires.Add(new Wire(name, name != "Earth wire", from, _towers[^1].At(side, y - drop, 34), sag)); // lost in the haze
            }
        }

        /// <summary>The drawn thickness at <paramref name="p"/> of something <paramref name="real"/> metres thick.</summary>
        public static float Thickness(Vector3 p, double real) =>
            (float)Math.Max(real, ThicknessPerM * Math.Sqrt(p.X * p.X + p.Z * p.Z));

        /// <summary>Everything that is drawn: towers, insulators, wires.</summary>
        public IEnumerable<Part> Parts =>
            _towers.Select(t => new Part("Tower", LineKind.Steel, t.At(0, t.HeightM), m => DrawTower(m, t, SceneryMesh.Colour(SteelColour))))
                .Concat(_strings.Select(s => new Part("Insulator string", LineKind.Insulator, s.From, m => DrawString(m, s))))
                .Concat(_wires.Select(w => new Part(w.Name, LineKind.Conductor, w.From, m => DrawWire(m, w))));

        /// <summary>Adds the line to <paramref name="mesh"/>.</summary>
        public void Draw(SceneryMesh mesh) => Draw(_ => mesh);

        /// <summary>Adds each part of the line to the mesh that <paramref name="into"/> gives for its kind.</summary>
        public void Draw(Func<LineKind, SceneryMesh> into)
        {
            foreach (var part in Parts)
            {
                part.Draw(into(part.Kind));
            }
        }

        private void DrawWire(SceneryMesh mesh, Wire wire) =>
            mesh.Rod(wire.Points, p => Thickness(p, wire.Live ? 0.03 : 0.02), SceneryMesh.Colour(wire.Live ? _phase : WireColour));

        /// <summary>Adds only the conductors, which the load current warms.</summary>
        public void DrawPhases(SceneryMesh mesh)
        {
            foreach (var wire in _wires.Where(w => w.Live))
            {
                DrawWire(mesh, wire);
            }
        }

        /// <summary>Adds the towers and insulators.</summary>
        public void DrawStill(SceneryMesh mesh)
        {
            foreach (var part in Parts.Where(p => p.Kind != LineKind.Conductor))
            {
                part.Draw(mesh);
            }
        }

        private static void DrawString(SceneryMesh mesh, InsulatorString s)
        {
            var close = s.From.Length() < 40;
            var rings = close ? 9 : 2; // wide and narrow in turn: four sheds
            var points = Enumerable.Range(0, rings).Select(i => Vector3.Lerp(s.From, s.To, i / (rings - 1f))).ToList();
            var at = 0;
            mesh.Rod(points, _ => (float)(s.DiameterM * (!close ? 1 : at++ % 8 == 0 ? 0.1 : at % 2 == 1 ? 0.4 : 1)), SceneryMesh.Colour(SitePlan.InsulatorColour), close ? 6 : 3);
        }

        private static void DrawTower(SceneryMesh mesh, Tower tower, Vector3 steel)
        {
            foreach (var (from, to, real) in Members(tower))
            {
                mesh.Rod(new[] { from, to }, p => Thickness(p, real), steel);
            }
        }

        /// <summary>The steel members of a lattice tower: from, to and thickness, metres.</summary>
        public static List<(Vector3 From, Vector3 To, double ThickM)> Members(Tower tower)
        {
            var members = new List<(Vector3, Vector3, double)>();
            void Member(Vector3 a, Vector3 b, double thick) => members.Add((a, b, thick));
            Vector3 Leg(int k, double y)
            {
                var half = tower.HalfAt(y);
                return tower.At(k is 0 or 3 ? -half : half, y, k < 2 ? -half : half);
            }
            var thick = tower.HeightM / 130;
            for (var k = 0; k < 4; k++)
            {
                Member(Leg(k, 0), Leg(k, tower.HeightM), thick * 1.3);
            }
            var y = 0.0;
            for (var bay = 0; y < tower.HeightM - 0.8; bay++)
            {
                var top = Math.Min(tower.HeightM, y + Math.Max(1.7 * tower.HalfAt(y) * 2, tower.HeightM / 13));
                for (var k = 0; k < 4; k++)
                {
                    var (a, b) = ((bay + k) % 2 == 0 ? k : (k + 1) % 4, (bay + k) % 2 == 0 ? (k + 1) % 4 : k);
                    Member(Leg(a, y), Leg(b, top), thick * 0.7); // a zigzag up each face
                }
                y = top;
            }
            foreach (var arm in tower.Arms)
            {
                var rise = tower.HeightM / 16;
                foreach (var (side, reach) in new[] { (-1, arm.Left), (1, arm.Right) })
                {
                    if (reach <= 0)
                    {
                        continue;
                    }
                    var half = tower.HalfAt(arm.Y);
                    var tip = tower.At(side * reach, arm.Y);
                    Member(tower.At(side * half, arm.Y, -half), tip, thick);
                    Member(tower.At(side * half, arm.Y, half), tip, thick);
                    Member(tower.At(side * half, Math.Min(tower.HeightM, arm.Y + rise)), tip, thick * 0.8);
                    var middle = (half + reach) / 2;
                    Member(tower.At(side * middle, arm.Y), tower.At(side * half, Math.Min(tower.HeightM, arm.Y + rise)), thick * 0.6);
                }
            }
            return members;
        }
    }
}
