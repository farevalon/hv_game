#nullable enable

using Godot;
using HvGame.Player;

namespace HvGame.Xr
{
    /// <summary>
    /// A hand of the player in the headset (T-306): the worker's own closed hand with the glove worn, or bare, as in the
    /// desktop's first person, and behind it the sleeve of the arc suit or the fleece or, as the workwear's sleeves are short, the bare forearm: else one would
    /// see through the open end of hand or glove (T-534, T-555). It is a child of the controller's grip pose, whose −z runs through the fist to the thumb and whose +y
    /// runs back to the wrist.
    /// </summary>
    public partial class XrGlove : Node3D
    {
        private readonly MeshInstance3D _hand = new() { Name = "Hand", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private readonly MeshInstance3D _cuff = new() { Name = "Cuff", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private readonly MeshInstance3D _sleeve = new() { Name = "Sleeve", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        private bool _left;

        /// <summary>The look worn, or null before the first <see cref="Dress"/>.</summary>
        public WorkerLook? Look { get; private set; }

        /// <summary>The mesh of the hand.</summary>
        public Mesh? Shape => _hand.Mesh;

        /// <summary>What is behind the wrist, or null without the worker's model: the sleeve or the bare forearm.</summary>
        public Mesh? Arm => _sleeve.Visible ? _sleeve.Mesh : null;

        /// <summary>The colour of the sleeve at the wrist, of the arc suit or the fleece; null: the workwear's sleeves are short (T-534).</summary>
        public uint? Sleeve { get; private set; }

        /// <summary>The left or the right hand.</summary>
        public static XrGlove Of(bool left)
        {
            var glove = new XrGlove { Name = "Glove", _left = left, Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) };
            glove.AddChild(glove._hand);
            glove.AddChild(glove._cuff);
            glove.AddChild(glove._sleeve);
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
            Sleeve = look.LongSleeves ? look.SuitColour : null;
            if (WorkerMeshes.Hand(_left) is not { } made) // no copy of web/assets, or headless
            {
                (_hand.Mesh, _hand.MaterialOverride, _cuff.Visible) = (ToolNodes.PlainHand(look), ToolNodes.Material, false);
                _sleeve.Visible = false;
                return;
            }
            var material = WorkerMeshes.GloveOf(look);
            (_hand.Mesh, _hand.MaterialOverride) = (made.Hand, material);
            (_cuff.Mesh, _cuff.MaterialOverride) = (made.Cuff, material);
            _cuff.Visible = look.Gloves != WorkerGloves.Bare;
            (_sleeve.Mesh, _sleeve.MaterialOverride) = look.LongSleeves ? (made.Sleeve, WorkerMeshes.SleeveOf(look))
                : (made.Forearm, WorkerMeshes.GloveOf(look with { Gloves = WorkerGloves.Bare }));
            _sleeve.Visible = true;
        }
    }
}
