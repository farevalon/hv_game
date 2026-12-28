#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Player;

namespace HvGame.World
{
    /// <summary>
    /// Soft dark spots on the ground below the parts of a person that touch it (T-384): the feet of a standing one, the
    /// body of a lying one. One draw call. A spot fades with the height of its bone (<see cref="ShadeSpots"/>).
    /// </summary>
    public partial class PeopleShade : MultiMeshInstance3D
    {
        private readonly WorkerRig _rig = null!;
        private readonly int[] _bones = System.Array.Empty<int>();

        /// <summary>For the engine.</summary>
        public PeopleShade() { }

        /// <summary>The spots of <paramref name="rig"/>; add them to a node that stays upright.</summary>
        public PeopleShade(WorkerRig rig)
        {
            Name = "Contact shade";
            _rig = rig;
            _bones = ShadeSpots.All.Select(s => rig.Bone(s.Bone)).ToArray();
            TopLevel = true;
            CastShadow = ShadowCastingSetting.Off;
            Multimesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new PlaneMesh { Size = Vector2.One },
                InstanceCount = _bones.Length,
            };
            CustomAabb = new Aabb(new Vector3(-30, -1, -30), new Vector3(60, 2, 60)); // the spots move without a new box
            var dark = new Gradient { Offsets = new[] { 0f, 0.45f, 1f }, Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0) } };
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoColor = Colors.Black,
                VertexColorUseAsAlbedo = true,
                AlbedoTexture = new GradientTexture2D
                {
                    Gradient = dark, Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
                    FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1, 0.5f),
                },
                DisableFog = true, // the ground below has it already
                RenderPriority = -2, // below the fence, flames and all else that is see-through
            };
        }

        /// <summary>Puts the spots below the bones where they are now.</summary>
        public void Follow()
        {
            if (!IsVisibleInTree())
            {
                return;
            }
            var toWorld = _rig.Skeleton.GlobalTransform;
            for (var i = 0; i < _bones.Length; i++)
            {
                var spot = ShadeSpots.All[i];
                if (_bones[i] < 0)
                {
                    continue;
                }
                var pose = toWorld * _rig.Skeleton.GetBoneGlobalPose(_bones[i]);
                var along = pose.Basis.Y;
                along = new Vector3(along.X, 0, along.Z);
                along = along.LengthSquared() > 1e-6f * pose.Basis.Y.LengthSquared() ? along.Normalized() : Vector3.Forward;
                var at = pose.Origin + along * spot.Ahead;
                Multimesh.SetInstanceTransform(i, new Transform3D(new Basis(new Vector3(-along.Z, 0, along.X) * spot.Width, Vector3.Up, -along * spot.Length),
                    new Vector3(at.X, ShadeSpots.LiftM + 0.0002f * i, at.Z)));
                Multimesh.SetInstanceColor(i, new Color(0, 0, 0, spot.Darkness(pose.Origin.Y)));
            }
        }
    }
}
