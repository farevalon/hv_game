#nullable enable

using System.Collections.Generic;
using Godot;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// Flames and smoke on the worker's burning clothes (T-378): a few cones like those of C11's fire
    /// (<see cref="Stations.FireEffect"/>), two draw calls in all, with one light without shadows. They follow the body and always
    /// point up; in first person they stand along the lower edge of the view. <see cref="BurnLook"/> says how large.
    /// </summary>
    public partial class BurnEffect : Node3D
    {
        /// <summary>The bones the flames stand on, one each.</summary>
        public static readonly IReadOnlyList<string> Bones = new[]
        {
            "Torso", "UpperArm.L", "UpperArm.R", "Abdomen", "UpperLeg.L", "UpperLeg.R", "LowerLeg.R",
        };

        private const float Radius = 0.085f, Height = 0.36f, FromBone = 0.15f;

        private MultiMesh _outer = null!, _inner = null!;
        private Node3D _flames = null!;
        private OmniLight3D _light = null!;
        private CpuParticles3D _smoke = null!;

        /// <summary>The flames, visible while the clothes burn.</summary>
        public Node3D Flames => _flames;

        /// <summary>Their light.</summary>
        public OmniLight3D Light => _light;

        public override void _Ready()
        {
            _flames = new Node3D { Name = "Flames", Visible = false };
            AddChild(_flames);
            _outer = Cones("Outer", 0xff6d00, 0.8f);
            _inner = Cones("Inner", 0xffd54f, 0.9f);
            _light = new OmniLight3D
            {
                Name = "Light",
                LightColor = Materials.Srgb(0xff7a1a),
                LightEnergy = 0,
                OmniRange = 3,
                Visible = false,
            };
            AddChild(_light);
            _smoke = Particles.Smoke("Smoke");
            AddChild(_smoke);
        }

        /// <summary>
        /// Shows the sequence <paramref name="elapsed"/> seconds after its start (below 0 = none) on the body at
        /// <paramref name="points"/>, or before <paramref name="eye"/> in first person; <paramref name="held"/> while a dialog holds the run.
        /// </summary>
        public void Show(double elapsed, bool reduced, IReadOnlyList<Vector3> points, Camera3D? eye, bool held)
        {
            var level = (float)BurnLook.Level(elapsed);
            _flames.Visible = _light.Visible = level > 0;
            _smoke.Emitting = elapsed > 0.2 && level > 0.05f && eye == null;
            _smoke.SpeedScale = held ? 0 : 1;
            if (level <= 0 || points.Count == 0)
            {
                return;
            }
            _light.LightEnergy = (float)BurnLook.LightEnergy * level;
            var middle = Vector3.Zero;
            foreach (var p in points)
            {
                middle += p / points.Count;
            }
            _light.GlobalPosition = middle + new Vector3(0, 0.5f, 0);
            _smoke.GlobalPosition = middle + new Vector3(0, 0.25f, 0);
            for (var i = 0; i < BurnLook.Flames; i++)
            {
                Transform3D at;
                var height = Height * level * (float)BurnLook.Sway(elapsed, i, reduced);
                var width = Radius * (0.4f + 0.6f * level);
                if (eye != null)
                {
                    var x = (i - (BurnLook.Flames - 1) / 2f) * 0.13f;
                    at = eye.GlobalTransform * new Transform3D(Basis.Identity, new Vector3(x, -0.43f, -0.5f - i % 2 * 0.06f));
                    height *= 0.55f;
                    width *= 0.7f;
                }
                else
                {
                    var angle = i * 2.4f; // spread around the body
                    var p = points[i % points.Count] + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * FromBone;
                    at = new Transform3D(Basis.Identity, p with { Y = Mathf.Max(p.Y - 0.05f, 0.02f) });
                }
                _outer.SetInstanceTransform(i, at * Cone(width, height));
                _inner.SetInstanceTransform(i, at * Cone(width * 0.55f, height * 0.6f));
            }
        }

        /// <summary>The unit cone standing on the origin.</summary>
        private static Transform3D Cone(float radius, float height) =>
            new(Basis.FromScale(new Vector3(radius, height, radius)), new Vector3(0, height / 2, 0));

        private MultiMesh Cones(string name, uint colour, float alpha)
        {
            var multi = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 1, Height = 1, RadialSegments = 8, Rings = 1, CapBottom = false },
                InstanceCount = BurnLook.Flames,
            };
            _flames.AddChild(new MultiMeshInstance3D
            {
                Name = name,
                Multimesh = multi,
                MaterialOverride = Stations.FireEffect.Additive(colour, alpha),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-100, -10, -100), new Vector3(200, 40, 200)), // they move with the body
            });
            return multi;
        }
    }
}
