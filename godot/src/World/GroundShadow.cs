#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// The sun's shadows on the ground as one picture, drawn once (T-376): everything that casts a shadow is flattened along
    /// the sun's rays into a view from above, and a transparent sheet just above the walkway shows it. It replaces the sun's
    /// live shadows, for which the Compatibility renderer draws everything twice. It does not follow what moves (only a
    /// soft rim goes with the player) and puts no shadow on walls. Used in the headset (<c>XrHeadset.GroundShadow</c>), while
    /// <see cref="GraphicsQuality.GroundShadowOnMedium"/> is on, and by the benchmark.
    /// </summary>
    public partial class GroundShadow : Node3D
    {
        /// <summary>Side of the square around the section's centre, metres, and of the picture, pixels.</summary>
        public const int SideM = 26, SizePx = 2048;

        /// <summary>Above the walkway's legs and the route line, metres.</summary>
        private const float LiftM = 0.014f;

        /// <summary>
        /// Darkness of a shadow: the shaded gravel and walkway of <c>SceneLightTests</c> have about 45 % of the sunlit brightness.
        /// </summary>
        private const float Darkness = 0.55f;

        /// <summary>The share of the shadows' darkness shown, 0 to 1: less under the clouds of a storm (T-449).</summary>
        public double Strength
        {
            set => _sheet.AlbedoColor = _sheet.AlbedoColor with { A = Darkness * (float)value };
        }

        private StandardMaterial3D _sheet = null!;
        private Node3D _player = null!;
        private MeshInstance3D _rim = null!;

        /// <summary>The shadows of what is visible below <paramref name="world"/> now, which must be in the tree, except <paramref name="player"/>'s.
        /// <paramref name="rim"/>: a soft rim at the player's feet; none in the headset, where no body stands on them.</summary>
        public static GroundShadow Of(Node3D world, Node3D player, bool rim = true)
        {
            var shadow = new GroundShadow { Name = "Ground shadow", _player = player };
            var picture = new SubViewport
            {
                Name = "Picture",
                Size = new Vector2I(SizePx, SizePx),
                OwnWorld3D = true,
                TransparentBg = true,
                Msaa3D = Viewport.Msaa.Msaa4X,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Once,
            };
            picture.AddChild(new Camera3D
            {
                Projection = Camera3D.ProjectionType.Orthogonal,
                Size = SideM,
                Position = new Vector3(0, 5, 0),
                Rotation = new Vector3(-Mathf.Pi / 2, 0, 0), // down, with -z at the top as on the sheet
                Near = 0.1f,
                Far = 10,
            });
            var (x, z) = SceneLight.ShadowShift;
            var flat = new Node3D
            {
                Transform = new Transform3D(new Basis(Vector3.Right, new Vector3((float)x, 0.001f, (float)z), Vector3.Back), Vector3.Zero),
            };
            picture.AddChild(flat);
            var black = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Colors.Black,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            foreach (var mesh in Casting(world).Where(m => !player.IsAncestorOf(m)))
            {
                flat.AddChild(new MeshInstance3D { Mesh = mesh.Mesh, MaterialOverride = black, Transform = world.GlobalTransform.AffineInverse() * mesh.GlobalTransform });
            }
            shadow.AddChild(picture);
            shadow.AddChild(new MeshInstance3D
            {
                Name = "Sheet",
                Mesh = new PlaneMesh { Size = new Vector2(SideM, SideM) },
                Position = new Vector3(0, LiftM, 0),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = shadow._sheet = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoColor = new Color(0, 0, 0, Darkness),
                    AlbedoTexture = picture.GetTexture(),
                    DisableFog = true, // the ground below has it already
                    RenderPriority = -3, // below the rims, the fence and all else that is see-through
                },
            });
            shadow._rim = Shapes.Contact(new[] { new ContactShade.Foot(0, 0, 0.16, 0.12, LiftM) });
            shadow._rim.Visible = rim;
            shadow.AddChild(shadow._rim);
            return shadow;
        }

        public override void _Process(double delta)
        {
            var at = _player.GlobalPosition;
            _rim.Position = new Vector3(at.X, 0, at.Z);
        }

        private static IEnumerable<MeshInstance3D> Casting(Node node) => node.GetChildren().SelectMany(Casting)
            .Concat(node is MeshInstance3D { Mesh: not null } mesh && mesh.IsVisibleInTree()
                && mesh.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off ? new[] { mesh } : System.Array.Empty<MeshInstance3D>());
    }
}
