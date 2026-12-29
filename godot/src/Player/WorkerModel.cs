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
    /// (<see cref="WorkerMoves"/>) over them, livelier through <see cref="WorkerMotion"/>, dressed for the equipped items with the face shield on the head and the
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
        private WorkerLife? _life;
        private WorkerHold? _raised, _carried;
        private PeopleShade? _shade;
        private WorkerArms? _arms;
        private WorkerGestures? _gestures;
        private MeshInstance3D? _bottle;
        private readonly System.Collections.Generic.Dictionary<string, int> _boneIndex = new();
        private WorkerLook? _look, _clothes;
        private Node3D? _hand, _wrist;
        private readonly MeshInstance3D _tool = new() { Name = "Tool", Visible = false };
        private MeshInstance3D? _visor, _mask;
        private System.Numerics.Vector3 _headAt;
        private string? _held;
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

        /// <summary>The turned legs, breathing and shifting weight.</summary>
        public WorkerMotion Motion { get; } = new();

        /// <summary>The body of the worker's mood (T-470), or null.</summary>
        public MoodBody? Mood { get; set; }

        /// <summary>The body in the electrocution sequence, or null outside it.</summary>
        public ElectrocutionBody? Struck { get; set; }

        /// <summary>The body with its visual offsets (thrown back by an electrocution).</summary>
        public Node3D Body => _body;

        /// <summary>The tool shown in the hand, or null.</summary>
        public MeshInstance3D? Tool => _tool.Visible ? _tool : null;

        /// <summary>The face shield, or null (stand-in).</summary>
        public MeshInstance3D? Visor => _visor;

        /// <summary>The dust mask and goggles, or null (never needed, or stand-in).</summary>
        public MeshInstance3D? Mask => _mask;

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

        /// <summary>The tool's node, if it never came into a hand (no model).</summary>
        public override void _ExitTree()
        {
            if (_tool.GetParent() == null)
            {
                _tool.Free();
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

        private bool _walks;

        /// <summary>The heights of the drawn ankles over the feet's level, metres (T-459: a step sounds when one comes down); null if nobody walks here (a headset).</summary>
        public (double Left, double Right)? Ankles => _walks && _rig != null ? (ToLocal(BoneAt("Foot.L", 0)).Y, ToLocal(BoneAt("Foot.R", 0)).Y) : null;

        /// <summary>How far the drawn left foot is ahead of the right one, metres (T-470); null if he does not walk or runs.</summary>
        public double? Stride => _walks && _rig != null && _blend.Moving > 0.5 && _blend.Running < 0.5
            ? ToLocal(BoneAt("Foot.R", 0)).Z - ToLocal(BoneAt("Foot.L", 0)).Z : null;

        /// <summary>Dresses the worker (player.js <c>setEquipment</c>).</summary>
        public void Dress(WorkerLook look)
        {
            if (look == _look)
            {
                return;
            }
            _look = look;
            if (_rig == null)
            {
                return; // the stand-in, or not in the tree yet
            }
            var clothes = look with { Tool = null };
            if (clothes != _clothes)
            {
                _clothes = clothes;
                _rig.Paint(look.Paint, look.Finish);
                if (_visor != null)
                {
                    _visor.Visible = look.Visor;
                }
                if (look.DustMask && _mask == null && _visor?.GetParent() is { } head)
                {
                    head.AddChild(_mask = ToolNodes.Mask(_headAt)); // only in a run with volcanic ash (T-456)
                }
                if (_mask != null)
                {
                    _mask.Visible = look.DustMask;
                }
            }
            if (_hand == null || look.Tool == _held)
            {
                return;
            }
            _held = look.Tool;
            _tool.Visible = _held != null;
            Hold(_held);
            if (_held != null)
            {
                _tool.Mesh = ToolNodes.Tool(_held).Mesh;
                _tool.MaterialOverride = ToolNodes.Material;
                _tool.Rotation = new Vector3((float)HandTools.Lean(_held), 0, 0);
            }
        }

        /// <summary>Closes the hand around <paramref name="tool"/> and moves the grip there, or opens it (null).</summary>
        private void Hold(string? tool)
        {
            var hold = tool == null ? null : HandTools.Carried(tool) ? _carried : _raised;
            _life?.Hold(hold);
            if (hold == null || _rig == null || _hand?.GetParent() is not Node3D)
            {
                return;
            }
            // From the wrist's frame (skeleton units) to an upright one in the closed hand (metres).
            var (at, turn) = hold.Wrist;
            var back = new Quaternion(turn.X, turn.Y, turn.Z, turn.W).Normalized().Inverse();
            var unit = _rig.InFrame(this).Basis.Scale.X;
            _wrist!.Transform = new Transform3D(new Basis(back).Scaled(Vector3.One / unit), back * ToolNodes.Godot(hold.Grip - at) / unit);
            _hand.Position = Vector3.Zero;
        }

        // The tree's parameters: made once, not from a string in every physics frame. The .NET runtime frees them at its end.
        private static readonly StringName IdleScale = "parameters/idle_speed/scale";
        private static readonly StringName MoveBlend = "parameters/move/blend_amount";
        private static readonly StringName GaitBlend = "parameters/gait/blend_amount";
        private static readonly StringName WalkScale = "parameters/walk_speed/scale";
        private static readonly StringName RunScale = "parameters/run_speed/scale";
        private static readonly StringName OverBlend = "parameters/over/blend_amount";
        private static readonly StringName ShotSeek = "parameters/shot_at/seek_request";
        private static readonly StringName CollapseBlend = "parameters/collapse/blend_amount";
        private static readonly StringName CollapseSeek = "parameters/collapse_at/seek_request";

        /// <summary>
        /// One frame at <paramref name="speed"/> m/s (player.js <c>updateModel</c>), moved by <paramref name="right"/> and
        /// <paramref name="ahead"/> metres; <paramref name="moveDt"/> is 0 while a dialog holds the run. The hand with the tool hangs down by the share <paramref name="low"/>.
        /// </summary>
        public void Animate(double speed, double dt, double moveDt, double right = 0, double ahead = 0, double low = 0)
        {
            _walks = true;
            _blend.Update(speed, dt);
            Moves.Tick(moveDt);
            var struck = Struck;
            if (struck != null)
            {
                Motion.Reset();
            }
            else
            {
                Motion.Update(right, ahead, _blend.Idle * (1 - Moves.Weight), dt);
            }
            if (_life != null)
            {
                _life.Arm = struck != null ? 0 : (1 - Moves.Weight) * (1 - low);
            }
            // Hanging at the side the old tool makes way for the new one: small for the moment of the change.
            _tool.Scale = Vector3.One * (float)(1 - 0.97 * System.Math.Clamp((low - 0.6) / 0.4, 0, 1));
            _rig?.FollowQuality();
            _shade?.Follow();
            _body.Basis = new Basis(Vector3.Up, (float)(struck?.Yaw ?? Motion.Legs)) * new Basis(Vector3.Back, (float)(struck?.Roll ?? 0));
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
            Gesture(struck == null ? Mood : null);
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
            var way = Motion.Backwards ? -1 : 1;
            _tree.Set(WalkScale, way * WorkerBlend.WalkTimeScale(speed));
            _tree.Set(RunScale, way * WorkerBlend.RunTimeScale(speed));
            Shot(struck != null ? WorkerMoves.ClipOf(WorkerMove.Recoil) : Moves.Clip);
            _tree.Set(OverBlend, struck != null ? 1 : _shotClip != null ? Moves.Weight : 0);
            _tree.Set(ShotSeek, struck is { } b && _shotLength > 0
                ? b.ShockSeconds % _shotLength
                : Moves.Progress * _shotLength);
            _tree.Set(CollapseBlend, struck?.Collapse ?? 0);
            _tree.Set(CollapseSeek, System.Math.Min(struck?.CollapseSeconds ?? 0, _collapseLength));
        }

        /// <summary>Shows the mood's body, and the bottle in the closed hand while he drinks.</summary>
        private void Gesture(MoodBody? mood)
        {
            if (_gestures == null)
            {
                return;
            }
            _gestures.Mood = mood;
            var thumb = Struck == null ? (float)Moves.Thumb : 0;
            _gestures.Thumb = (thumb, _gestures.Thumb.Share > 0 ? _gestures.Thumb.Left : _held != null); // the same hand to the end
            _gestures.Active = thumb > 0 || mood != null && (mood.Gesture != null || mood.Bounce > 0 || mood.HeadYaw != 0 || mood.HeadPitch != 0 || System.Math.Abs(mood.Shoulders) > 1e-3);
            var (mouth, along, seen) = mood?.Gesture == MoodGesture.Drink ? MoodBody.Bottle(mood.Progress) : default;
            seen &= mood?.Weight > 0.9; // broken off: it is gone before the arm is down
            if (seen && _bottle == null)
            {
                _body.AddChild(_bottle = ToolNodes.Bottle());
            }
            if (_bottle == null || !seen && !_bottle.Visible)
            {
                return;
            }
            if (seen != _bottle.Visible)
            {
                _bottle.Visible = seen;
                if (_held == null)
                {
                    _life?.Hold(seen ? _raised : null); // only the fingers: the arm is the gesture's
                }
            }
            if (seen)
            {
                _bottle.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Down, ToolNodes.Godot(along))), ToolNodes.Godot(mouth));
                _life!.Arm = 0;
            }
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
            tree.AddNode("idle_speed", new AnimationNodeTimeScale());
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
            tree.ConnectNode("idle_speed", 0, "idle");
            tree.ConnectNode("move", 0, "idle_speed");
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
            _tree.Set(IdleScale, WorkerBlend.IdleTimeScale);
        }

        private void Holders(WorkerRig rig)
        {
            _life = new WorkerLife(rig, Motion);
            rig.Skeleton.AddChild(_life);
            _turns = new WorkerTurns { Name = "Turns", Torso = rig.Bone("Torso"), Head = rig.Bone("Head"), Moves = Moves, Active = false };
            rig.Skeleton.AddChild(_turns);
            _arms = WorkerArms.For(rig);
            rig.Skeleton.AddChild(_arms);
            _gestures = new WorkerGestures(rig, rig.InFrame(this));
            rig.Skeleton.AddChild(_gestures);
            _shade = new PeopleShade(rig);
            AddChild(_shade);
            var bind = rig.BindBones(this);
            if (rig.BoundHolder("Head", this) is { } head)
            {
                _headAt = bind[rig.Bone("Head")].At;
                _visor = ToolNodes.Visor(_headAt);
                _visor.Visible = false;
                head.AddChild(_visor);
            }
            try
            {
                var idle = rig.PoseBones(this);
                (_raised, _carried) = (new WorkerHold(idle, true), new WorkerHold(idle, false));
                if (_gestures != null)
                {
                    _gestures.Thumbs = (new WorkerThumb(idle, false), new WorkerThumb(idle, true));
                }
                WorkerMeshes.MakeArm(_raised, bind, rig.InFrame(this), rig.BoneOfJoint());
            }
            catch (System.ArgumentException error)
            {
                GD.PrintErr($"[Worker] {error.Message}"); // the tool stays at the open hand
            }
            _hand = new Node3D
            {
                Name = "Hand",
                Position = new Vector3((float)HandTools.Grip.X, (float)HandTools.Grip.Y, (float)HandTools.Grip.Z),
            };
            _wrist = rig.Holder("Wrist.R", this);
            _wrist?.AddChild(_hand);
            _hand.AddChild(_tool);
            if (_hand.GetParent() == null)
            {
                _hand.RemoveChild(_tool);
                _hand.Free();
                _hand = null;
            }
        }
    }
}
