#nullable enable

using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// A hand of the player in the headset (T-550): the worker's own closed hand with the glove worn, or bare, as in the desktop's first person. It is a child of the
    /// controller's grip pose, whose +z runs through the fist to the thumb. Version 3's class of the same name; there a glove without the suit is open at the cuff, here
    /// the bare forearm is in it, as the workwear's sleeves are short.
    /// </summary>
    internal sealed class XrGlove
    {
        private readonly MeshRenderer _hand, _cuff, _sleeve;
        private readonly WorkerMaterials _materials;
        private readonly bool _left;
        private WorkerLook? _look;

        /// <summary>The left or the right hand under <paramref name="grip"/>.</summary>
        public XrGlove(bool left, Transform grip, WorkerMaterials materials)
        {
            (_left, _materials) = (left, materials);
            MeshRenderer Part(string name)
            {
                var part = XrRoom.Part(name, grip, null, null);
                part.transform.localRotation = Quaternion.Euler(90, 0, 0); // the hand's own y axis is the one through the fist
                return part;
            }
            (_hand, _cuff, _sleeve) = (Part("Hand"), Part("Cuff"), Part("Sleeve"));
        }

        /// <summary>The mesh of the hand.</summary>
        public Mesh? Shape => _hand.GetComponent<MeshFilter>().sharedMesh;

        /// <summary>It wears a glove with a rolled edge.</summary>
        public bool Cuff => _cuff.enabled;

        /// <summary>What goes on behind the wrist: the sleeve of the arc suit or the fleece, or the bare forearm.</summary>
        public Mesh? Arm => _sleeve.enabled ? _sleeve.GetComponent<MeshFilter>().sharedMesh : null;

        /// <summary>Puts on what <paramref name="look"/> wears.</summary>
        public void Dress(WorkerLook look)
        {
            if (look == _look)
            {
                return;
            }
            _look = look;
            if (WorkerMeshes.Hand(_left) is not { } made)
            {
                Put(_hand, WorkerMeshes.PlainArm(look), _materials.Tool, true);
                (_cuff.enabled, _sleeve.enabled) = (false, false);
                return;
            }
            var glove = _materials.Arm(look.GloveColour, look.Finish(WorkerHands.GloveMaterial, false));
            Put(_hand, made.Hand, glove, true);
            Put(_cuff, made.Cuff, glove, look.Gloves != WorkerGloves.Bare);
            var skin = look with { Gloves = WorkerGloves.Bare };
            Put(_sleeve, look.LongSleeves ? made.Sleeve : made.Forearm,
                look.LongSleeves ? _materials.Arm(look.SuitColour, WorkerFinish.Cloth) : _materials.Arm(skin.GloveColour, skin.Finish(WorkerHands.GloveMaterial, false)), true);
        }

        private static void Put(MeshRenderer part, Mesh mesh, Material? material, bool shown)
        {
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            (part.sharedMaterial, part.enabled) = (material, shown);
        }
    }
}
