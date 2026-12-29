#nullable enable

using System.Text.RegularExpressions;
using HvGame.Player;
using HvGame.Rules.Tests;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-372: how the worker is dressed and what it holds, against web/js/player.js.</summary>
    public class WorkerLookTests
    {
        private static readonly string PlayerJs = File.ReadAllText(Path.Combine(RepoData.Root, "web", "js", "player.js"));

        private static WorkerLook Look(string? held, params string[] equipped) => WorkerLook.Of(equipped.Contains, held);

        private static uint Hex(string pattern) =>
            Convert.ToUInt32(Regex.Match(PlayerJs, pattern, RegexOptions.Singleline).Groups[1].Value, 16);

        [Test]
        public void TheLookFollowsTheEquipment()
        {
            Assert.That(Look(null), Is.EqualTo(new WorkerLook(WorkerSuit.Work, false, false, WorkerGloves.Bare, false, null)));
            Assert.That(Look("lv_tester", "helmet", "face_shield", "gloves_class0", "arc_suit", "boots", "lv_tester"),
                Is.EqualTo(new WorkerLook(WorkerSuit.Arc, true, true, WorkerGloves.Insulating, true, "lv_tester")));
            Assert.That(Look(null, "arc_suit", "fleece_jacket").Suit, Is.EqualTo(WorkerSuit.Fleece), "the fleece is worn over it");
            Assert.That(Look(null, "leather_gloves").Gloves, Is.EqualTo(WorkerGloves.Leather));
            Assert.That(Look("lv_tester").Tool, Is.Null, "a tool put back is not in the hand");
        }

        [Test]
        public void TheColoursEqualPlayerJs()
        {
            Assert.That(Look(null).SuitColour, Is.EqualTo(Hex("suit: \\{ work: (0x\\w+)")));
            Assert.That(Look(null, "arc_suit").SuitColour, Is.EqualTo(Hex("arc: (0x\\w+)")));
            Assert.That(Look(null, "fleece_jacket").SuitColour, Is.EqualTo(Hex("fleece: (0x\\w+)")));
            Assert.That(Look(null, "gloves_class0").GloveColour, Is.EqualTo(Hex("gloves: \\{ insulating: (0x\\w+)")));
            Assert.That(Look(null, "leather_gloves").GloveColour, Is.EqualTo(Hex("leather: (0x\\w+)")));
            Assert.That(WorkerLook.Skin, Is.EqualTo(Hex("bare: (0x\\w+)")));
            Assert.That(Look(null, "helmet").Paint("Worker_Yellow", true), Is.EqualTo(Hex("helmet: \\{ insulating: (0x\\w+)")));
            Assert.That(Look(null).Paint("Worker_Yellow", true), Is.EqualTo(Hex("hard_hat: (0x\\w+)")));
            Assert.That(Look(null).Paint("Worker_Yellow", false), Is.EqualTo(Hex("suit\\.fleece : (0x\\w+)\\)")), "stripes");
            Assert.That(Look(null).Paint("Worker_Vest", false), Is.EqualTo(Hex("COLOURS\\.suit\\.arc : (0x\\w+)")));
            Assert.That(Look(null).Paint("Brown2", false), Is.EqualTo(Hex("\"work\" \\? (0x\\w+)")), "trousers");
            Assert.That(Look(null, "boots").Paint("Black", false), Is.EqualTo(Hex("boots: \\{ true: (0x\\w+)")));
            Assert.That(Look(null).Paint("Black", false), Is.EqualTo(Hex("false: (0x\\w+)")));
            Assert.That(Look(null).Paint(WorkerHands.GloveMaterial, false), Is.Null, "bare hands keep the model's skin");
            Assert.That(Look(null).Paint("Moustache", true), Is.Null);
        }

        [Test]
        public void ProtectiveEquipmentIsRecognisableByColourAndMaterial()
        {
            Assert.That(Look(null, "gloves_class0").Finish(WorkerHands.GloveMaterial, false), Is.EqualTo(WorkerFinish.Rubber));
            Assert.That(Look(null, "leather_gloves").Finish(WorkerHands.GloveMaterial, false), Is.EqualTo(WorkerFinish.Leather));
            Assert.That(Look(null).Finish(WorkerHands.GloveMaterial, false), Is.EqualTo(WorkerFinish.Skin));
            foreach (var suit in new[] { "arc_suit", "fleece_jacket" })
            {
                var look = Look(null, suit);
                Assert.That((look.Paint("Skin", false), look.Finish("Skin", false)), Is.EqualTo(((uint?)look.SuitColour, WorkerFinish.Cloth)), $"{suit} covers the arms");
                Assert.That((look.Paint("Skin", true), look.Finish("Skin", true)), Is.EqualTo(((uint?)null, WorkerFinish.Face)), "not the face");
            }
            Assert.That((Look(null).Paint("Skin", false), Look(null).Finish("Skin", false)), Is.EqualTo(((uint?)null, WorkerFinish.Skin)), "short sleeves");
            Assert.That(Look(null, "arc_suit").Finish("Worker_Yellow", false), Is.EqualTo(WorkerFinish.Reflective));
            Assert.That(Look(null, "fleece_jacket").Finish("Worker_Yellow", false), Is.EqualTo(WorkerFinish.Cloth), "the fleece hides the tape");
            Assert.That(Look(null, "helmet").Finish("Worker_Yellow", true), Is.EqualTo(WorkerFinish.Plastic));
        }

        [Test]
        public void EveryToolOfPlayerJsAndThePoolHasItsModel()
        {
            var block = PlayerJs[PlayerJs.IndexOf("      co2_extinguisher: () => [", StringComparison.Ordinal)..];
            block = block[..block.IndexOf("attachViewModel(", StringComparison.Ordinal)];
            var js = Regex.Matches(block, "^      (\\w+): \\(\\) =>", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
            Assert.That(js, Has.Count.GreaterThan(10));
            Assert.That(HandTools.Known, Is.EquivalentTo(js));
            var pool = TestRuns.Pool.Items.Where(i => i.Kind == "tool").Select(i => i.Id).ToList();
            Assert.That(pool, Is.Not.Empty);
            Assert.That(pool.Except(HandTools.Known), Is.Empty, "a tool of the pool without a model");
            Assert.That(HandTools.Of("something new"), Has.Count.EqualTo(1), "a plain case");
        }

        [Test]
        public void OnlyTrianglesOfTheHandsAreSplitOff()
        {
            foreach (var bone in new[] { "Wrist.R", "Wrist_L", "WristL", "Thumb3.R", "Index1_L" })
            {
                Assert.That(WorkerHands.IsHandBone(bone), Is.True, bone);
            }
            foreach (var bone in new[] { "LowerArm.R", "UpperArm_L", "Head", "Foot.L", "Thumb.R", "" })
            {
                Assert.That(WorkerHands.IsHandBone(bone), Is.False, bone);
            }
            // Vertices 0-2 on the arm (joint 0), 3 mostly on the hand (joint 1): the triangle that touches it is a hand's.
            var joints = new[] { 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0 };
            var weights = new[] { 1f, 0, 0, 0, 0.9f, 0.1f, 0, 0, 0.6f, 0.4f, 0, 0, 0.3f, 0.7f, 0, 0 };
            var (bare, hand) = WorkerHands.Split(new[] { 0, 1, 2, 1, 2, 3 }, joints, weights, 4, j => j == 1);
            Assert.That(bare, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(hand, Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void NoHandGoesToTheFaceInInsulatingGlovesOrUnderAShieldOrMask()
        {
            WorkerLook With(string? item, bool ash = false) => WorkerLook.Of(i => i == item, null, ash);
            Assert.Multiple(() =>
            {
                Assert.That(With(null).HandToFace);
                Assert.That(With("leather_gloves").HandToFace);
                Assert.That(With("gloves_class0").HandToFace, Is.False);
                Assert.That(With("face_shield").HandToFace, Is.False);
                Assert.That(With(null, true).HandToFace, Is.False);
            });
        }

        [Test]
        public void AFinishedStationWithoutAMoveStopsOnlyTheNod()
        {
            var moves = new WorkerMoves();
            moves.Play(WorkerMove.Nod);
            moves.Finish(null);
            Assert.That(moves.Current, Is.Null);
            moves.Play(WorkerMove.Interact);
            moves.Finish(null);
            Assert.That(moves.Current, Is.EqualTo(WorkerMove.Interact), "his work on the last step goes on");
            moves.Finish(WorkerMove.GoodJob);
            Assert.That(moves.Current, Is.EqualTo(WorkerMove.GoodJob));
        }

        [Test]
        public void AShortAnimationRunsOnceAndFadesOut()
        {
            var moves = new WorkerMoves();
            moves.Play(WorkerMove.Interact, 2);
            moves.Play(WorkerMove.Nod);
            Assert.That(moves.Current, Is.EqualTo(WorkerMove.Interact), "a nod does not interrupt it");
            double last = 0, turn = 0;
            for (var i = 0; i < 53; i++)
            {
                moves.Tick(1 / 60.0);
                Assert.That(moves.Progress, Is.InRange(last, 1));
                (last, turn) = (moves.Progress, Math.Max(turn, moves.TorsoYaw));
            }
            Assert.That((moves.Clip, moves.Weight), Is.EqualTo(("Interact", 1.0)));
            Assert.That(turn, Is.EqualTo(0.9).Within(0.01), "turned towards the object, at most 0.9 rad");
            for (var i = 0; i < 20; i++)
            {
                moves.Tick(1 / 60.0);
            }
            Assert.That((moves.Current, moves.Clip, moves.Weight), Is.EqualTo(((WorkerMove?)null, (string?)null, 0.0)));
            moves.Play(WorkerMove.Recoil);
            moves.Tick(0);
            moves.Tick(0);
            Assert.That(moves.Progress, Is.EqualTo(0), "it stands still while a dialog is open");
        }

        [Test]
        public void TheAngleIsPositiveToTheLeft()
        {
            Assert.That(WorkerMoves.AngleTo(1, 1, 0, 1, -3), Is.EqualTo(0).Within(1e-9), "ahead is -z");
            Assert.That(WorkerMoves.AngleTo(0, 0, 0, -1, 0), Is.EqualTo(Math.PI / 2).Within(1e-9));
            var yaw = PlayerMotion.YawTowards(2, 3, -4, 5);
            Assert.That(WorkerMoves.AngleTo(2, 3, yaw, -4, 5), Is.EqualTo(0).Within(1e-9));
        }
    }
}
