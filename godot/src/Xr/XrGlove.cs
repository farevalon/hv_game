#nullable enable

using Godot;
using HvGame.Player;

namespace HvGame.Xr
{
    /// <summary>
    /// A hand of the player in the headset (T-306): the worker's own closed hand with the glove worn, or bare, as in the
    /// desktop's first person. It is a child of the controller's grip pose, whose −z runs through the fist to the thumb and whose +y
    /// runs back to the wrist.
    /// </summary>
    public partial class XrGlove : Node3D
    {
        private readonly MeshInstance3D _hand = new() { Name = "Hand", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private readonly MeshInstance3D _cuff = new() { Name = "Cuff", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private bool _left;

        /// <summary>The look worn, or null before the first <see cref="Dress"/>.</summary>
        public WorkerLook? Look { get; private set; }

        /// <summary>The mesh of the hand.</summary>
        public Mesh? Shape => _hand.Mesh;

        /// <summary>The left or the right hand.</summary>
        public static XrGlove Of(bool left)
        {
            var glove = new XrGlove { Name = "Glove", _left = left, Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) };
            glove.AddChild(glove._hand);
            glove.AddChild(glove._cuff);
            return glove;
        }

        /// <summary>Puts on what <paramref name="look"/> wears.</summary>
        public void Dress(WorkerLook look)
        {
            if (look == Look)
            {
                return;
            }
            Look = look;
            if (WorkerMeshes.Hand(_left) is not { } made) // no copy of web/assets, or headless
            {
                (_hand.Mesh, _hand.MaterialOverride, _cuff.Visible) = (ToolNodes.PlainHand(look), ToolNodes.Material, false);
                return;
            }
            var material = WorkerMeshes.GloveOf(look);
            (_hand.Mesh, _hand.MaterialOverride) = (made.Hand, material);
            (_cuff.Mesh, _cuff.MaterialOverride) = (made.Cuff, material);
            _cuff.Visible = look.Gloves != WorkerGloves.Bare;
        }
    }
}
