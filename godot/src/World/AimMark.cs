#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// The outline of the aimed object (T-369; main.js's <c>BoxHelper</c>): twelve bars on the box of its aim area or collider.
    /// Display only: no collider, never aimed at.
    /// </summary>
    public partial class AimMark : Node3D
    {
        private readonly List<MeshInstance3D> _bars = new();

        /// <summary>The hidden mark in <paramref name="material"/>.</summary>
        public static AimMark Create(Material material)
        {
            var mark = new AimMark { Name = "AimMark", TopLevel = true, Visible = false };
            var cube = new BoxMesh { Size = Vector3.One };
            for (var i = 0; i < 12; i++)
            {
                var bar = new MeshInstance3D
                {
                    Mesh = cube,
                    MaterialOverride = material,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                };
                mark._bars.Add(bar);
                mark.AddChild(bar);
            }
            return mark;
        }

        /// <summary>Outlines <paramref name="aimed"/>, or hides the mark for null. <paramref name="eye"/>: of a headset, for which near bars are thinner (<see cref="BoxEdges.Thickness"/>).</summary>
        public void Show(CollisionObject3D? aimed, Vector3? eye = null)
        {
            var node = aimed?.GetChildren().OfType<CollisionShape3D>().FirstOrDefault();
            Vector3? size = node?.Shape switch
            {
                BoxShape3D box => box.Size,
                SphereShape3D sphere => Vector3.One * 2 * sphere.Radius,
                _ => null,
            };
            Visible = size != null;
            if (size is not { } s)
            {
                return;
            }
            GlobalTransform = node!.GlobalTransform;
            var edges = BoxEdges.Of(s.X, s.Y, s.Z);
            var from = eye is { } e ? ToLocal(e) : default;
            for (var i = 0; i < _bars.Count; i++)
            {
                var (centre, bar) = edges[i];
                _bars[i].Position = new Vector3((float)centre.X, (float)centre.Y, (float)centre.Z);
                var scale = new Vector3((float)bar.X, (float)bar.Y, (float)bar.Z);
                if (eye != null)
                {
                    var less = (float)(BoxEdges.EdgeM - BoxEdges.Thickness(centre, bar, (from.X, from.Y, from.Z)));
                    scale -= Vector3.One * less; // thinner, and as much shorter: the corners stay closed
                }
                _bars[i].Scale = scale;
            }
        }
    }
}
