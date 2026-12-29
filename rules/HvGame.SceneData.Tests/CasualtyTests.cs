#nullable enable

using System.Numerics;
using HvGame.GodotTests;
using HvGame.SceneData;
using NUnit.Framework;
using Three = HvGame.Stations;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-417: the casualty of C10 stands, falls and lies as in version 3, on the bones that Unity has.</summary>
    public class CasualtyTests
    {
        private static readonly WorkerGlb Glb = new();
        private static readonly SceneCasualty Casualty = SceneFixtures.Scene.Casualty;

        /// <summary>The bones as glTFast makes them: the model mirrored at x = 0 and not turned round.</summary>
        private static List<(Vector3 At, Quaternion Turn)> InUnity() => Glb.Bones.Select(b =>
        {
            var half = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI); // the reader has turned the model to face -z
            var (at, turn) = (Vector3.Transform(b.At, half), half * b.Turn);
            return (new Vector3(-at.X, at.Y, at.Z), new Quaternion(turn.X, -turn.Y, -turn.Z, turn.W));
        }).ToList();

        private static List<RigBone> Bones() => InUnity()
            .Select((b, i) => new RigBone(Glb.Bones[i].Name, Glb.Bones[i].Parent, WorkerBones.At(b.At), WorkerBones.FromUnity(b.Turn))).ToList();

        private static double Angle(Quaternion a, Quaternion b) => 1 - Math.Abs(Quaternion.Dot(a, b));

        [Test]
        public void TheBonesOfUnityAreVersion3s()
        {
            foreach (var (ours, theirs) in Bones().Zip(Glb.Bones))
            {
                Assert.That(Vector3.Distance(ours.At, theirs.At), Is.LessThan(1e-5), ours.Name);
                Assert.That(Angle(ours.Turn, theirs.Turn), Is.LessThan(1e-5), ours.Name);
            }
            foreach (var bone in InUnity())
            {
                Assert.That(Angle(WorkerBones.ToUnity(WorkerBones.FromUnity(bone.Turn)), bone.Turn), Is.LessThan(1e-5));
            }
        }

        [Test]
        public void EveryPoseAndTheWayIntoItIsVersion3s()
        {
            var ours = new CasualtyRig(Casualty, Bones());
            var theirs = new Three.CasualtyRig(Glb.Bones);
            foreach (var state in Enum.GetValues<CasualtyState>())
            {
                foreach (var share in new[] { 0, 0.25f, 0.5f, 0.75f, 1 })
                {
                    ours.Show(state, share);
                    theirs.Show((Three.CasualtyState)state, share);
                    for (var i = 0; i < Glb.Bones.Count; i++)
                    {
                        var (a, b) = (ours.Global(i), theirs.Global(i));
                        Assert.That(Vector3.Distance(a.At, b.At), Is.LessThan(5e-4), $"{state} {share} {Glb.Bones[i].Name}");
                        Assert.That(Angle(a.Turn, b.Turn), Is.LessThan(1e-4), $"{state} {share} {Glb.Bones[i].Name}");
                    }
                }
            }
        }

        [Test]
        public void ItShakesWithSparksUntilTheSupplyIsOff()
        {
            var ours = new CasualtyMotion(Casualty, new Random(7));
            var theirs = new Three.CasualtyMotion(new Random(7));
            var bursts = 0;
            var before = false;
            for (var i = 1; i <= 900; i++) // fifteen seconds
            {
                ours.Update(1 / 60.0, i / 60.0);
                theirs.Update(1 / 60.0, i / 60.0);
                Assert.That((ours.ShakeX, ours.ShakeRoll, ours.Sparks.Visible, ours.Sparks.Opacity),
                    Is.EqualTo((theirs.ShakeX, theirs.ShakeRoll, theirs.Sparks.Visible, theirs.Sparks.Opacity)));
                bursts += ours.Sparks.Flash && !before ? 1 : 0;
                before = ours.Sparks.Flash;
            }
            Assert.That(bursts, Is.InRange(3, 10), "one flash in 1.5 to 4 seconds (WCAG 2.3.1: at most three a second)");
            ours.Go("down");
            ours.Update(0.45, 15);
            Assert.That(ours.Share, Is.EqualTo(0.25).Within(1e-6), "it falls faster and faster for 0.9 s");
            Assert.That((ours.ShakeX, ours.ShakeRoll, ours.Sparks.Visible), Is.EqualTo((0.0, 0.0, false)));
            ours.Go("down");
            ours.Update(0.45, 15.5);
            Assert.That(ours.Share, Is.EqualTo(1), "the same pose again does not start again");
        }

        [Test]
        public void WithReduceFlashingTheSparksStandStill()
        {
            var motion = new CasualtyMotion(Casualty, new Random(7));
            for (var i = 1; i <= 600; i++)
            {
                motion.Update(1 / 60.0, i / 60.0, true);
                Assert.That((motion.Sparks.Visible, motion.Sparks.Flash, motion.Sparks.Opacity), Is.EqualTo((true, false, SparkBursts.SteadyOpacity)));
            }
        }

        [Test]
        public void ItWearsItsOwnClothes()
        {
            foreach (var (material, head) in new[] { ("Worker_Yellow", true), ("Worker_Yellow", false), ("Worker_Vest", false), ("LightBrown", false), ("Brown", false), ("Brown2", false), ("Skin", false) })
            {
                Assert.That(CasualtyRig.Paint(material, head), Is.EqualTo(Three.CasualtyRig.Paint(material, head)), material);
            }
        }
    }
}
