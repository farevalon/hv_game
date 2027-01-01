#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// What the controls and devices of the stations look like (T-395): levers, padlocks, knobs, a relay, a telephone, a call
    /// point, steel profiles. Each stays inside the box of its part in the plan, whose aim area, collider and colour do not change,
    /// and nothing shows a state or a reading that the step asks for. Pure (no Godot types).
    /// </summary>
    public static class PartShapes
    {
        /// <summary>One piece, placed from the bottom centre of the part.</summary>
        public readonly record struct Piece(SmoothShapes Shape, Vector3 At, Quaternion Turn, Look Look);

        private static readonly Look Dark = new(Surface.Plain, 0x2d3136), Grey = new(Surface.Plain, 0x868c91), White = new(Surface.Plain, 0xd9dcde);
        private static readonly Look Black = EquipmentDetails.Black, Glass = EquipmentDetails.Glass, Zinc = PaintBox.Zinc;

        /// <summary>The pieces of <paramref name="part"/>, or null for a part that is drawn as its primitive.</summary>
        public static IReadOnlyList<Piece>? For(StationPart part)
        {
            var build = new Assembly(part);
            switch (part.Name)
            {
                case "isolator" or "switch_panel" or "breaker_control" or "earth_switch" or "handle" or "Operating handle":
                    build.Lever();
                    break;
                case "lock":
                    build.Hasp();
                    break;
                case StationTemplates.Padlock:
                    build.PadlockAndTag();
                    break;
                case "test_point":
                    build.Sockets(Math.Min(0.4 * part.H, 0.03));
                    break;
                case "proving_unit":
                    build.Sockets(0.022, -0.25);
                    build.Sheet(0.4 * part.W, 0.25 * part.H, 0.2 * part.W, 0.62 * part.H, Glass);
                    break;
                case "alarm_point":
                    build.Body();
                    build.Sheet(0.6 * part.W, 0.5 * part.H, 0, 0.5 * part.H, White);
                    build.Button(0.028, 0, 0.5 * part.H, Black);
                    break;
                case "earth_point":
                    build.Body();
                    build.Button(0.045, 0, 0.5 * part.H, Zinc);
                    break;
                case "fan_control" or "ventilation":
                    build.Body();
                    build.Knob(0.42 * part.W, 0.5 * part.H);
                    break;
                case "relay":
                    build.Relay();
                    break;
                case "annunciator":
                    build.Tiles(4, 3, 0.14, Grey);
                    break;
                case "terminal_box":
                    build.Tiles(8, 1, 0.3, Grey, screws: true);
                    break;
                case "phone":
                    build.Phone();
                    break;
                case "Meter":
                    build.Body(White);
                    build.Sheet(0.7 * part.W, 0.22 * part.H, 0, 0.72 * part.H, Glass);
                    build.Button(0.03, 0, 0.3 * part.H, Grey);
                    break;
                case "Alarm lamp":
                    build.Beacon();
                    break;
                case "Barrier post left" or "Barrier post right":
                    build.PostInRail();
                    break;
                case "locker":
                    build.Locker();
                    break;
                case "ir_window" or "gas_gauge":
                    build.Window();
                    break;
                default:
                    if (part.Kind != StationPartKind.Solid || part.Look != Look.Galvanised || part.H < 2)
                    {
                        return null;
                    }
                    build.Profile();
                    break;
            }
            return build.Pieces;
        }

        private sealed class Assembly
        {
            private readonly double _w, _h, _d;
            private readonly StationPart _part;
            private readonly Quaternion _turn = Quaternion.Identity;

            public Assembly(StationPart part)
            {
                _part = part;
                (_w, _h, _d) = (part.W, part.H, part.D);
                if (part.Name == "isolator" && part.X < -2.5) // C11's feeder pillar: the switch looks towards -x
                {
                    (_w, _d) = (_d, _w);
                    _turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2);
                }
            }

            public List<Piece> Pieces { get; } = new();

            /// <summary>Front of the part.</summary>
            private double Front => _d / 2;

            private void Add(SmoothShapes shape, double x, double y, double z, Look look, Quaternion? turn = null)
            {
                // A part whose colour the box of paints cannot hold (it glows, or has a texture) is of that colour alone.
                var one = PaintBox.Fits(_part.Look) || _part.Look == Look.CabinetDark || _part.Look == Look.Steel ? look : _part.Look;
                Pieces.Add(new Piece(shape, Vector3.Transform(new Vector3((float)x, (float)y, (float)z), _turn), _turn * (turn ?? Quaternion.Identity), one));
            }

            private void Block(double w, double h, double d, double x, double y, double z, Look look, double radius = 0.004) =>
                Add(SmoothShapes.RoundedBox(w, h, d, radius), x, y, z, look);

            /// <summary>The housing; it leaves <paramref name="room"/> for what stands on its front.</summary>
            public void Body(Look? look = null, double room = 0.12)
            {
                var depth = _d * (1 - room);
                Block(_w, _h, depth, 0, _h / 2, (depth - _d) / 2, look ?? _part.Look, Math.Min(0.01, 0.2 * _d));
            }

            /// <summary>A flat window or plate on the front of a <see cref="Body"/>, centre at (x, y).</summary>
            public void Sheet(double w, double h, double x, double y, Look look) =>
                Add(SmoothShapes.Panel(w, h, 0.06 * _d, 0.003), x, y, Front - 0.09 * _d, look);

            public void Button(double diameter, double x, double y, Look look) =>
                Add(SmoothShapes.Round(diameter, 0.12 * _d, 0.002, 12), x, y, Front - 0.06 * _d, look, SmoothShapes.Along(x: false));

            /// <summary>A plate, a hub and a grip along the longer side.</summary>
            public void Lever()
            {
                var upright = _h >= _w;
                var (length, across) = upright ? (_h, _w) : (_w, _h);
                Block(upright ? _w : 0.45 * _w, upright ? 0.5 * _h : _h, 0.18 * _d, 0, _h / 2, -0.41 * _d, Black);
                Add(SmoothShapes.Round(0.72 * across, 0.42 * _d, 0.003, 14), 0, _h / 2, -0.12 * _d, Zinc, SmoothShapes.Along(x: false));
                var turn = upright ? Quaternion.Identity : SmoothShapes.Along(x: true);
                Add(SmoothShapes.RoundedBox(0.5 * across, length, 0.36 * _d, 0.16 * across), 0, _h / 2, 0.24 * _d, _part.Look, turn);
                foreach (var end in new[] { -1, 1 }) // the grip is thicker at its ends
                {
                    var at = end * 0.34 * length;
                    Add(SmoothShapes.RoundedBox(0.78 * across, 0.32 * length, 0.48 * _d, 0.2 * across), upright ? 0 : at, _h / 2 + (upright ? at : 0), 0.26 * _d, _part.Look, turn);
                }
            }

            /// <summary>An empty hasp: a plate with a slot and a staple standing out of it, for a padlock's shackle.</summary>
            public void Hasp()
            {
                Block(_w, _h, 0.12 * _d, 0, _h / 2, -0.44 * _d, _part.Look, 0.002);
                Add(SmoothShapes.Panel(0.3 * _w, 0.5 * _h, 0.02 * _d, 0.001), 0, 0.75 * _h, -0.37 * _d, Black);
                foreach (var y in new[] { 0.58, 0.92 })
                {
                    Add(SmoothShapes.Round(0.008, 0.78 * _d, 0.001, 8), 0, y * _h, 0, Zinc, SmoothShapes.Along(x: false));
                }
                Add(SmoothShapes.Round(0.008, 0.34 * _h + 0.008, 0.001, 8), 0, 0.75 * _h, 0.39 * _d, Zinc);
            }

            /// <summary>A closed padlock and, behind its body, a hanging tag with a red band. The shackle goes through the staple of the hasp.</summary>
            public void PadlockAndTag()
            {
                Block(0.06, 0.055, 0.026, 0, 0.0975, 0, _part.Look, 0.006);
                Add(SmoothShapes.Round(0.012, 0.002, 0.0005, 10), 0, 0.09, 0.014, Black, SmoothShapes.Along(x: false));
                foreach (var side in new[] { -1, 1 })
                {
                    Add(SmoothShapes.Round(0.007, 0.036, 0.001, 8), side * 0.018, 0.139, 0, Zinc);
                }
                Add(SmoothShapes.Round(0.007, 0.043, 0.003, 8), 0, _h - 0.0035, 0, Zinc, SmoothShapes.Along(x: true));
                Block(_w, 0.1, 0.002, 0, 0.05, -0.0155, White, 0.0005);
                Block(0.88 * _w, 0.018, 0.002, 0, 0.054, -0.0145, Look.Red, 0.0005);
                foreach (var y in new[] { 0.012, 0.022, 0.032 }) // lines of writing, too small to read
                {
                    Block(0.7 * _w, 0.003, 0.002, 0, y, -0.0145, Dark, 0.0005);
                }
            }

            /// <summary>
            /// A sounder beacon: a housing with slots at both sides and a round, stepped lens in a rim. Only the two colours of the lens
            /// light up (<see cref="EquipmentDetails.Lens"/>).
            /// </summary>
            public void Beacon()
            {
                Body(Dark, room: 0.5);
                var middle = 0.5 * _h;
                void Ring(double diameter, double front, Look look) => // from the housing to this part of the depth
                    Add(SmoothShapes.Round(diameter, front * _d, 0.002, 28), 0, middle, front * _d / 2, look, SmoothShapes.Along(x: false));
                Ring(0.9 * _h, 0.2, Zinc);
                foreach (var (diameter, front) in new[] { (0.8, 0.28), (0.61, 0.36), (0.42, 0.43), (0.23, 0.5) })
                {
                    Ring(diameter * _h, front, EquipmentDetails.Lens);
                    if (front < 0.5)
                    {
                        Ring((diameter - 0.16) * _h, front + 0.01, EquipmentDetails.LensGroove);
                    }
                }
                foreach (var side in new[] { -1, 1 })
                {
                    for (var i = -2; i <= 2; i++)
                    {
                        Add(SmoothShapes.Panel(0.13 * _w, 0.035 * _h, 0.04 * _d, 0.001), side * 0.385 * _w, middle + 0.1 * i * _h, 0.02 * _d, Black);
                    }
                    foreach (var y in new[] { 0.1, 0.9 })
                    {
                        Add(SmoothShapes.Round(0.014, 0.1 * _d, 0.001, 10), side * 0.45 * _w, y * _h, 0.05 * _d, Zinc, SmoothShapes.Along(x: false));
                    }
                }
            }

            /// <summary>A body with three sockets in a row.</summary>
            public void Sockets(double diameter, double x = 0)
            {
                Body();
                foreach (var i in new[] { -1, 0, 1 })
                {
                    Button(diameter, x * _w + i * Math.Min(0.3 * _w, 0.08) * (x == 0 ? 1 : 0.45), 0.5 * _h, Black);
                }
            }

            public void Knob(double diameter, double y)
            {
                Add(SmoothShapes.Panel(0.8 * _w, 0.8 * _w, 0.05 * _d, 0.003), 0, y, 0.4 * _d, White);
                Add(SmoothShapes.Round(diameter, 0.1 * _d, 0.002, 16), 0, y, 0.44 * _d, Black, SmoothShapes.Along(x: false));
                Block(0.2 * diameter, 0.9 * diameter, 0.05 * _d, 0, y, 0.475 * _d, Black, 0.001);
            }

            public void Relay()
            {
                Body(Dark);
                Sheet(0.5 * _w, 0.22 * _h, -0.12 * _w, 0.74 * _h, Glass);
                for (var i = 0; i < 4; i++)
                {
                    Button(0.012, 0.32 * _w, (0.6 + 0.08 * i) * _h, Grey); // lamps, none lit
                    Block(0.12 * _w, 0.09 * _h, 0.08 * _d, (-0.3 + 0.2 * i) * _w, 0.42 * _h, 0.42 * _d, Grey, 0.002);
                }
                Sheet(0.8 * _w, 0.16 * _h, 0, 0.16 * _h, Grey);
            }

            public void Tiles(int columns, int rows, double gap, Look look, bool screws = false)
            {
                Body(Dark);
                var (w, h) = (0.94 * _w / columns, 0.88 * _h / rows);
                for (var c = 0; c < columns; c++)
                {
                    for (var r = 0; r < rows; r++)
                    {
                        var (x, y) = ((c + 0.5 - columns / 2.0) * w, _h / 2 + (r + 0.5 - rows / 2.0) * h);
                        Sheet(w * (1 - gap), h * (1 - gap), x, y, look);
                        if (screws)
                        {
                            Button(0.5 * w, x, y - 0.22 * h, Zinc);
                            Button(0.5 * w, x, y + 0.22 * h, Zinc);
                        }
                    }
                }
            }

            public void Phone()
            {
                Body(room: 0.35);
                Block(0.3 * _w, 0.86 * _h, 0.25 * _d, -0.28 * _w, _h / 2, 0.27 * _d, Black, 0.008);
                foreach (var end in new[] { 0.16, 0.84 })
                {
                    Block(0.36 * _w, 0.2 * _h, 0.35 * _d, -0.28 * _w, end * _h, 0.32 * _d, Black, 0.01);
                }
                for (var key = 0; key < 12; key++)
                {
                    Block(0.1 * _w, 0.06 * _h, 0.08 * _d, (0.06 + 0.15 * (key % 3)) * _w, (0.3 + 0.1 * (key / 3)) * _h, 0.17 * _d, Dark, 0.002);
                }
                Add(SmoothShapes.Panel(0.42 * _w, 0.1 * _h, 0.05 * _d, 0.002), 0.21 * _w, 0.8 * _h, 0.17 * _d, White);
            }

            /// <summary>The steel locker: two doors with louvres and handles.</summary>
            public void Locker()
            {
                var paint = _part.Look;
                Block(_w, _h, _d - 0.02, 0, _h / 2, -0.01, paint, 0.012);
                foreach (var side in new[] { -1, 1 })
                {
                    var x = side * _w / 4;
                    Add(SmoothShapes.Panel(_w / 2 - 0.012, _h - 0.1, 0.006, 0.005), x, _h / 2 + 0.03, Front - 0.017, paint);
                    for (var i = 0; i < 10; i++)
                    {
                        Add(SmoothShapes.Louvre(0.2, 0.018, 0.01), x, (i < 5 ? 0.2 : _h - 0.22) + 0.03 * (i % 5), Front - 0.009, paint);
                    }
                    Block(0.018, 0.14, 0.012, side * 0.05, 0.5 * _h, Front - 0.007, Zinc);
                }
                Add(SmoothShapes.Panel(_w - 0.03, 0.06, 0.004, 0.002), 0, 0.035, Front - 0.018, Black);
            }

            /// <summary>A round window or gauge: a bright rim and dark glass. The disc is centred on its place.</summary>
            public void Window()
            {
                Add(SmoothShapes.Round(_w, 0.6 * _d, 0.002, 28), 0, 0, -0.2 * _d, Zinc, SmoothShapes.Along(x: false));
                Add(SmoothShapes.Round(0.84 * _w, _d, 0.001, 28), 0, 0, 0, Glass, SmoothShapes.Along(x: false));
            }

            /// <summary>A barrier's post that ends inside its rail: 2 mm slimmer than its box, so that the two never share a face (T-543).</summary>
            public void PostInRail()
            {
                const double inside = 0.002;
                Add(SmoothShapes.Block(_w - 2 * inside, _h - inside, _d - 2 * inside), 0, (_h - inside) / 2, 0, _part.Look);
            }

            /// <summary>A rolled steel post: two flanges and what is between them.</summary>
            public void Profile()
            {
                var flange = 0.09 * _d;
                foreach (var side in new[] { -1, 1 })
                {
                    Add(SmoothShapes.Block(_w, _h, flange), 0, _h / 2, side * (_d - flange) / 2, _part.Look);
                }
                Add(SmoothShapes.Block(0.45 * _w, _h, _d - 2 * flange), 0, _h / 2, 0, _part.Look);
            }
        }
    }
}
