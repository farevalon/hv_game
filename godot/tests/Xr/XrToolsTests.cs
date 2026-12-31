#nullable enable

using System.Linq;
using System.Numerics;
using HvGame.Player;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.Tests.Xr
{
    /// <summary>The tools in the hand of the headset (T-529).</summary>
    public class XrToolsTests
    {
        /// <summary>The points of the tool in the frame of the ray: it starts at the origin and runs along -z, +y is up.</summary>
        private static Vector3[] Held(string id)
        {
            var (up, turn) = XrTools.Pose(id);
            return ToolMesh.Of(HandTools.Of(id)).Points
                .Select(p => Vector3.Transform(p, Matrix4x4.CreateRotationX((float)turn)) + new Vector3(0, (float)up, 0)).ToArray();
        }

        [TestCase("insulating_cover")]
        [TestCase("grp_ladder")]
        [TestCase("aluminium_ladder")]
        public void ALargeToolHangsBelowTheRay(string id)
        {
            var points = Held(id);
            // In front of the hand nothing of it stands higher than a hand above the ray.
            Assert.That(points.Where(p => p.Z < 0).Max(p => p.Y), Is.LessThan(0.09));
            Assert.That(points.Min(p => p.Y), Is.LessThan(-0.15));
            Assert.That(points.Min(p => p.Length()), Is.LessThan(0.05), "it is in the hand");
        }

        [TestCase("insulated_tools")]
        [TestCase("hv_detector")]
        [TestCase("earthing_set")]
        [TestCase("fuse_tongs")]
        public void TheWorkingEndIsAheadOfTheHand(string id)
        {
            var points = Held(id);
            var end = points.MaxBy(p => p.Length());
            Assert.That(-end.Z, Is.GreaterThan(0.1));
            Assert.That(end.Y, Is.GreaterThan(0.1), "above the ray, not on it");
        }

        [Test]
        public void TheOtherToolsLieInTheHandAsOnTheDesktop()
        {
            foreach (var id in HandTools.Known.Where(id => id is not ("insulating_cover" or "grp_ladder" or "aluminium_ladder" or "insulated_tools")))
            {
                Assert.That(XrTools.Pose(id), Is.EqualTo(HandTools.ViewPose(id)), id);
            }
        }
    }
}
