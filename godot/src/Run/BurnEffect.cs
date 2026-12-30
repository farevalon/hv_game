#nullable enable

using System.Collections.Generic;
using Godot;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// Flames and smoke on the worker's burning clothes (T-378): soft flames like those of C11's fire
    /// (<see cref="FlameLook"/>), one draw call, with one light without shadows. Each stands on the side of the body that
    /// faces the camera, so that it burns on the clothes and never beside them; in first person they
    /// stand along the lower edge of the view, in a headset around the body. <see cref="BurnLook"/> says how large.
    /// </summary>
    public partial class BurnEffect : Node3D
    {
        /// <summary>
        /// Where the flames stand: a share of the way from one bone to another. No bones of the lower arms: the hands go to
        /// the face (<see cref="Player.WorkerArms"/>) and their flames would float where the arms were.
        /// </summary>
        public static readonly IReadOnlyList<(string From, string To, float Share)> Places = new[]
        {
            ("Abdomen", "Torso", 0.5f), ("UpperArm.L", "UpperLeg.L", 0.35f), ("UpperArm.R", "UpperLeg.R", 0.35f),
            ("UpperLeg.L", "UpperLeg.R", 0.5f), ("UpperLeg.L", "LowerLeg.L", 0.35f), ("UpperLeg.R", "LowerLeg.R", 0.35f),
            ("LowerLeg.L", "UpperLeg.L", 0.05f), ("LowerLeg.R", "UpperLeg.R", 0.05f),
        };

        private const float Width = 0.26f, Height = 0.4f, FromBone = 0.13f;

        private readonly Vector3[] _points = new Vector3[Places.Count];
        private MultiMesh _cards = null!;
        private ShaderMaterial _flame = null!;
        private Node3D _flames = null!;
        private OmniLight3D _light = null!;
        private CpuParticles3D _smoke = null!;

        /// <summary>The flames, visible while the clothes burn.</summary>
        public Node3D Flames => _flames;

        /// <summary>Where they stand (last frame).</summary>
        public IReadOnlyList<Vector3> Points => _points;

        /// <summary>Their light.</summary>
        public OmniLight3D Light => _light;

        public override void _Ready()
        {
            _flame = World.Flames.Material(byPlace: false);
            _cards = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = World.Flames.Card(),
                InstanceCount = Places.Count,
            };
            _flames = new MultiMeshInstance3D
            {
                Name = "Flames",
                Visible = false,
                Multimesh = _cards,
                MaterialOverride = _flame,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-100, -10, -100), new Vector3(200, 40, 200)), // they move with the body
            };
            AddChild(_flames);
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
        /// Shows the sequence <paramref name="elapsed"/> seconds after its start (below 0 = none) on
        /// <paramref name="worker"/>, seen by <paramref name="camera"/>; <paramref name="held"/> while a dialog holds the run; <paramref name="headset"/>: the view is a
        /// person's own head.
        /// </summary>
        public void Show(double elapsed, bool reduced, Player.WorkerModel worker, Camera3D camera, bool firstPerson, bool held, bool headset = false)
        {
            var level = (float)BurnLook.Level(elapsed);
            _flames.Visible = _light.Visible = level > 0;
            _smoke.Emitting = elapsed > 0.2 && level > 0.05f && !firstPerson;
            _smoke.SpeedScale = held ? 0 : 1;
            if (level <= 0)
            {
                return;
            }
            var middle = Vector3.Zero;
            for (var i = 0; i < _points.Length; i++)
            {
                var (from, to, share) = Places[i];
                _points[i] = worker.BoneAt(from, 0.3f + 0.12f * i).Lerp(worker.BoneAt(to, 0.3f + 0.12f * i), share);
                middle += _points[i] / _points.Length;
            }
            World.Flames.SetClock(_flame, reduced ? 0 : elapsed);
            _light.LightEnergy = (float)BurnLook.LightEnergy * level;
            _light.GlobalPosition = middle + new Vector3(0, 0.5f, 0);
            _smoke.GlobalPosition = middle + new Vector3(0, 0.25f, 0);
            for (var i = 0; i < _points.Length; i++)
            {
                var height = Height * level * (float)FlameLook.Sway(elapsed, i, reduced);
                var width = Width * (0.4f + 0.6f * level);
                Vector3 foot;
                if (headset)
                {
                    var (x, y, z) = BurnLook.AroundTheEyes(i, _points.Length);
                    foot = camera.GlobalPosition + new Vector3((float)x, (float)y, (float)z);
                    height *= 0.6f;
                }
                else if (firstPerson)
                {
                    var x = (i - (_points.Length - 1) / 2f) * 0.15f;
                    foot = camera.GlobalTransform * new Vector3(x, -0.46f, -0.5f - i % 2 * 0.06f);
                    height *= 0.6f;
                }
                else
                {
                    foot = _points[i] + (camera.GlobalPosition - _points[i]).Normalized() * FromBone;
                    foot.Y = Mathf.Max(foot.Y - 0.08f, 0.01f);
                }
                _cards.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new Vector3(width, height, width)), foot));
            }
        }
    }
}
