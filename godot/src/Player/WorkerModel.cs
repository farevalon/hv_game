#nullable enable

using System.Linq;
using Godot;
using HvGame.Run;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>
    /// The worker of v1 (<see cref="WorkerRig"/>) as the player's body: turned to face −z like the rig, its idle / walk /
    /// run clips blended by speed with <see cref="WorkerBlend"/> in an <see cref="AnimationTree"/>, a short animation
    /// (<see cref="WorkerMoves"/>) over them, dressed for the equipped items with the face shield on the head and the
    /// tool in the right hand (<see cref="WorkerLook"/>). Without the copy of web/assets a capsule stands in.
    /// </summary>
    public partial class WorkerModel : Node3D
    {
        private readonly WorkerBlend _blend = new();
        private readonly Node3D _body = new() { Name = "Body" }; // visual offsets only; the rig is the player's position
        private WorkerRig? _rig;
        private AnimationTree? _tree;
        private AnimationNodeAnimation? _shot;
        private WorkerTurns? _turns;
        private WorkerArms? _arms;
        private readonly System.Collections.Generic.Dictionary<string, int> _boneIndex = new();
        private WorkerLook? _look;
        private Node3D? _hand;
        private Node3D? _tool;
        private MeshInstance3D? _visor;
        private double _shotLength;
        private double _collapseLength;
        private bool _glows;
        private string? _shotClip;

        /// <summary>True if the glb loaded (false: the capsule stand-in).</summary>
        public bool Loaded => _rig != null;

        /// <summary>The rigged model, or null (stand-in).</summary>
        public WorkerRig? Rig => _rig;

        /// <summary>The short animation running.</summary>
        public WorkerMoves Moves { get; } = new();

        /// <summary>The body in the electrocution sequence, or null outside it.</summary>
        public ElectrocutionBody? Struck { get; set; }

        /// <summary>The body with its visual offsets (thrown back by an electrocution).</summary>
        public Node3D Body => _body;

        /// <summary>The tool shown in the hand, or null.</summary>
        public Node3D? Tool => _tool;

        /// <summary>The face shield, or null (stand-in).</summary>
        public MeshInstance3D? Visor => _visor;

        public override void _Ready()
        {
            AddChild(_body);
            _rig = WorkerRig.Load();
            if (_rig == null)
            {
                _body.AddChild(new MeshInstance3D
                {
                    Name = "Stand-in",
                    Mesh = new CapsuleMesh { Radius = 0.25f, Height = (float)WorkerBlend.HeightM },
                    MaterialOverride = Materials.For(Look.Workwear),
                    Position = new Vector3(0, (float)WorkerBlend.HeightM / 2, 0),
                });
                return;
            }
            var model = _rig.Root;
            model.RotationDegrees = new Vector3(0, 180, 0); // the model faces +z, the rig looks along -z
            _body.AddChild(model);
            Animations(_rig);
            Holders(_rig);
            if (_look is { } look)
            {
                _look = null;
                Dress(look);
            }
        }

        /// <summary>Where <paramref name="bone"/> is now in the world (the stand-in: <paramref name="height"/> up its middle).</summary>
        public Vector3 BoneAt(string bone, float height)
        {
            if (!_boneIndex.TryGetValue(bone, out var index))
            {
                _boneIndex[bone] = index = _rig?.Bone(bone) ?? -1;
            }
            return _rig != null && index >= 0
                ? _rig.Skeleton.GlobalTransform * _rig.Skeleton.GetBoneGlobalPose(index).Origin
                : _body.ToGlobal(new Vector3(0, height, 0));
        }

        /// <summary>Dresses the worker (player.js <c>setEquipment</c>).</summary>
        public void Dress(WorkerLook look)
        {
            if (look == _look)
            {
                return;
            }
            var tool = _look?.Tool;
            _look = look;
            if (_rig == null)
            {
                return; // the stand-in, or not in the tree yet
            }
            _rig.Paint(look.Paint);
            if (_visor != null)
            {
                _visor.Visible = look.Visor;
            }
            if (_hand != null && (look.Tool != tool || (_tool == null && look.Tool != null)))
            {
                _tool?.QueueFree();
                _tool = look.Tool is { } id ? ToolNodes.Build(id, HandTools.Of(id), true) : null;
                if (_tool != null)
                {
                    _hand.AddChild(_tool);
                }
            }
        }

        // The tree's parameters: made once, not from a string in every physics frame. The .NET runtime frees them at its end.
        private static readonly StringName MoveBlend = "parameters/move/blend_amount";
        private static readonly StringName GaitBlend = "parameters/gait/blend_amount";
        private static readonly StringName WalkScale = "parameters/walk_speed/scale";
        private static readonly StringName RunScale = "parameters/run_speed/scale";
        private static readonly StringName OverBlend = "parameters/over/blend_amount";
        private static readonly StringName ShotSeek = "parameters/shot_at/seek_request";
        private static readonly StringName CollapseBlend = "parameters/collapse/blend_amount";
        private static readonly StringName CollapseSeek = "parameters/collapse_at/seek_request";

        /// <summary>One frame at <paramref name="speed"/> m/s (player.js <c>updateModel</c>); <paramref name="moveDt"/> is 0 while a dialog holds the run.</summary>
        public void Animate(double speed, double dt, double moveDt)
        {
            _blend.Update(speed, dt);
            Moves.Tick(moveDt);
            var struck = Struck;
            _body.Basis = new Basis(Vector3.Up, (float)(struck?.Yaw ?? 0)) * new Basis(Vector3.Back, (float)(struck?.Roll ?? 0));
            var axis = new Vector3(0, (float)BurnLook.AxisM, 0); // the lying body rolls around it
            _body.Position = struck is { } s
                ? new Vector3((float)s.Offset.X, (float)s.Offset.Y, (float)s.Offset.Z) + axis - _body.Basis * axis
                : new Vector3(0, 0, (float)Moves.Back);
            _rig?.Soot(struck?.Soot ?? 0);
            if (_arms != null)
            {
                _arms.Fold = struck?.Fold ?? 0;
                _arms.Active = _arms.Fold > 0;
            }
            var glow = struck?.Glow ?? 0;
            if (_rig != null && (glow > 0 || _glows))
            {
                _glows = glow > 0;
                _rig.Glow(Colors.Black.Lerp(Materials.Srgb(0x9fd0ff), (float)(glow * ElectrocutionLook.BodyGlow))); // player.js: the convulsing body
            }
            if (_turns != null)
            {
                _turns.Active = Moves.TorsoYaw != 0 || Moves.HeadYaw != 0 || Moves.HeadPitch != 0;
            }
            if (_tree == null)
            {
                return;
            }
            _tree.Set(MoveBlend, _blend.Moving);
            _tree.Set(GaitBlend, _blend.Running);
            _tree.Set(WalkScale, WorkerBlend.WalkTimeScale(speed));
            _tree.Set(RunScale, WorkerBlend.RunTimeScale(speed));
            Shot(struck != null ? WorkerMoves.ClipOf(WorkerMove.Recoil) : Moves.Clip);
            _tree.Set(OverBlend, struck != null ? 1 : _shotClip != null ? Moves.Weight : 0);
            _tree.Set(ShotSeek, struck is { } b && _shotLength > 0
                ? b.ShockSeconds % _shotLength
                : Moves.Progress * _shotLength);
            _tree.Set(CollapseBlend, struck?.Collapse ?? 0);
            _tree.Set(CollapseSeek, System.Math.Min(struck?.CollapseSeconds ?? 0, _collapseLength));
        }

        /// <summary>Puts <paramref name="clip"/> into the tree's slot for short animations.</summary>
        private void Shot(string? clip)
        {
            if (clip == _shotClip || _shot == null || _rig?.Player == null)
            {
                return;
            }
            _shotClip = clip;
            if (clip != null && _rig.Clip(clip) is { } name)
            {
                _shot.Animation = name;
                _shotLength = _rig.Player.GetAnimation(name).Length;
            }
        }

        private void Animations(WorkerRig rig)
        {
            var player = rig.Player;
            var idle = rig.Clip(WorkerBlend.IdleClip);
            var walk = rig.Clip(WorkerBlend.WalkClip);
            var run = rig.Clip(WorkerBlend.RunClip);
            if (player == null || idle == null || walk == null || run == null)
            {
                GD.PrintErr($"[Worker] clips missing: idle={idle} walk={walk} run={run}");
                return;
            }
            foreach (var name in new[] { idle, walk, run })
            {
                player.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
            }
            // The idle pose, for the holders of the visor and the tool.
            player.Play(idle);
            player.Advance(0);
            player.Stop(true);
            // idle <-> (walk <-> run): weights 1 - moving, moving (1 - running), moving running = WorkerBlend's.
            var tree = new AnimationNodeBlendTree();
            _shot = new AnimationNodeAnimation { Animation = idle };
            tree.AddNode("idle", new AnimationNodeAnimation { Animation = idle });
            tree.AddNode("walk", new AnimationNodeAnimation { Animation = walk });
            tree.AddNode("run", new AnimationNodeAnimation { Animation = run });
            tree.AddNode("walk_speed", new AnimationNodeTimeScale());
            tree.AddNode("run_speed", new AnimationNodeTimeScale());
            tree.AddNode("gait", new AnimationNodeBlend2());
            tree.AddNode("move", new AnimationNodeBlend2());
            tree.AddNode("shot", _shot); // over them one short animation, at a time set each frame
            tree.AddNode("shot_at", new AnimationNodeTimeSeek());
            tree.AddNode("over", new AnimationNodeBlend2());
            var collapse = rig.Clip("Death") ?? idle; // the electrocuted worker falls on the back
            _collapseLength = player.GetAnimation(collapse).Length;
            tree.AddNode("fall", new AnimationNodeAnimation { Animation = collapse });
            tree.AddNode("collapse_at", new AnimationNodeTimeSeek());
            tree.AddNode("collapse", new AnimationNodeBlend2());
            tree.ConnectNode("walk_speed", 0, "walk");
            tree.ConnectNode("run_speed", 0, "run");
            tree.ConnectNode("gait", 0, "walk_speed");
            tree.ConnectNode("gait", 1, "run_speed");
            tree.ConnectNode("move", 0, "idle");
            tree.ConnectNode("move", 1, "gait");
            tree.ConnectNode("shot_at", 0, "shot");
            tree.ConnectNode("over", 0, "move");
            tree.ConnectNode("over", 1, "shot_at");
            tree.ConnectNode("collapse_at", 0, "fall");
            tree.ConnectNode("collapse", 0, "over");
            tree.ConnectNode("collapse", 1, "collapse_at");
            tree.ConnectNode("output", 0, "collapse");
            _tree = new AnimationTree { Name = "Blend", TreeRoot = tree };
            player.AddSibling(_tree);
            _tree.AnimPlayer = _tree.GetPathTo(player);
            _tree.Active = true;
        }

        private void Holders(WorkerRig rig)
        {
            _turns = new WorkerTurns { Name = "Turns", Torso = rig.Bone("Torso"), Head = rig.Bone("Head"), Moves = Moves, Active = false };
            rig.Skeleton.AddChild(_turns);
            _arms = WorkerArms.For(rig);
            rig.Skeleton.AddChild(_arms);
            if (rig.Holder("Head", this) is { } head)
            {
                var visor = HandTools.Visor;
                _visor = ToolNodes.Build(visor, Materials.Translucent(visor.Colour, (float)HandTools.VisorOpacity), false);
                _visor.Name = "Visor";
                _visor.Visible = false;
                head.AddChild(_visor);
            }
            _hand = new Node3D
            {
                Name = "Hand",
                Position = new Vector3((float)HandTools.Grip.X, (float)HandTools.Grip.Y, (float)HandTools.Grip.Z),
            };
            rig.Holder("Wrist.R", this)?.AddChild(_hand);
            if (_hand.GetParent() == null)
            {
                _hand.Free();
                _hand = null;
            }
        }
    }
}
