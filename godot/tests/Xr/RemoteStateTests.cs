using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using HvGame.Simulated;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-425: the packet for Monado's remote driver, field by field as <c>r_interface.h</c> of v25.0.0 lays it out.</summary>
    [TestFixture]
    public class RemoteStateTests
    {
        private const int Head = 8 + 2 * 48, Left = 8 + 128, Right = Left + 120;

        private static float At(byte[] bytes, int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(offset));

        [Test]
        public void TheHeadAndItsViewsLieWhereMonadoReadsThem()
        {
            var bytes = new RemoteState { Head = new RemotePose(new Vector3(1, 2, 3), new Quaternion(0.1f, 0.2f, 0.3f, 0.4f)) }.ToBytes();
            Assert.That(bytes, Has.Length.EqualTo(376));
            Assert.That(Encoding.ASCII.GetString(bytes, 0, 8), Is.EqualTo("mndrmt3\0"));
            Assert.That(Enumerable.Range(0, 7).Select(i => At(bytes, Head + 4 * i)), Is.EqualTo(new[] { 0.1f, 0.2f, 0.3f, 0.4f, 1, 2, 3 }));
            Assert.That(bytes[Head + 28], Is.EqualTo(1)); // per_view_data_valid
            var (across, up) = ((float)Math.Atan(RemoteState.TanAcross), (float)Math.Atan(RemoteState.TanUp));
            foreach (var (view, x) in new[] { (8, -0.0315f), (8 + 48, 0.0315f) })
            {
                Assert.That(Enumerable.Range(0, 4).Select(i => At(bytes, view + 4 * i)), Is.EqualTo(new[] { -across, across, up, -up }));
                Assert.That(At(bytes, view + 16 + 12), Is.EqualTo(1f)); // no turn: w
                Assert.That(At(bytes, view + 32), Is.EqualTo(x).Within(1e-6));
            }
        }

        [Test]
        public void TheHandsLieWhereMonadoReadsThem()
        {
            var state = new RemoteState();
            state.Left.Pose = new RemotePose(new Vector3(4, 5, 6), Quaternion.Identity);
            state.Left.Stick = new Vector2(0.25f, 1);
            state.Left.System = true;
            state.Right.Trigger = 1;
            var bytes = state.ToBytes();
            Assert.That(new[] { At(bytes, Left + 12), At(bytes, Left + 16), At(bytes, Left + 20), At(bytes, Left + 24) }, Is.EqualTo(new[] { 1f, 4, 5, 6 }));
            const int trigger = 28 + 24 + 20, stick = trigger + 12, flags = 104;
            Assert.That((At(bytes, Left + trigger), At(bytes, Right + trigger)), Is.EqualTo((0f, 1f)));
            Assert.That((At(bytes, Left + stick), At(bytes, Left + stick + 4)), Is.EqualTo((0.25f, 1f)));
            Assert.That((bytes[Left + flags + 1], bytes[Right + flags + 1]), Is.EqualTo(((byte)1, (byte)1))); // active
            state.Left.Active = false;
            Assert.That((state.ToBytes()[Left + flags + 1], state.ToBytes()[Right + flags + 1]), Is.EqualTo(((byte)0, (byte)1)));
            Assert.That((bytes[Left + flags + 2], bytes[Right + flags + 2]), Is.EqualTo(((byte)1, (byte)0))); // system button
            Assert.That((bytes[Left + flags + 8], bytes[Right + flags + 8]), Is.EqualTo(((byte)0, (byte)1))); // trigger click
        }

        [TestCase(0.5)]
        [TestCase(3)]
        [TestCase(4.5)]
        public void TheThrowComesDownAtTheSpot(double distance)
        {
            const double height = 1.2;
            var slope = Throw.Slope(distance, height, TeleportArc.Speed, TeleportArc.Gravity)!.Value;
            var length = Math.Sqrt(1 + slope * slope);
            var arc = new List<(double X, double Y, double Z)>();
            Assert.That(TeleportArc.Fill(arc, 0, height, 0, 1 / length, slope / length, 0), Is.True);
            Assert.That(arc[^1].X, Is.EqualTo(distance).Within(0.05));
        }

        [Test]
        public void ASpotTooFarAwayHasNoThrow() => Assert.That(Throw.Slope(12, 1.2, TeleportArc.Speed, TeleportArc.Gravity), Is.Null);
    }
}
