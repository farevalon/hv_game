#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>The worker's outer clothes (player.js <c>appearance().suit</c>).</summary>
    public enum WorkerSuit
    {
        /// <summary>Blue workwear.</summary>
        Work,

        /// <summary>The arc-rated suit.</summary>
        Arc,

        /// <summary>The unsuitable synthetic fleece jacket, over everything.</summary>
        Fleece,
    }

    /// <summary>What the worker wears on the hands.</summary>
    public enum WorkerGloves
    {
        /// <summary>Nothing.</summary>
        Bare,

        /// <summary>Leather gloves.</summary>
        Leather,

        /// <summary>Insulating rubber gloves.</summary>
        Insulating,
    }

    /// <summary>What a part of the worker is made of (T-384): its gloss and relief; the colour is separate.</summary>
    public enum WorkerFinish
    {
        /// <summary>Woven cloth.</summary>
        Cloth,

        /// <summary>Reflective tape.</summary>
        Reflective,

        /// <summary>The helmet.</summary>
        Plastic,

        /// <summary>Insulating gloves, soles.</summary>
        Rubber,

        /// <summary>Leather gloves, shoes.</summary>
        Leather,

        /// <summary>Bare arms and hands.</summary>
        Skin,

        /// <summary>The painted head.</summary>
        Face,

        /// <summary>Hair and moustache.</summary>
        Hair,

        /// <summary>Belt, radio, badge, chin strap (<see cref="WorkerKit"/>).</summary>
        Kit,
    }

    /// <summary>
    /// How the worker looks with the equipped items (player.js <c>appearance</c>), pure. Without
    /// <paramref name="InsulatingHelmet"/> a hard hat is worn; <paramref name="Tool"/> is the tool in the right hand, or null.
    /// </summary>
    public sealed record WorkerLook(WorkerSuit Suit, bool InsulatingHelmet, bool Visor, WorkerGloves Gloves, bool Boots, string? Tool)
    {
        /// <summary>Dust mask and goggles (<see cref="SceneData.DustMask"/>).</summary>
        public bool DustMask { get; init; }

        /// <summary>He may wipe his forehead and drink: nothing covers the face, and he wears no insulating gloves, which must stay clean and dry.</summary>
        public bool HandToFace => !Visor && !DustMask && Gloves != WorkerGloves.Insulating;

        /// <summary>
        /// The look with <paramref name="equipped"/> worn and <paramref name="held"/> (<c>Game.Held</c>) in the hand. In <paramref name="ash"/> with mask and goggles, but
        /// not under the arc face shield: which ones may be worn there is the employer's decision (C04's advice), so the picture shows none.
        /// </summary>
        public static WorkerLook Of(Func<string, bool> equipped, string? held, bool ash = false) => new(
            equipped("fleece_jacket") ? WorkerSuit.Fleece : equipped("arc_suit") ? WorkerSuit.Arc : WorkerSuit.Work,
            equipped("helmet"),
            equipped("face_shield"),
            equipped("gloves_class0") ? WorkerGloves.Insulating : equipped("leather_gloves") ? WorkerGloves.Leather : WorkerGloves.Bare,
            equipped("boots"),
            !string.IsNullOrEmpty(held) && equipped(held) ? held : null)
        {
            DustMask = MaskOn(equipped, ash),
        };

        /// <summary>He wears the dust mask: in <paramref name="ash"/>, but not with the arc face shield, see <see cref="Of"/>.</summary>
        public static bool MaskOn(Func<string, bool> equipped, bool ash) => ash && !equipped("face_shield");

        /// <summary>The skin's colour (player.js <c>COLOURS.gloves.bare</c>), for the bare hand of the view model.</summary>
        public const uint Skin = 0xd9a07a;

        /// <summary>The suit's colour (player.js <c>COLOURS.suit</c>).</summary>
        public uint SuitColour => Suit switch { WorkerSuit.Arc => 0x1d2b3c, WorkerSuit.Fleece => 0xb0398a, _ => 0x4a6fa5 };

        /// <summary>The gloves' colour (player.js <c>COLOURS.gloves</c>), or the skin's.</summary>
        public uint GloveColour => Gloves switch { WorkerGloves.Insulating => 0xc62828, WorkerGloves.Leather => 0x8d5a2b, _ => Skin };

        /// <summary>Every suit with every glove: all that the first-person arm can show.</summary>
        public static IEnumerable<WorkerLook> Arms =>
            from suit in (WorkerSuit[])Enum.GetValues(typeof(WorkerSuit))
            from gloves in (WorkerGloves[])Enum.GetValues(typeof(WorkerGloves))
            select new WorkerLook(suit, false, false, gloves, false, null);

        /// <summary>The arc-rated suit and the fleece cover the arms; the workwear has short sleeves.</summary>
        public bool LongSleeves => Suit != WorkerSuit.Work;

        /// <summary>What the material <paramref name="name"/> of Worker.glb is made of with this equipment.</summary>
        public WorkerFinish Finish(string name, bool onHead) => name switch
        {
            WorkerHands.GloveMaterial => Gloves switch { WorkerGloves.Insulating => WorkerFinish.Rubber, WorkerGloves.Leather => WorkerFinish.Leather, _ => WorkerFinish.Skin },
            WorkerShape.Skin when !onHead && LongSleeves => WorkerFinish.Cloth,
            WorkerShape.Bands when !onHead && Suit == WorkerSuit.Fleece => WorkerFinish.Cloth,
            _ => FinishOf(name, onHead),
        };

        /// <summary>What the material <paramref name="name"/> of Worker.glb is made of without protective equipment.</summary>
        public static WorkerFinish FinishOf(string name, bool onHead) => (name, onHead) switch
        {
            (WorkerKit.Name, _) => WorkerFinish.Kit,
            (WorkerShape.Helmet, true) => WorkerFinish.Plastic,
            (WorkerShape.Skin, true) => WorkerFinish.Face,
            (_, true) => WorkerFinish.Hair,
            (WorkerShape.Bands, _) => WorkerFinish.Reflective,
            (WorkerShape.Skin or WorkerHands.GloveMaterial, _) => WorkerFinish.Skin,
            (WorkerShape.Shoe, _) => WorkerFinish.Leather,
            (WorkerShape.Sole, _) => WorkerFinish.Rubber,
            _ => WorkerFinish.Cloth,
        };

        /// <summary>The colour of the material <paramref name="name"/> of Worker.glb (player.js <c>dressModel</c>), or null for the model's own.</summary>
        public uint? Paint(string name, bool onHead) => name switch
        {
            "Worker_Yellow" when onHead => InsulatingHelmet ? 0xf4f4f4u : 0xf2c200u,
            "Worker_Yellow" => Suit == WorkerSuit.Fleece ? SuitColour : 0xd7e33au, // reflective stripes
            "Worker_Vest" => Suit == WorkerSuit.Work ? 0xff6d00u : SuitColour,
            "LightBrown" => SuitColour,
            "Brown" or "Brown2" => Suit == WorkerSuit.Work ? 0x2f3d52u : SuitColour,
            WorkerShape.Skin when !onHead && LongSleeves => SuitColour,
            "Black" => Boots ? 0x1b1b1bu : 0x8a8f96u,
            WorkerHands.GloveMaterial => Gloves == WorkerGloves.Bare ? null : GloveColour,
            _ => null,
        };
    }

    /// <summary>The hands of Worker.glb (player.js <c>HAND_BONE</c>, <c>splitHandTriangles</c>), pure.</summary>
    public static class WorkerHands
    {
        /// <summary>The name given to the material of the split-off hand triangles.</summary>
        public const string GloveMaterial = "Gloves";

        private static readonly string[] Fingers = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        /// <summary>The material of the file whose colour a part has without a paint: the hands are split off its skin.</summary>
        public static string Own(string name) => name == GloveMaterial ? WorkerShape.Skin : name;

        /// <summary>True for a bone of the hand (wrist, fingers, thumb); an importer may drop or replace the dot before L or R.</summary>
        public static bool IsHandBone(string bone)
        {
            if (bone.Length < 6 || bone[^1] is not ('L' or 'R'))
            {
                return false;
            }
            var stem = bone[..^1].TrimEnd('.', '_');
            return stem == "Wrist" || (stem.Length > 1 && char.IsDigit(stem[^1]) && Fingers.Contains(stem[..^1]));
        }

        /// <summary>
        /// Splits a skinned triangle list into the triangles off and on the hands: on a hand if any vertex is weighted
        /// most to a joint for which <paramref name="isHand"/> is true. <paramref name="joints"/> and
        /// <paramref name="weights"/> hold <paramref name="perVertex"/> values per vertex.
        /// </summary>
        public static (int[] Bare, int[] Hand) Split(int[] index, int[] joints, float[] weights, int perVertex, Func<int, bool> isHand)
        {
            bool OnHand(int v)
            {
                var best = 0;
                for (var k = 1; k < perVertex; k++)
                {
                    if (weights[v * perVertex + k] > weights[v * perVertex + best])
                    {
                        best = k;
                    }
                }
                return isHand(joints[v * perVertex + best]);
            }
            List<int> bare = new(), hand = new();
            for (var t = 0; t + 2 < index.Length; t += 3)
            {
                var on = OnHand(index[t]) || OnHand(index[t + 1]) || OnHand(index[t + 2]);
                (on ? hand : bare).AddRange(new[] { index[t], index[t + 1], index[t + 2] });
            }
            return (bare.ToArray(), hand.ToArray());
        }
    }
}
