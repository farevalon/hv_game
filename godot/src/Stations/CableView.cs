#nullable enable

using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// Adds the <see cref="CableRoutes"/> to the site (T-380): plain meshes in the site's own materials, so that
    /// <see cref="StaticMeshes"/> draws them together with the site. No colliders, no aim areas; only the steel casts shadows.
    /// </summary>
    public static class CableView
    {
        /// <summary>Adds a node "Cables" to <paramref name="site"/>.</summary>
        public static Node3D Add(Node3D site, CableRoutes routes)
        {
            var root = new Node3D { Name = "Cables" };
            site.AddChild(root);
            const double top = CableRoutes.CoverM;
            var covers = routes.Covers.Select(c => new CableRoutes.Piece("Cover", Look.Concrete, (c.X0 + c.X1) / 2, 0, (c.Z0 + c.Z1) / 2, c.X1 - c.X0, top, c.Z1 - c.Z0));
            foreach (var p in covers.Concat(routes.Joints).Concat(routes.Pieces))
            {
                var material = Materials.For(p.Look);
                var node = p.Round ? Shapes.Bar(p.Name, p.W, p.H, p.D, material) : Shapes.Box(p.Name, p.W, p.H, p.D, material);
                node.Position = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
                if (p.Look != Look.Steel) // the pipes and ducts join the steel feet of the site's insulators, which cast shadows
                {
                    Shapes.MeshOf(node).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                }
                HeatView.Mark(node, HeatTable.Of(p), HeatTable.CoatOf(p.Look));
                root.AddChild(node);
            }
            return root;
        }
    }
}
