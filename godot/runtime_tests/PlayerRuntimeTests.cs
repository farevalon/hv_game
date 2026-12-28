#nullable enable

using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Run;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-295 review, in the Godot runtime: the third-person camera is pulled in by a wall that stands across the line
    /// from the pivot to the camera, at any pitch (the pull-in ray was pitched twice, so at a steep look it missed the
    /// wall and the camera went through it).
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class PlayerRuntimeTests
    {
        [TestCase(-0.6)]
        [TestCase(0.0)]
        [TestCase(0.5)]
        public async Task AWallBetweenPivotAndCameraPullsTheCameraIn(double pitch)
        {
            var actions = new GameActions(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease))
            {
                Pitch = pitch,
            };
            var rig = AutoFree(DesktopRig.Attach(actions))!;
            await RuntimeWorld.Add(rig);
            var pivot = rig.GetNode<Node3D>("Pivot").GlobalPosition;
            var (dx, dy, dz) = ThirdPersonCamera.Direction(pitch);
            var dir = (rig.GlobalBasis * new Vector3((float)dx, (float)dy, (float)dz)).Normalized();
            AssertThat((double)rig.Camera.GlobalPosition.DistanceTo(pivot))
                .IsEqualApprox(ThirdPersonCamera.Distance(pitch, null, pivot.Y), 0.01);

            // A 0.6 m panel across that line, its near face 1.5 m from the pivot.
            const float near = 1.5f, thick = 0.02f;
            var wall = AutoFree(new StaticBody3D { CollisionLayer = SiteBuilder.SolidLayer, CollisionMask = 0 })!;
            wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.6f, 0.6f, thick) } });
            var at = pivot + dir * (near + thick / 2);
            wall.Transform = new Transform3D(Basis.LookingAt(dir, Mathf.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up), at);
            RuntimeWorld.Tree.Root.AddChild(wall);
            await RuntimeWorld.PhysicsFrames(3);

            var offset = rig.Camera.GlobalPosition - pivot;
            AssertThat((double)offset.Length()).IsEqualApprox(ThirdPersonCamera.Distance(pitch, near, pivot.Y), 0.02);
            AssertThat((double)offset.Normalized().Dot(dir)).IsGreater(0.999);
        }
    }
}
