#nullable enable

using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>
    /// The worker of v1 (web/assets/models/Worker.glb, copied to <c>res://assets/models</c>), scaled to 1.8 m and turned
    /// to face −z like the rig (player.js:240-241), its idle / walk / run clips blended by speed with
    /// <see cref="WorkerBlend"/> in an <see cref="AnimationTree"/>. Without the copy a capsule in workwear blue stands in.
    /// </summary>
    public partial class WorkerModel : Node3D
    {
        private readonly WorkerBlend _blend = new();
        private AnimationTree? _tree;

        /// <summary>True if the glb loaded (false: the capsule stand-in).</summary>
        public bool Loaded { get; private set; }

        public override void _Ready()
        {
            var model = Shapes.Model(WorkerBlend.File, WorkerBlend.HeightM);
            if (model == null)
            {
                var capsule = new MeshInstance3D
                {
                    Name = "Stand-in",
                    Mesh = new CapsuleMesh { Radius = 0.25f, Height = (float)WorkerBlend.HeightM },
                    MaterialOverride = Materials.For(Look.Workwear),
                    Position = new Vector3(0, (float)WorkerBlend.HeightM / 2, 0),
                };
                AddChild(capsule);
                return;
            }
            model.RotationDegrees = new Vector3(0, 180, 0); // the model faces +z, the rig looks along -z
            AddChild(model);
            Loaded = true;
            var player = FindPlayer(model);
            if (player == null)
            {
                return;
            }
            string? Find(string clip) => player.GetAnimationList().FirstOrDefault(n => WorkerBlend.IsClip(n, clip));
            var idle = Find(WorkerBlend.IdleClip);
            var walk = Find(WorkerBlend.WalkClip);
            var run = Find(WorkerBlend.RunClip);
            if (idle == null || walk == null || run == null)
            {
                GD.PrintErr($"[Worker] clips missing: idle={idle} walk={walk} run={run}");
                return;
            }
            foreach (var name in new[] { idle, walk, run })
            {
                player.GetAnimation(name).LoopMode = Animation.LoopModeEnum.Linear;
            }
            // idle <-> (walk <-> run): weights 1 - moving, moving (1 - running), moving running = WorkerBlend's.
            var tree = new AnimationNodeBlendTree();
            tree.AddNode("idle", new AnimationNodeAnimation { Animation = idle });
            tree.AddNode("walk", new AnimationNodeAnimation { Animation = walk });
            tree.AddNode("run", new AnimationNodeAnimation { Animation = run });
            tree.AddNode("walk_speed", new AnimationNodeTimeScale());
            tree.AddNode("run_speed", new AnimationNodeTimeScale());
            tree.AddNode("gait", new AnimationNodeBlend2());
            tree.AddNode("move", new AnimationNodeBlend2());
            tree.ConnectNode("walk_speed", 0, "walk");
            tree.ConnectNode("run_speed", 0, "run");
            tree.ConnectNode("gait", 0, "walk_speed");
            tree.ConnectNode("gait", 1, "run_speed");
            tree.ConnectNode("move", 0, "idle");
            tree.ConnectNode("move", 1, "gait");
            tree.ConnectNode("output", 0, "move");
            _tree = new AnimationTree { Name = "Blend", TreeRoot = tree };
            player.AddSibling(_tree);
            _tree.AnimPlayer = _tree.GetPathTo(player);
            _tree.Active = true;
        }

        /// <summary>One frame at <paramref name="speed"/> m/s (player.js <c>updateModel</c>).</summary>
        public void Animate(double speed, double dt)
        {
            _blend.Update(speed, dt);
            if (_tree == null)
            {
                return;
            }
            _tree.Set("parameters/move/blend_amount", _blend.Moving);
            _tree.Set("parameters/gait/blend_amount", _blend.Running);
            _tree.Set("parameters/walk_speed/scale", WorkerBlend.WalkTimeScale(speed));
            _tree.Set("parameters/run_speed/scale", WorkerBlend.RunTimeScale(speed));
        }

        private static AnimationPlayer? FindPlayer(Node node)
        {
            if (node is AnimationPlayer p)
            {
                return p;
            }
            foreach (var child in node.GetChildren())
            {
                if (FindPlayer(child) is { } found)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
