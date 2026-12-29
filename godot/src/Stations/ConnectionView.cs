#nullable enable

using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// Adds the <see cref="Connections"/> to a built station (T-386): meshes in the station's materials, joined with its still
    /// parts; only what a step changes keeps its own node. No colliders, no aim areas.
    /// </summary>
    public static class ConnectionView
    {
        /// <summary>Adds the pieces to <paramref name="built"/>.</summary>
        public static void Add(BuiltStation built)
        {
            foreach (var link in Connections.For(built.Plan))
            {
                var node = Make(link);
                if (link.Look == Connections.Cable)
                {
                    foreach (var mesh in node.GetChildren().OfType<MeshInstance3D>())
                    {
                        mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; // as the small parts of the housings
                    }
                }
                HeatView.Mark(node, HeatTable.Of(link), HeatTable.CoatOf(link.Look));
                built.Root.AddChild(node);
                if (link.Changes)
                {
                    node.AddToGroup(StaticMeshes.Moving);
                    node.Visible = link.After == null;
                    built.Links.Add((link, node));
                }
            }
        }

        private static Node3D Make(Connections.Link link)
        {
            static Vector3 Of(System.Numerics.Vector3 p) => new(p.X, p.Y, p.Z);
            var (from, to) = (Of(link.From), Of(link.To));
            var (size, material) = (to - from, Materials.For(link.Look));
            if (link.Shape == Connections.LinkShape.Box)
            {
                var box = Shapes.Box(link.Name, size.X, size.Y, size.Z, material);
                box.Position = new Vector3((from.X + to.X) / 2, from.Y, (from.Z + to.Z) / 2);
                return box;
            }
            var node = link.Shape == Connections.LinkShape.Rod
                ? Shapes.Cylinder(link.Name, link.Width, size.Length(), material, DrawnParts.LinkSides)
                : Shapes.Insulator(link.Name, link.Width / 2, size.Length(), material);
            node.Position = from;
            var direction = size.Normalized();
            node.Quaternion = direction.Dot(Vector3.Up) < -0.9999f ? new Quaternion(Vector3.Right, Mathf.Pi) : new Quaternion(Vector3.Up, direction);
            return node;
        }
    }
}
