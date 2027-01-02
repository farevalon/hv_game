#nullable enable

using System;
using System.IO;
using System.Numerics;

namespace HvGame.Simulated
{
    /// <summary>A place and a direction in Monado's room: metres, y up, looking along -z.</summary>
    public readonly record struct RemotePose(Vector3 At, Quaternion Turn);

    /// <summary>One simulated controller.</summary>
    public sealed class RemoteHand
    {
        /// <summary>Where it is; Monado gives the same pose as the grip and as the aim.</summary>
        public RemotePose Pose { get; set; } = new(new Vector3(0, 1.2f, -0.3f), Quaternion.Identity);

        /// <summary>False: it sleeps or is out of sight, and has no pose.</summary>
        public bool Active { get; set; } = true;

        /// <summary>The trigger, 0..1.</summary>
        public float Trigger { get; set; }

        /// <summary>The stick: x right, y forward.</summary>
        public Vector2 Stick { get; set; }

        /// <summary>The system button, which Monado's Touch emulation reports as the menu button.</summary>
        public bool System { get; set; }
    }

    /// <summary>
    /// What the simulated headset and controllers do (T-425), as the packet of Monado's remote driver
    /// (<c>src/xrt/drivers/remote/r_interface.h</c> of v25.0.0, header "mndrmt3": <c>struct r_remote_data</c>, 376 bytes, little endian).
    /// Pure; only the CI job godot-quest-simulated uses it.
    /// </summary>
    public sealed class RemoteState
    {
        /// <summary>The packet's length in bytes.</summary>
        public const int Size = 376;

        /// <summary>Half of the view's width and height as tangents: about 104 x 88 degrees, near the Quest 3's 110 x 96, and 4 : 3 as the null compositor's picture.</summary>
        public const double TanAcross = 1.28, TanUp = 0.96;

        /// <summary>The distance between the eyes, metres.</summary>
        public const float EyesM = 0.063f;

        /// <summary>The middle between the eyes.</summary>
        public RemotePose Head { get; set; } = new(new Vector3(0, 1.6f, 0), Quaternion.Identity);

        /// <summary>The left controller.</summary>
        public RemoteHand Left { get; } = new();

        /// <summary>The right controller.</summary>
        public RemoteHand Right { get; } = new();

        /// <summary>The packet.</summary>
        public byte[] ToBytes()
        {
            var bytes = new byte[Size];
            using var w = new BinaryWriter(new MemoryStream(bytes));
            w.Write("mndrmt3\0"u8);
            foreach (var side in new[] { -0.5f, 0.5f })
            {
                var (across, up) = ((float)Math.Atan(TanAcross), (float)Math.Atan(TanUp));
                foreach (var angle in new[] { -across, across, up, -up }) // left, right, up, down
                {
                    w.Write(angle);
                }
                Pose(w, new RemotePose(new Vector3(side * EyesM, 0, 0), Quaternion.Identity));
                w.Write(0u); // padding
            }
            Pose(w, Head);
            w.Write(1u); // per_view_data_valid and padding
            Hand(w, Left);
            Hand(w, Right);
            return bytes;
        }

        private static void Pose(BinaryWriter w, RemotePose pose)
        {
            var (q, p) = (pose.Turn, pose.At);
            foreach (var value in new[] { q.X, q.Y, q.Z, q.W, p.X, p.Y, p.Z })
            {
                w.Write(value);
            }
        }

        private static void Hand(BinaryWriter w, RemoteHand hand)
        {
            Pose(w, hand.Pose);
            for (var i = 0; i < 6 + 5; i++) // speeds and fingers
            {
                w.Write(0f);
            }
            w.Write(hand.Trigger);
            w.Write(0f); // grip: how far
            w.Write(0f); // grip: how strongly
            w.Write(hand.Stick.X);
            w.Write(hand.Stick.Y);
            w.Write(0f); // trackpad
            w.Write(0f);
            w.Write(0f);
            w.Write(new[]
            {
                false, // hand tracking
                hand.Active,
                hand.System, hand.System,
                false, false, // A
                false, false, // B
                hand.Trigger > 0.9f, hand.Trigger > 0,
                false, hand.Stick != Vector2.Zero,
                false, false, false, false,
            }.AsBytes());
        }
    }

    internal static class Flags
    {
        public static byte[] AsBytes(this bool[] flags) => Array.ConvertAll(flags, f => f ? (byte)1 : (byte)0);
    }

    /// <summary>How to hold the hand so that the teleport's arc comes down at a spot. Pure.</summary>
    public static class Throw
    {
        /// <summary>
        /// The slope (rise over run) of a throw with <paramref name="speed"/> from <paramref name="height"/> metres that lands
        /// <paramref name="distance"/> metres away, the flatter of the two, or null if that is too far.
        /// </summary>
        public static double? Slope(double distance, double height, double speed, double gravity)
        {
            var k = gravity * distance * distance / (2 * speed * speed);
            var root = distance * distance - 4 * k * (k - height);
            return root < 0 || k < 1e-9 ? null : (distance - Math.Sqrt(root)) / (2 * k);
        }
    }
}
