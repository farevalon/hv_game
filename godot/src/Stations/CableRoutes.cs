#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.World;
using static HvGame.World.SiteDimensions;

namespace HvGame.Stations
{
    /// <summary>
    /// How the stations are fed (T-380), on the levels of the kiosk's single-line diagram (web/js/scada.js): cables in
    /// trenches under flush concrete covers, from the portal (24 kV), from transformer T1 (460 V) and from the auxiliary
    /// building outside the fence with T2 and the 240 V busbar. At each housing a duct with a gland goes up behind it.
    /// <para>
    /// Display only: no collider, no aim target, no live part, nothing the rules know. A cable vanishes in the ground, so it
    /// never shows whether a part is live, and nothing bare leads to a part that a step isolates, earths or removes.
    /// Overhead conductors are not possible between the stations: 5 m is the limit for structures on the site, too low
    /// above a hand raised on a ladder.
    /// </para>
    /// Pure (no Godot types).
    /// </summary>
    public sealed class CableRoutes
    {
        /// <summary>The covers' top, metres: below the walkway (5 mm), which passes over them, and below the contact shade.</summary>
        public const double CoverM = 0.003;

        /// <summary>Width of the main trench and of a branch, metres.</summary>
        public const double TrunkW = 0.5, BranchW = 0.3;

        /// <summary>The main trench runs east and west from the transformer at this z, between the stations; the south branch at this x.</summary>
        public const double TrunkZ = TankZ, SouthX = 2.9;

        /// <summary>A branch passes this far behind a station, metres.</summary>
        public const double BehindM = 0.3;

        /// <summary>The main trench ends this far outside the fence, under the grass in front of the auxiliary building, metres.</summary>
        public const double BeyondFenceM = 1.6;

        /// <summary>A flush cover on the ground, world x and z, metres.</summary>
        public readonly record struct Cover(double X0, double X1, double Z0, double Z1);

        /// <summary>A visible piece, bottom centre and size in the world, metres; a round one is a rod along its longest side.</summary>
        public readonly record struct Piece(string Name, Look Look, double X, double Y, double Z, double W, double H, double D, bool Round = false);

        /// <summary>A cable of a station.</summary>
        /// <param name="Station">The station it belongs to.</param>
        /// <param name="Voltage">The pool's voltage key.</param>
        /// <param name="Bus">The device of scada.js it hangs from.</param>
        /// <param name="Outgoing">True for the side that the station feeds.</param>
        /// <param name="X">Where it comes up, world x.</param>
        /// <param name="Z">World z.</param>
        public sealed record Cable(StationPlan Station, string Voltage, string Bus, bool Outgoing, double X, double Z);

        /// <summary>
        /// Where a cable goes up behind a housing: local x, the housing's back, the duct's height, and whether it is a
        /// pipe on a post or a duct at a cabinet. <c>Below</c>: the pipe goes into a housing from below, without a gland.
        /// </summary>
        internal readonly record struct Entry(double X, double Back, double Height, bool Post = false, bool Below = false, string? Voltage = null, bool Outgoing = false);

        // Every station of the pool. A post carries its cable to the steelwork below the insulators: no bare link is drawn.
        internal static readonly Dictionary<string, Entry[]> Entries = new()
        {
            ["cabinet_24kv"] = new[] { new Entry(-0.85, -0.4, 0.45), new Entry(0.85, -0.4, 0.45, Outgoing: true) },
            ["disconnector"] = new[] { new Entry(-0.8, -0.1, 2.45, true), new Entry(0.8, -0.1, 2.45, true, Outgoing: true) },
            ["ct_vt"] = new[] { new Entry(-0.6, -0.3, 2.6, true), new Entry(0.6, -0.3, 2.6, true, Outgoing: true) },
            ["switchgear_ppe"] = new[] { new Entry(0.85, -1.0, 0.45) },
            ["lv_panel_460"] = new[] { new Entry(0, -0.5, 0.45) },
            ["ir_panel"] = new[] { new Entry(0, -0.5, 0.45) },
            // The feeder through its drive cabinet; the neighbour from the middle post to the right one.
            ["switchgear_bay"] = new[]
            {
                new Entry(-0.6, -0.015, 0.6, true, Below: true), new Entry(-1.2, -0.375, 2.6, true, Outgoing: true),
                new Entry(0, -0.375, 2.6, true), new Entry(1.2, -0.375, 2.6, true, Outgoing: true),
            },
            ["tester_bay"] = new[] { new Entry(0.3, -0.5, 0.45) },
            // T3's switch cabinet, and T3's low-voltage side.
            ["operating_area"] = new[] { new Entry(-1.6, -0.35, 0.45), new Entry(-1.07, -0.815, 2.3, true, Outgoing: true), new Entry(0.5, -1.8, 0.7, Voltage: "lv240", Outgoing: true) },
            ["victim"] = new[] { new Entry(-2.4, 0.17, 0.95, true) }, // the main switch; Connections draws the conduit to the panel
            ["fire_cabinet"] = new[] { new Entry(-2.4, 0.35, 0.45) }, // the feeder pillar; v1's cover strip leads on to the cabinet
            ["ir_disconnector"] = new[] { new Entry(-1.3, -0.09, 2.45, true), new Entry(1.3, -0.09, 2.45, true, Outgoing: true) },
            ["control_room"] = new[] { new Entry(-1.4, -0.6, 0.45, Voltage: "hv24"), new Entry(-2.4, -0.5, 0.45, Voltage: "lv460") },
        };

