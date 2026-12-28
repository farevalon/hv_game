#nullable enable

using System.Numerics;
using HvGame.Stations;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-372: Worker.glb as C10's casualty: where the posed mesh touches the busbar, the floor and the face.</summary>
    public class CasualtyRigTests
    {
        private static readonly WorkerGlb Glb = new();

        private static CasualtyRig In(params CasualtyState[] states)
        {
            var rig = new CasualtyRig(Glb.Bones);
            foreach (var state in states)
            {
                rig.Show(state, 0);
                rig.Show(state, 1);
            }
            return rig;
        }

        [TestCase(CasualtyState.Stuck)]
        [TestCase(CasualtyState.Down)]
        [TestCase(CasualtyState.Airway)]
        [TestCase(CasualtyState.Recovery)]
        public void EveryPoseLiesOnTheFloor(CasualtyState state)
        {
            var lowest = Glb.Posed(In(state)).Min(v => v.At.Y);
            Assert.That(lowest, Is.EqualTo(0).Within(0.005), $"{state}: change its lift by {-lowest:0.0000}");
        }

        [Test]
        public void TheFistIsOnTheBusbarWithTheArmStraight()
        {
            var rig = In();
            // The lowest busbar in the figure's frame: y 1.45-1.51, z -0.67 to -0.63.
            var knuckles = rig.Global("Middle2.R").At;
            Assert.That(Vector3.Distance(knuckles, new Vector3(0.17f, 1.55f, -0.665f)), Is.LessThan(0.025), $"{knuckles}");
            Vector3 a = rig.Global("UpperArm.R").At, b = rig.Global("LowerArm.R").At, c = rig.Global("Wrist.R").At;
            Assert.That(Vector3.Dot(Vector3.Normalize(b - a), Vector3.Normalize(c - b)), Is.GreaterThan(0.97), "a rigid arm");
            var fist = Glb.Posed(rig).Where(v => Enumerable.Range(0, 4).Any(k => v.Weights[k] > 0.5 && Glb.Bones[v.Joints[k]].Name is
                "Index3.R" or "Middle3.R" or "Ring3.R" or "Index4.R" or "Middle4.R" or "Ring4.R")).ToList();
            Assert.That(fist, Is.Not.Empty);
            Assert.That(fist.Min(v => Vector3.Distance(v.At, CasualtyFigure.Contact)), Is.LessThan(0.12), "at the sparks");
            Assert.That(rig.Global("Head").At.Y, Is.InRange(1.4, 1.75), "standing");
        }

        [Test]
        public void TheUpperHandIsUnderTheCheekInTheRecoveryPosition()
        {
            var rig = In(CasualtyState.Down, CasualtyState.Airway, CasualtyState.Recovery);
            var head = rig.Global("Head").At;
            Assert.That(Vector3.Distance(rig.Global("Middle2.R").At, head + new Vector3(-0.02f, -0.2f, 0.2f)), Is.LessThan(0.05));
            Assert.That(head.Y, Is.LessThan(0.5), "on the ground");
        }

        [Test]
        public void TheFallIsContinuousAndTheMeshStaysInsideTheStation()
        {
            var rig = In();
            var last = rig.Global("Head").At;
            foreach (var state in new[] { CasualtyState.Down, CasualtyState.Airway, CasualtyState.Recovery })
            {
                for (var i = 0; i <= 60; i++)
                {
                    rig.Show(state, i / 60f);
                    var now = rig.Global("Head").At;
                    Assert.That(Vector3.Distance(now, last), Is.LessThan(0.09), $"{state} {i}");
                    last = now;
                    Assert.That(float.IsFinite(rig.Global("Foot.L").At.X), Is.True);
                }
                // The panel's face is 0.55 m behind the figure's origin (z -0.55 plus the bars in front).
                var mesh = Glb.Posed(rig);
                Assert.That(mesh.Min(v => v.At.Z), Is.GreaterThan(-0.62), $"{state}: not inside the panel");
                Assert.That(mesh.Max(v => v.At.Z), Is.LessThan(1.6), $"{state}: near the hit box");
            }
        }

        [Test]
        public void TheClothesAreTheCasualtysAsInStationsJs()
        {
            var js = File.ReadAllText(Path.Combine(Rules.Tests.RepoData.Root, "web", "js", "stations.js"));
            var tint = System.Text.RegularExpressions.Regex.Match(js, @"const CASUALTY_TINT = \{([^}]*)\}").Groups[1].Value;
            var pairs = System.Text.RegularExpressions.Regex.Matches(tint, @"(\w+): 0x([0-9a-f]{6})");
            Assert.That(pairs, Has.Count.EqualTo(5));
            foreach (System.Text.RegularExpressions.Match pair in pairs)
            {
                Assert.That(CasualtyRig.Paint(pair.Groups[1].Value, false), Is.EqualTo(Convert.ToUInt32(pair.Groups[2].Value, 16)), pair.Value);
            }
            Assert.That(CasualtyRig.Paint("Worker_Yellow", true), Is.EqualTo(0xf2f2f2), "white hard hat");
            Assert.That(CasualtyRig.Paint("Skin", false), Is.Null);
        }

        [Test]
        public void AModelWithoutTheBonesIsRefused() =>
            Assert.Throws<ArgumentException>(() => _ = new CasualtyRig(Glb.Bones.Where(b => b.Name != "Neck").Take(3).ToList()));
    }
}
