#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// Makes a built station cheap to draw (T-376): joins the parts that no effect changes (<see cref="StaticMeshes"/>)
    /// and puts the soft shade on the ground at its foot. Parts that the plan's effects name, ladders, the kiosk's
    /// screen and smoke, the fire and the casualty keep their own nodes; anything else that a new effect moves or
    /// recolours must be in the Godot group <see cref="StaticMeshes.Moving"/>.
    /// </summary>
    public static class StationMeshes
    {
        /// <summary>Joins the still parts of <paramref name="built"/> and returns how many; call it once, after the build. <paramref name="heat"/> gets their temperatures first.</summary>
        public static int Finish(BuiltStation built, HeatView? heat = null, int? station = null)
        {
            var plan = built.Plan;
            var changed = plan.Effects.Select(e => e.Node).ToHashSet();
            if (plan.EmergencySmoke != null)
            {
                changed.Add(plan.EmergencySmoke);
            }
            var keep = new HashSet<Node>(built.Ladders.Values);
            keep.UnionWith(built.Groups.Where(g => changed.Contains(g.Key)).Select(g => g.Value));
            keep.UnionWith(built.Parts.Where(p => changed.Contains(p.Key)).Select(p => p.Value));
            foreach (var screen in plan.Parts.Where(p => p.Kind == StationPartKind.Screen))
            {
                keep.Add(built.Parts[screen.Name]);
            }
            foreach (var d in EquipmentDetails.Shown ? StationDetails.For(plan) : new List<EquipmentDetails.Box>())
            {
                var detail = Shapes.Detail(d);
                HeatView.Mark(detail, HeatTable.Of(plan, d), HeatTable.CoatOf(d.Look));
                built.Root.AddChild(detail);
            }
            var frames = built.Ladders.Values.Select(l => l.GetChild(0)).ToHashSet(); // they lean on their own
            heat?.Bake(built.Root, node => keep.Contains(node) || frames.Contains(node), station);
            var joined = StaticMeshes.Merge(built.Root, node => keep.Contains(node) || node is FireEffect or CasualtyEffect);
            foreach (var ladder in built.Ladders.Values)
            {
                joined += StaticMeshes.Merge(ladder.GetChild<Node3D>(0)); // it moves as one
            }
            StaticMeshes.UseMetres(built.Root);
            built.Root.AddChild(Shapes.Contact(Feet(plan)));
            return joined;
        }

        /// <summary>The station's bodies that stand on the ground or on its slab, in its own coordinates.</summary>
        public static IEnumerable<ContactShade.Foot> Feet(StationPlan plan)
        {
            var slabs = plan.Parts.Where(p => p.Kind == StationPartKind.Detail && p.Group == null && p.Y + p.H < 0.2).ToList();
            foreach (var p in plan.Parts)
            {
                if (p.Kind != StationPartKind.Solid || p.Group != null || p.Rotation != (0, 0, 0) || p.Y > 0.1)
                {
                    continue;
                }
                var under = slabs.Where(s => Math.Abs(s.X - p.X) + p.W / 2 <= s.W / 2 + 1e-6 && Math.Abs(s.Z - p.Z) + p.D / 2 <= s.D / 2 + 1e-6)
                    .Select(s => s.Y + s.H).DefaultIfEmpty(0).Max();
                yield return new ContactShade.Foot(p.X, p.Z, p.W / 2, p.D / 2, under);
            }
        }
    }
}