        /// <summary>The busbar of each voltage (scada.js <c>BAY_BUS</c>).</summary>
        public static readonly IReadOnlyDictionary<string, string> Buses =
            new Dictionary<string, string> { ["hv24"] = "bus24", ["lv460"] = "bus460", ["lv240"] = "bus240" };

        /// <summary>The joints of the walkway's slabs have this colour too: one material for both.</summary>
        public static readonly Look JointLook = new(Surface.Plain, 0x55524b);

        private static readonly Look Tank = new(Surface.Weathered, SitePlan.TransformerColour);

        private readonly List<Cover> _covers = new();
        private readonly List<Piece> _pieces = new();
        private readonly List<Cable> _cables = new();

        /// <summary>The covers; they do not overlap.</summary>
        public IReadOnlyList<Cover> Covers => _covers;

        /// <summary>Ducts, pipes, glands and the terminations at the portal and the transformer.</summary>
        public IReadOnlyList<Piece> Pieces => _pieces;

        /// <summary>The stations' cables.</summary>
        public IReadOnlyList<Cable> Cables => _cables;

        /// <summary>The joints between cover slabs: thin dark lines across them.</summary>
        public IEnumerable<Piece> Joints => _covers.SelectMany(c =>
        {
            var (w, d) = (c.X1 - c.X0, c.Z1 - c.Z0);
            var alongX = w > d;
            var n = (int)Math.Round((alongX ? w : d) / 0.75);
            return Enumerable.Range(1, Math.Max(0, n - 1)).Select(i => new Piece("Joint", JointLook,
                alongX ? c.X0 + w * i / n : (c.X0 + c.X1) / 2, CoverM, alongX ? (c.Z0 + c.Z1) / 2 : c.Z0 + d * i / n,
                alongX ? 0.01 : w, 0.0004, alongX ? d : 0.01));
        });

        /// <summary>The routes to <paramref name="stations"/> (null: not built) on <paramref name="site"/>.</summary>
        public static CableRoutes For(SitePlan site, IEnumerable<StationPlan?> stations)
        {
            var routes = new CableRoutes();
            var built = stations.OfType<StationPlan>().Where(s => Entries.ContainsKey(s.Case.Station)).ToList();
            var emergency = built.Where(s => s.Slot == site.Layout.EmergencySlot).ToList();
            var cases = built.Except(emergency).ToList();
            var fence = site.Half;
            routes.AddTransformer();

            // The main trench: east under the fence to the auxiliary building, west as far as a station needs it.
            routes.Lay(SlabW / 2, fence + BeyondFenceM, TrunkZ - TrunkW / 2, TrunkZ + TrunkW / 2);
            var west = cases.Where(s => Side(s) < 0).Select(s => -Behind(s).X).DefaultIfEmpty(-SouthX).Max();
            routes.Lay(-west - BranchW / 2, -SlabW / 2, TrunkZ - TrunkW / 2, TrunkZ + TrunkW / 2);
            foreach (var side in new[] { -1, 1 }) // to the pipe on each portal mast
            {
                routes.Branch((side * SouthX, TrunkZ), (side * SouthX, PortalZ + 0.3));
                routes.Branch((side * SouthX, PortalZ + 0.3), (side * MastX, PortalZ + 0.3));
            }
            foreach (var s in cases)
            {
                var side = Side(s);
                var back = Behind(s);
                var from = side == 0 ? (X: SouthX, back.Z) : (back.X, Z: TrunkZ);
                if (side == 0)
                {
                    routes.Branch((SouthX, TrunkZ), from);
                }
                routes.Connect(s, from);
            }
            foreach (var s in emergency)
            {
                // The kiosk: from behind the station next to it.
                var next = cases.Where(c => Side(c) > 0).OrderBy(c => Math.Abs(c.Slot.Z - s.Slot.Z)).FirstOrDefault();
                var x = next != null ? Behind(next).X : fence - 1;
                var at = s.ToWorld(Entries[s.Case.Station][0].X, 0, 0);
                routes.Branch((x, TrunkZ), (x, at.Z));
                routes.Branch((x, at.Z), (Behind(s).X, at.Z));
                routes.Connect(s, (Behind(s).X, at.Z));
            }
            return routes;
        }

        /// <summary>-1 for a station on the west side, 1 on the east side, 0 on the south side.</summary>
        private static int Side(StationPlan s) => Math.Abs(s.Slot.X) < SouthX ? 0 : Math.Sign(s.Slot.X);

        /// <summary>The line behind a station along which its branch runs, local z.</summary>
        internal static double BackLine(StationPlan s) => s.Parts.Where(p => p.IsObstacle && p.Rotation == default)
            .Min(p => (p.Group != null ? s.GroupAt(p.Group).Z : 0) + p.Z - p.D / 2) - BehindM;

