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
    }
}
