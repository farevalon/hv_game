#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Player;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// The C10 casualty in the scene (stations.js:340 <c>victim</c>): v1's rigged worker posed by
    /// <see cref="CasualtyRig"/> (without the copy of web/assets the box figure) as <see cref="CasualtyMotion"/> says, with the sparks at the fist while the current flows. Visual only: the hit
    /// box and the zone box are the station's parts.
    /// </summary>
    public partial class CasualtyEffect : Node3D
    {
        // v1 draws the sparks outside its tone mapping (stations.js: toneMapped: false).
        private static readonly Color Warm = Materials.Displayed(0xfff3a0), Hot = Materials.Displayed(0xff8a1a);
        private const float SparkRadius = 0.0125f; // stations.js: point size 0.025 m
        private readonly List<(CasualtyJoint Joint, Node3D Pivot)> _joints = new();
        private readonly List<(MeshInstance3D Mesh, StandardMaterial3D Material)> _sparks = new();
        private readonly Node3D _figure = new() { Name = "Figure" };
        private CasualtyRig? _pose;
        private PeopleShade? _shade;
        private (CasualtyState State, float Share) _posed;
        private MeshInstance3D _flash = null!;
        private int _shadeFrames = 3;
        private double _time;

        /// <summary>The casualty's motion (state, pose, tremor, sparks).</summary>
        public CasualtyMotion Motion { get; } = new(new Random());

        /// <summary>"Reduce flashing": steady, faint sparks without a flash.</summary>
        public Func<bool> Reduced { get; set; } = () => false;

        /// <summary>The rigged worker, or null (box figure).</summary>
        public WorkerRig? Rig { get; private set; }

        /// <summary>The node whose frame the figure's poses are in.</summary>
        public Node3D Figure => _figure;

        public override void _Ready()
        {
            AddChild(_figure);
            if (!Worker())
            {
                Boxes();
            }
            Sparks();
            Show(0);
        }

        private bool Worker()
        {
            if (WorkerRig.Load() is not { } rig)
            {
                return false;
            }
            rig.Root.RotationDegrees = new Vector3(0, 180, 0); // the model faces +z, the figure -z
            _figure.AddChild(rig.Root);
            try
            {
                _pose = new CasualtyRig(rig.BindBones(_figure));
            }
            catch (ArgumentException error)
            {
                GD.PrintErr($"[Casualty] {error.Message}");
                rig.Root.QueueFree();
                return false;
            }
            rig.Paint(CasualtyRig.Paint);
            rig.CloseEyes();
            _shade = new PeopleShade(rig);
            AddChild(_shade);
            rig.Pose(_pose, _figure);
            _posed = (CasualtyState.Stuck, 1);
            Rig = rig;
            return true;
        }

        private void Boxes()
        {
            foreach (var joint in Enum.GetValues<CasualtyJoint>())
            {
                var pivot = new Node3D { Name = joint.ToString() };
                _figure.AddChild(pivot);
                _joints.Add((joint, pivot));
                foreach (var box in CasualtyFigure.Boxes)
                {
                    if (box.Joint == joint)
                    {
                        pivot.AddChild(new MeshInstance3D
                        {
                            Mesh = new BoxMesh { Size = new Vector3(box.W, box.D, box.Length) },
                            MaterialOverride = Materials.For(box.Look),
                            Position = new Vector3(0, 0, box.From + box.Length / 2),
                        });
                    }
                }
                if (joint == CasualtyJoint.Head)
                {
                    pivot.AddChild(new MeshInstance3D
                    {
                        Name = "Face",
                        Mesh = new SphereMesh { Radius = CasualtyFigure.FaceR, Height = 2 * CasualtyFigure.FaceR, RadialSegments = 14, Rings = 10 },
                        MaterialOverride = Materials.For(PoolLooks.Skin),
                        Position = new Vector3(0, 0, CasualtyFigure.FaceAt),
                    });
                    pivot.AddChild(new MeshInstance3D
                    {
                        Name = "Hard hat",
                        Mesh = new SphereMesh { Radius = CasualtyFigure.HatR, Height = CasualtyFigure.HatR, IsHemisphere = true, RadialSegments = 14, Rings = 8 },
                        MaterialOverride = Materials.For(PoolLooks.HardHat),
                        Position = new Vector3(0, 0, CasualtyFigure.HatAt),
                        Rotation = new Vector3(Mathf.Pi / 2, 0, 0), // the dome along +z
                    });
                }
            }
        }

        private void Sparks()
        {
            var contact = CasualtyFigure.Contact;
            var origin = new Node3D
            {
                Name = "Sparks",
                Position = new Vector3(contact.X, contact.Y, contact.Z + CasualtyFigure.StandZ),
            };
            AddChild(origin);
            var ball = new SphereMesh { Radius = SparkRadius, Height = 2 * SparkRadius, RadialSegments = 6, Rings = 3 };
            for (var i = 0; i < SparkBursts.Max; i++)
            {
                var material = Glow(0xfff3a0);
                var spark = new MeshInstance3D { Mesh = ball, MaterialOverride = material, Visible = false };
                origin.AddChild(spark);
                _sparks.Add((spark, material));
            }
            _flash = new MeshInstance3D
            {
                Name = "Flash",
                Mesh = new SphereMesh { Radius = 0.035f, Height = 0.07f, RadialSegments = 10, Rings = 5 },
                MaterialOverride = Glow(0xfff1b0),
                Visible = false,
            };
            origin.AddChild(_flash);
        }

        public override void _Process(double delta) => Show(delta);

        /// <summary>Advances the motion by <paramref name="delta"/> seconds and shows it.</summary>
        public void Show(double delta)
        {
            _time += delta;
            Motion.Update(delta, _time, Reduced());
            var figure = Motion.Figure;
            _figure.Position = new Vector3((float)Motion.ShakeX, _pose == null ? figure.Lift : 0, CasualtyFigure.StandZ);
            _figure.Rotation = new Vector3(0, 0, (float)Motion.ShakeRoll);
            if (_pose != null && _posed != (Motion.State, Motion.Share)) // a still casualty costs nothing
            {
                _posed = (Motion.State, Motion.Share);
                _pose.Show(Motion.State, Motion.Share);
                Rig!.Pose(_pose, _figure);
                _shadeFrames = 3; // the skeleton shows the pose a frame later
            }
            if (_shadeFrames > 0 && IsInsideTree())
            {
                _shadeFrames--;
                _shade?.Follow();
            }
            Rig?.FollowQuality();
            foreach (var (joint, pivot) in _joints)
            {
                var at = figure.At(joint);
                var turn = figure.Turn(joint);
                pivot.Position = new Vector3(at.X, at.Y, at.Z);
                pivot.Quaternion = new Quaternion(turn.X, turn.Y, turn.Z, turn.W).Normalized();
            }
            var sparks = Motion.Sparks;
            _flash.Visible = sparks.Flash;
            for (var i = 0; i < _sparks.Count; i++)
            {
                var (mesh, material) = _sparks[i];
                mesh.Visible = sparks.Visible && i < sparks.Count;
                if (mesh.Visible)
                {
                    var p = sparks.Positions[i];
                    mesh.Position = new Vector3(p.X, p.Y, p.Z);
                    var colour = Warm.Lerp(Hot, sparks.Warmth[i]);
                    material.AlbedoColor = colour with { A = (float)sparks.Opacity };
                }
            }
        }

        private static StandardMaterial3D Glow(uint colour) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = Materials.Displayed(colour),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };
    }
}
