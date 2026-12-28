#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// The covers of the cable trench in a run: the rule of docs/scene-data.md, Trench covers, the same as
    /// <c>trench_covers</c> in tests/scene_shapes.py. Display only, in the pool's axes.
    /// </summary>
    public sealed class TrenchCovers
    {
        /// <summary>About the length of one cover between two joints, metres (version 3's <c>CableRoutes</c>).</summary>
        public const double CoverLengthM = 0.75;

        private const double Tiny = 1e-3;

        private readonly SceneFile _scene;
        private readonly SceneTrench _trench;
        private readonly List<GroundStrip> _covers = new List<GroundStrip>();

        private TrenchCovers(SceneFile scene)
        {
            _scene = scene;
            _trench = scene.Cables.Trench;
        }

        /// <summary>
        /// The covers of a run in the order they are laid.
        /// </summary>
        /// <param name="scene">The scene.</param>
        /// <param name="cases">The cases in route order, without the emergency.</param>
        /// <param name="emergency">The emergency, or null.</param>
        public static List<GroundStrip> For(SceneFile scene, IReadOnlyList<string> cases, string? emergency)
        {
            var covers = new TrenchCovers(scene);
            covers.Lay(cases, emergency);
            return covers._covers;
        }

        /// <summary>The joints across the covers: middle x, middle z, width and depth.</summary>
        public static List<(double X, double Z, double W, double D)> Joints(IEnumerable<GroundStrip> covers)
        {
            var joints = new List<(double, double, double, double)>();
            foreach (var c in covers)
            {
                double w = c.X1 - c.X0, d = c.Z1 - c.Z0;
                var alongX = w > d;
                var n = (int)Math.Round((alongX ? w : d) / CoverLengthM);
                for (var i = 1; i < n; i++)
                {
                    joints.Add(alongX
                        ? (c.X0 + w * i / n, (c.Z0 + c.Z1) / 2, 0.01, d)
                        : ((c.X0 + c.X1) / 2, c.Z0 + d * i / n, w, 0.01));
                }
            }
            return joints;
        }

        private void Lay(IReadOnlyList<string> cases, string? emergency)
        {
            var t = _trench;
            var half = t.BranchW / 2;
            var placed = cases.Take(_scene.Layout.Slots.Count).Select((id, i) => (Id: id, Slot: _scene.Layout.Slots[i],
                Behind: World(_scene.Layout.Slots[i], 0, CablesOf(id).BackZ))).ToList();
            double z0 = t.TrunkZ - t.TrunkW / 2, z1 = t.TrunkZ + t.TrunkW / 2;
            Strip(t.SlabX, t.EndX, z0, z1);
            var west = placed.Where(p => Side(p.Slot) < 0).Select(p => -p.Behind.X).DefaultIfEmpty(-t.SouthX).Max();
            Strip(-west - half, -t.SlabX, z0, z1);
            foreach (var s in new[] { -1, 1 })
            {
                Branch((s * t.SouthX, t.TrunkZ), (s * t.SouthX, t.MastZ));
                Branch((s * t.SouthX, t.MastZ), (s * t.MastX, t.MastZ));
            }
            foreach (var p in placed)
            {
                var start = (p.Behind.X, t.TrunkZ);
                if (Side(p.Slot) == 0)
                {
                    start = (t.SouthX, p.Behind.Z);
                    Branch((t.SouthX, t.TrunkZ), start);
                }
                Connect(p.Id, p.Slot, start);
            }
            if (emergency == null)
            {
                return;
            }
            var kiosk = _scene.Layout.EmergencySlot;
            var x = placed.Where(p => Side(p.Slot) > 0).OrderBy(p => Math.Abs(p.Slot.At.Z - kiosk.At.Z)).ThenBy(p => p.Behind.X)
                .Select(p => p.Behind.X).DefaultIfEmpty(_scene.Layout.AreaM / 2 - 1).First();
            var z = World(kiosk, CablesOf(emergency).Entries[0].X, 0).Z;
            var end = (World(kiosk, 0, CablesOf(emergency).BackZ).X, z);
            Branch((x, t.TrunkZ), (x, z));
            Branch((x, z), end);
            Connect(emergency, kiosk, end);
        }

        private StationCables CablesOf(string id) => _scene.Stations[_scene.Cases[id].Station].Cables;

        private int Side(SceneSlot slot) => Math.Abs(slot.At.X) < _trench.SouthX ? 0 : Math.Sign(slot.At.X);

        private static (double X, double Z) World(SceneSlot slot, double x, double z)
        {
            var p = slot.Pose.Point(new Point3(x, 0, z));
            return (p.X, p.Z);
        }

        private void Connect(string id, SceneSlot slot, (double X, double Z) start)
        {
            var cables = CablesOf(id);
            foreach (var entry in cables.Entries)
            {
                var corner = World(slot, entry.X, cables.BackZ);
                Branch(start, corner);
                Branch(corner, World(slot, entry.X, entry.BackZ - _trench.BranchW / 2));
            }
        }

        private void Branch((double X, double Z) a, (double X, double Z) b)
        {
            var half = _trench.BranchW / 2;
            Strip(Math.Min(a.X, b.X) - half, Math.Max(a.X, b.X) + half, Math.Min(a.Z, b.Z) - half, Math.Max(a.Z, b.Z) + half);
        }

        // A new strip leaves out what already has a cover.
        private void Strip(double x0, double x1, double z0, double z1)
        {
            var left = new List<GroundStrip> { new GroundStrip(x0, x1, z0, z1) };
            foreach (var old in _covers)
            {
                left = left.SelectMany(c => Without(c, old)).ToList();
            }
            _covers.AddRange(left);
        }

        private static IEnumerable<GroundStrip> Without(GroundStrip c, GroundStrip old)
        {
            if (c.X1 <= old.X0 + Tiny || c.X0 >= old.X1 - Tiny || c.Z1 <= old.Z0 + Tiny || c.Z0 >= old.Z1 - Tiny)
            {
                return new[] { c };
            }
            double z0 = Math.Max(c.Z0, old.Z0), z1 = Math.Min(c.Z1, old.Z1);
            return new[]
            {
                new GroundStrip(c.X0, c.X1, c.Z0, old.Z0), new GroundStrip(c.X0, c.X1, old.Z1, c.Z1),
                new GroundStrip(c.X0, old.X0, z0, z1), new GroundStrip(old.X1, c.X1, z0, z1),
            }.Where(p => p.X1 - p.X0 > Tiny && p.Z1 - p.Z0 > Tiny);
        }
    }
}
