#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// What joins the parts of a station (T-386), so that no conductor, cable, rod or handle ends in the air: insulated cables
    /// with outdoor sealing ends below the live parts, brackets, the drives of switches, back plates of handles and boards.
    /// <para>
    /// Display only: no collider, no aim target, nothing the rules know. Everything that touches a live part is insulated or
    /// an insulator, so no bare conductor is drawn that the rules do not know, and no dead part looks fed by one. The live
    /// parts themselves stay in <see cref="StationPlan"/>.
    /// </para>
    /// In the station's own frame, metres. Pure (no Godot types).
    /// </summary>
    public sealed class Connections
    {
        /// <summary>The shape of a <see cref="Link"/>.</summary>
        public enum LinkShape
        {
            /// <summary>A box from its lowest to its highest corner.</summary>
            Box,

            /// <summary>A round rod between two points.</summary>
            Rod,

            /// <summary>A shedded insulator from its foot to its cap.</summary>
            Insulator,
        }

        /// <summary>One piece.</summary>
        /// <param name="Name">What it is.</param>
        /// <param name="Shape">Its shape.</param>
        /// <param name="Look">Its material.</param>
        /// <param name="From">The lowest corner, or one end.</param>
        /// <param name="To">The highest corner, or the other end.</param>
        /// <param name="Width">Diameter of a rod or of an insulator's core.</param>
        /// <param name="Until">Shown until the step on this target is done, or null.</param>
        /// <param name="After">Shown only after the step on this target is done, or null.</param>
        public sealed record Link(string Name, LinkShape Shape, Look Look, Vector3 From, Vector3 To, double Width = 0, string? Until = null, string? After = null)
        {
            /// <summary>True if a step changes it, so that it cannot be joined with the still meshes.</summary>
            public bool Changes => Until != null || After != null;
        }

        /// <summary>Insulated cable: black sheath.</summary>
        public static readonly Look Cable = EquipmentDetails.Black;

        /// <summary>Diameters of a 24 kV cable, a low-voltage cable and a sealing end's core, metres.</summary>
        private const double CableM = 0.045, WireM = 0.024, SealM = 0.06;

        private readonly List<Link> _links = new();
        private string? _until, _after;

        private static readonly Dictionary<string, Action<Connections>> Builders = new()
        {
            ["disconnector"] = c => c.Disconnector(),
            ["cabinet_24kv"] = c => c.OpenCell(),
            ["ct_vt"] = c => c.InstrumentTransformers(),
            ["switchgear_ppe"] = c => c.Box("Handle shaft", Look.Steel, 0.271, 0.329, 1.2, 1.35, 0.195, 0.225),
            ["lv_panel_460"] = c => c.Tails(0.1, new[] { -0.62, -0.57, -0.52 }),
            ["switchgear_bay"] = c => c.FeederBay(),
            ["tester_bay"] = c => c.Box("Board strip", Look.Steel, -1.03, -0.97, 1.0, 1.7, 0.225, 0.262),
            ["operating_area"] = c => c.FusedTransformer(),
            ["victim"] = c => c.MainSwitch(),
            ["fire_cabinet"] = c => c.FeederPillar(),
            ["ir_disconnector"] = c => c.ThreePoleDisconnector(),
            ["control_room"] = c => c.Box("Board strip", Look.Steel, -1.03, -0.97, 1.25, 1.7, 0.6, 0.634),
        };

        /// <summary>The pieces of <paramref name="plan"/>'s station.</summary>
        public static IReadOnlyList<Link> For(StationPlan plan)
        {
            var connections = new Connections();
            if (Builders.TryGetValue(plan.Case.Station, out var build))
            {
                build(connections);
            }
            return connections._links;
        }

        private static Vector3 P(double x, double y, double z) => new((float)x, (float)y, (float)z);

        private void Box(string name, Look look, double x0, double x1, double y0, double y1, double z0, double z1) =>
            _links.Add(new Link(name, LinkShape.Box, look, P(x0, y0, z0), P(x1, y1, z1), 0, _until, _after));

        private void Rod(string name, Look look, double diameter, params Vector3[] points)
        {
            for (var i = 0; i + 1 < points.Length; i++)
            {
                _links.Add(new Link(name, LinkShape.Rod, look, points[i], points[i + 1], diameter, _until, _after));
            }
        }

        /// <summary>An outdoor sealing end: the cable comes in at the foot, the cap touches the conductor above.</summary>
        private void Seal(Vector3 foot, Vector3 cap) =>
            _links.Add(new Link("Sealing end", LinkShape.Insulator, Look.Insulator, foot, cap, SealM));

        /// <summary>
        /// C02. The blade turns about the left insulator. Closed, it lies in the right contact; open, the gap there is free, and
        /// the linkage from the operating rod has turned over.
        /// </summary>
        private void Disconnector()
        {
            foreach (var side in new[] { -1, 1 })
            {
                double X(double x) => side * x;
                // An insulating cover joins the blade's hinge or contact on the insulator to the line connection beside it.
                Box("Contact cover", Cable, Math.Min(X(0.57), X(0.83)), Math.Max(X(0.57), X(0.83)), 3.135, 3.285, -0.075, 0.075);
                Box("Bracket", Look.Steel, Math.Min(X(0.9), X(1.62)), Math.Max(X(0.9), X(1.62)), 2.64, 2.7, -0.04, 0.04);
                Seal(P(X(1.55), 2.7, 0), P(X(1.55), 3.15, 0));
                Rod("24 kV cable", Cable, CableM, P(X(0.8), 2.48, -0.135), P(X(1.1), 2.5, -0.13), P(X(1.45), 2.54, -0.05), P(X(1.55), 2.66, 0));
            }
            // The mechanism: a plate on the right post that carries handle and lock, and the rod up to a shaft on the crossbar.
            Box("Mechanism plate", Look.Steel, 0.86, 0.98, 0.66, 1.12, 0.1, 0.145);
            Box("Handle shaft", Look.Steel, 0.9, 0.94, 1.02, 1.06, 0.14, 0.17);
            Box("Clamp", Look.Steel, 0.84, 0.95, 1.9, 1.95, 0.1, 0.145);
            Box("Gear", Look.Steel, 0.86, 0.98, 2.56, 2.78, 0.1, 0.24);
            Rod("Shaft", Look.Steel, 0.04, P(0.92, 2.72, 0.2), P(-0.05, 2.72, 0.2));
            // The insulated link, 0.58 m from the blade's hinge at (-0.6, 3.2): the lever turns up when the switch opens.
            const double lever = 0.3, x = -0.02, z = 0.225, reach = 0.58, open = 1.1; // StationTemplates turns the blade by 1.1
            _until = "handle";
            Rod("Lever", Look.Steel, 0.035, P(x, 2.72, z), P(x, 2.72 - lever, z));
            Rod("Insulated link", Look.Insulator, 0.03, P(x, 2.72 - lever, z), P(x, 3.18, 0.045));
            (_until, _after) = (null, "handle");
            Rod("Lever", Look.Steel, 0.035, P(x, 2.72, z), P(x, 2.72 + lever, z));
            Rod("Insulated link", Look.Insulator, 0.03, P(x, 2.72 + lever, z), P(-0.6 + reach * Math.Cos(open), 3.2 + reach * Math.Sin(open), 0.045));
            _after = null;
        }

        /// <summary>C01: the cables come up through the floor of the open cell.</summary>
        private void OpenCell()
        {
            Box("Floor plate", Look.Steel, -0.27, 0.27, 0, 0.02, 0.3, 0.4);
            foreach (var x in new[] { -0.17, 0, 0.17 })
            {
                Rod("24 kV cable", Cable, 0.05, P(x, 0.02, 0.35), P(x, 0.41, 0.35));
            }
        }

        /// <summary>Insulated wires from height <paramref name="y"/> to the three open busbars of v1's low-voltage panel, on their front.</summary>
        private void Tails(double y, double[] xs)
        {
            var bars = new[] { 1.48, 1.63, 1.78 };
            for (var i = 0; i < bars.Length; i++)
            {
                var bar = bars[y < 1 ? i : bars.Length - 1 - i];
                Rod("Insulated wire", Cable, WireM, P(xs[i], y, -0.067), P(xs[i], bar, -0.067));
            }
        }

        /// <summary>C03: a cable to each end of the conductor over the transformers, and their secondary wires to the terminal cabinet.</summary>
        private void InstrumentTransformers()
        {
            foreach (var side in new[] { -1, 1 })
            {
                double X(double x) => side * x;
                Box("Bracket", Look.Steel, Math.Min(X(0.68), X(1.29)), Math.Max(X(0.68), X(1.29)), 2.64, 2.72, -0.24, -0.16);
                Box("Support", Look.Steel, Math.Min(X(1.22), X(1.28)), Math.Max(X(1.22), X(1.28)), 2.7, 3.5, -0.23, -0.17);
                Seal(P(X(1.25), 3.48, -0.2), P(X(0.89), 4.0, -0.2));
                Rod("24 kV cable", Cable, CableM, P(X(0.6), 2.62, -0.335), P(X(0.9), 2.62, -0.33), P(X(1.25), 2.68, -0.26), P(X(1.25), 3.46, -0.25), P(X(1.24), 3.51, -0.2));
                Rod("Secondary wire", Cable, WireM, P(X(0.49), 2.79, -0.2), P(X(0.49), 1.25, -0.2), P(X(0.29), 1.25, -0.1));
            }
            foreach (var y in new[] { 0.95, 1.4 })
            {
                Box("Rail", Look.Steel, -0.52, 0.52, y, y + 0.05, -0.2, -0.12); // carries the terminal cabinet between the posts
            }
            Box("Board strip", Look.Steel, -0.03, 0.03, 1.5, 1.95, 0.09, 0.126);
        }

        /// <summary>
        /// C07: both bays rest on insulating plates on the beam. The feeder's cable comes from the drive cabinet, where the switch is, so
        /// opening it needs no change here; the live neighbour has its own cables.
        /// </summary>
        private void FeederBay()
        {
            Box("Cable rail", Look.Steel, -1.27, 1.27, 2.52, 2.58, -0.6, -0.54);
            foreach (var x in new[] { -1.2, 0, 1.2 })
            {
                Box("Rail arm", Look.Steel, x - 0.03, x + 0.03, 2.66, 2.72, -0.6, -0.37);
                Box("Rail arm", Look.Steel, x - 0.03, x + 0.03, 2.52, 2.7, -0.6, -0.54);
            }
            foreach (var side in new[] { -1, 1 })
            {
                double X(double x) => side * x;
                Box("Insulating plate", Look.Insulator, Math.Min(X(0.07), X(1.13)), Math.Max(X(0.07), X(1.13)), 3.0, 3.052, -0.385, -0.215);
                foreach (var x in new[] { 0.28, 0.98 })
                {
                    Seal(P(X(x), 2.58, -0.57), P(X(x), 3.05, -0.42));
                }
                Rod("24 kV cable", Cable, CableM, P(X(1.2), 2.62, -0.41), P(X(1.1), 2.63, -0.47), P(X(0.98), 2.6, -0.565));
            }
            Rod("24 kV cable", Cable, CableM, P(0, 2.62, -0.41), P(0.14, 2.63, -0.47), P(0.28, 2.6, -0.565));
            Rod("24 kV cable", Cable, CableM, P(-0.28, 1.58, -0.16), P(-0.28, 2.3, -0.3), P(-0.28, 2.5, -0.5), P(-0.28, 2.6, -0.565));
            Box("Cabinet rail", Look.Steel, -1.24, 0.04, 0.9, 0.96, -0.235, -0.195);
            Box("Board rail", Look.Steel, -0.04, 1.24, 1.6, 1.66, -0.228, -0.212);
            Box("Earthing strip", Look.Steel, -0.22, -0.18, 0, 0.61, -0.06, -0.04);
            Box("Lock hasp", Look.Steel, -0.62, -0.58, 1.22, 1.26, 0.095, 0.12);
        }

        /// <summary>
        /// C09: from the switch cabinet underground and up beside the tank to the lower end of each fuse, from its upper end by an
        /// insulated wire to the transformer's terminal. Taking a fuse out opens the way.
        /// </summary>
        private void FusedTransformer()
        {
            foreach (var x in new[] { -0.56, 0.56 })
            {
                Box("Bracket foot", Look.Steel, x - 0.025, x + 0.025, 2.29, 2.56, -0.84, -0.53);
            }
            Box("Cable rail", Look.Steel, -0.58, 0.58, 2.5, 2.56, -0.84, -0.78);
            foreach (var y in new[] { 1.4, 2.25 })
            {
                Box("Pipe clamp", Look.Steel, -1.08, -0.69, y, y + 0.04, -0.87, -0.83);
            }
            foreach (var x in new[] { -0.4, 0, 0.4 })
            {
                Seal(P(x, 2.56, -0.81), P(x, 3.06, -0.6));
                Rod("24 kV cable", Cable, 0.035, P(-1.07, 2.32, -0.85), P(-0.85, 2.42, -0.86 - 0.03 * x), P(x - 0.1, 2.44, -0.86 - 0.03 * x), P(x, 2.57, -0.81));
                Rod("Insulated wire", Cable, WireM, P(x, 3.2, -1.05), P(x, 3.27, -0.85), P(x, 3.27, -0.59));
            }
            Box("Board strip", Look.Steel, -1.63, -1.57, 1.15, 1.6, -0.08, -0.044);
            Box("Board strip", Look.Steel, 1.87, 1.93, 0.95, 1.45, 1.0, 1.036);
        }

        /// <summary>C10: from the main switch a conduit above head height to the top of the panel, and wires to its busbars.</summary>
        private void MainSwitch()
        {
            const double x = -0.38, high = 2.4;
            Rod("Conduit", Look.Steel, 0.05, P(-2.4, 1.49, 0.2), P(-2.4, high, 0.2), P(-2.4, high, -0.25), P(x, high, -0.25), P(x, 1.99, -0.25));
            Rod("Insulated wires", Cable, 0.05, P(x, 1.98, -0.25), P(x, 1.93, -0.09));
            Box("Wire block", Cable, -0.47, -0.29, 1.9, 1.95, -0.125, -0.055);
            Tails(1.91, new[] { -0.43, -0.38, -0.33 });
            Box("Board strip", Look.Steel, -2.43, -2.37, 1.5, 1.9, 0.2, 0.302);
        }

        /// <summary>C11: a metal duct over v1's black strip, from the feeder pillar's side to the cabinet's side.</summary>
        private void FeederPillar()
        {
            Box("Cable duct", Look.Steel, -2.23, -2.16, 0, 0.45, 0.36, 0.48);
            Box("Cable duct", Look.Steel, -2.2, -0.66, 0, 0.026, 0.28, 0.42);
            Box("Cable duct", Look.Steel, -0.73, -0.655, 0, 0.21, 0.04, 0.42);
            Box("Cable duct", Look.Steel, -0.73, -0.55, 0.15, 0.21, 0.04, 0.16);
            Box("Cable duct", Look.Steel, -0.61, -0.545, 0.15, 0.6, 0.04, 0.16);
            Box("Board strip", Look.Steel, -2.584, -2.5, 1.15, 1.6, 0.57, 0.63);
            Box("Board strip", Look.Steel, 1.57, 1.63, 1.25, 1.7, 1.19, 1.236);
        }

        /// <summary>C12: the two lines of each phase end on cables on a frame behind the switch, and the drive reaches the blades.</summary>
        private void ThreePoleDisconnector()
        {
            foreach (var x in new[] { -1.3, 1.3 })
            {
                Box("Frame arm", Look.Steel, x - 0.035, x + 0.035, 2.5, 2.57, -1.29, -0.08);
            }
            Box("Frame", Look.Steel, -1.335, 1.335, 2.56, 2.63, -0.96, -0.9);
            Box("Frame", Look.Steel, -1.335, 1.335, 2.56, 2.63, -1.29, -1.22);
            Rod("24 kV cable", Cable, 0.06, P(-1.3, 2.47, -0.125), P(-1.3, 2.47, -1.15), P(-1.2, 2.53, -1.24), P(0.7, 2.53, -1.24));
            Rod("24 kV cable", Cable, 0.06, P(1.3, 2.47, -0.125), P(1.3, 2.47, -0.84), P(1.2, 2.53, -0.93), P(-0.7, 2.53, -0.93));
            foreach (var x in new[] { -0.7, 0, 0.7 })
            {
                Seal(P(x, 2.63, -0.93), P(x, 3.19, -0.93));
                Box("Support", Look.Steel, x - 0.03, x + 0.03, 2.62, 3.4, -1.285, -1.225); // 0.23 m behind the line: outside the live working zone
                Seal(P(x, 3.38, -1.25), P(x, 3.91, -0.95));
                Rod("24 kV cable", Cable, CableM, P(x, 2.53, -1.2), P(x, 3.36, -1.205), P(x, 3.4, -1.24));
                Rod("Insulated link", Look.Insulator, 0.025, P(x + 0.12, 2.72, 0.17), P(x + 0.035, 3.18, 0.17));
            }
            Box("Gear", Look.Steel, -1.21, -1.09, 2.48, 2.76, 0.1, 0.2);
            Rod("Shaft", Look.Steel, 0.04, P(-1.15, 2.72, 0.17), P(0.84, 2.72, 0.17));
            Box("Clamp", Look.Steel, -1.25, -1.12, 1.9, 1.95, 0.08, 0.14);
            Box("Handle shaft", Look.Steel, -1.17, -1.13, 1.02, 1.06, 0.1, 0.15);
        }
    }
}