        /// <summary>The middle of the line behind a station, world.</summary>
        private static (double X, double Z) Behind(StationPlan s)
        {
            var (x, _, z) = s.ToWorld(0, 0, BackLine(s));
            return (x, z);
        }

        /// <summary>From <paramref name="from"/> along the line behind the station to each of its entries.</summary>
        private void Connect(StationPlan s, (double X, double Z) from)
        {
            var line = BackLine(s);
            (double X, double Z) World(double x, double z)
            {
                var p = s.ToWorld(x, 0, z);
                return (p.X, p.Z);
            }
            foreach (var e in Entries[s.Case.Station])
            {
                var turn = World(e.X, line);
                Branch(from, turn);
                Branch(turn, World(e.X, e.Back - BranchW / 2)); // ends at the housing
                var voltage = e.Voltage ?? s.Case.Voltage;
                var depth = e.Post ? 0.07 : 0.06;
                var at = World(e.X, e.Back - depth / 2);
                _cables.Add(new Cable(s, voltage, Buses[voltage], e.Outgoing, at.X, at.Z));
                var turned = Math.Abs(Math.Sin(s.Yaw)) > 0.5;
                void Add(string name, Look look, double y, double w, double h, double d) =>
                    _pieces.Add(new Piece(name, look, at.X, y, at.Z, turned ? d : w, h, turned ? w : d, e.Post));
                if (e.Post)
                {
                    Add("Cable pipe", Look.Steel, 0, 0.07, e.Height, 0.07);
                    if (!e.Below)
                    {
                        Add("Gland", EquipmentDetails.Black, e.Height, 0.05, 0.05, 0.05);
                    }
                }
                else
                {
                    Add("Cable duct", Look.Steel, 0, 0.18, e.Height, 0.06);
                    Add("Gland", EquipmentDetails.Black, e.Height, 0.12, 0.04, 0.05);
                }
            }
        }

        /// <summary>
        /// The 24 kV cables on the portal: from the ground up both masts, along the beam and through sealing ends to its
        /// conductors, which are always live. T1's 460 V cables: terminal boxes on both short sides, below the signs.
        /// </summary>
        private void AddTransformer()
        {
            var front = PortalZ + MastSize / 2 + 0.04;
            var cable = PortalZ + BeamSize / 2 + 0.03;
            foreach (var side in new[] { -1, 1 })
            {
                _pieces.Add(new Piece("Cable pipe", Look.Steel, side * MastX, 0, front, 0.08, BeamY + 0.12, 0.08, true));
                _pieces.Add(new Piece("Terminal box", Tank, side * (TankW / 2 + 0.06), 0.32, TankZ, 0.12, 0.38, 0.36));
                foreach (var dz in new[] { -0.1, 0, 0.1 })
                {
                    _pieces.Add(new Piece("460 V cable", EquipmentDetails.Black, side * (TankW / 2 + 0.06), SlabH, TankZ + dz, 0.045, 0.28, 0.045, true));
                }
            }
            _pieces.Add(new Piece("24 kV cable", EquipmentDetails.Black, 0, BeamY + 0.07, cable, 2 * MastX, 0.06, 0.06, true));
            foreach (var x in BushingXs)
            {
                var foot = ConductorY + ConductorSize;
                _pieces.Add(new Piece("Sealing end", Look.Insulator, x, foot, cable, 0.06, BeamY + 0.07 - foot, 0.06, true));
            }
        }

        /// <summary>A branch between two points on a line along x or z.</summary>
        private void Branch((double X, double Z) a, (double X, double Z) b)
        {
            const double h = BranchW / 2;
            Lay(Math.Min(a.X, b.X) - h, Math.Max(a.X, b.X) + h, Math.Min(a.Z, b.Z) - h, Math.Max(a.Z, b.Z) + h);
        }

        /// <summary>Adds covers where none lie yet.</summary>
        private void Lay(double x0, double x1, double z0, double z1)
        {
            var left = new List<Cover> { new(x0, x1, z0, z1) };
            foreach (var old in _covers)
            {
                left = left.SelectMany(c => Without(c, old)).ToList();
            }
            _covers.AddRange(left);
        }

        private static IEnumerable<Cover> Without(Cover c, Cover old)
        {
            const double tiny = 1e-3;
            if (c.X1 <= old.X0 + tiny || c.X0 >= old.X1 - tiny || c.Z1 <= old.Z0 + tiny || c.Z0 >= old.Z1 - tiny)
            {
                yield return c;
                yield break;
            }
            var (z0, z1) = (Math.Max(c.Z0, old.Z0), Math.Min(c.Z1, old.Z1));
            foreach (var piece in new[] { c with { Z1 = old.Z0 }, c with { Z0 = old.Z1 }, new Cover(c.X0, old.X0, z0, z1), new Cover(old.X1, c.X1, z0, z1) })
            {
                if (piece.X1 - piece.X0 > tiny && piece.Z1 - piece.Z0 > tiny)
                {
                    yield return piece;
                }
            }
        }
    }
}
