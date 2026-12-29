#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>
    /// Where an electrocuted worker falls, pure: away from the live part if there is room to lie, else turned to the nearest
    /// free direction, so that the body lies neither in a housing nor in the fence; from a ladder it drops to the ground. Also
    /// the side from which the third-person camera has a free view of the body. Display only: the rules' position does not
    /// change. Version 3's class of the same name, which <c>dotnet test rules</c> compares it with, so angles are in version 3's frame of the player:
    /// the pool's axes turned about y, radians; 0 faces the player's view, −z. <see cref="PlayerView"/> converts them.
    /// </summary>
    public sealed class FallPlan
    {
        private FallPlan(double facing, double turn, double back, double elevation, double cameraTurn)
        {
            Facing = facing;
            Turn = turn;
            Back = back;
            Elevation = elevation;
            CameraTurn = cameraTurn;
        }

        /// <summary>Direction of the part that struck.</summary>
        public double Facing { get; }

        /// <summary>Turn of the body during the fall; it falls backwards from <c>Facing + Turn</c>.</summary>
        public double Turn { get; }

        /// <summary>How far the feet are thrown back, metres.</summary>
        public double Back { get; }

        /// <summary>Height of the feet when struck (on a ladder), metres.</summary>
        public double Elevation { get; }

        /// <summary>Turn of the third-person camera around the body.</summary>
        public double CameraTurn { get; }

        /// <summary>The lying body reaches from here (the feet) ...</summary>
        public const double FeetM = -0.25;

        /// <summary>... to here (the head), metres behind the thrown feet (Worker.glb's Death clip).</summary>
        public const double HeadM = 1.45;

        /// <summary>Half the width kept free for the lying body, metres.</summary>
        public const double HalfWidthM = 0.3;

        /// <summary>The camera looks for this much free room behind the body, metres.</summary>
        public const double CameraRoomM = 4.2;

        private const double ViewBlockingHeightM = 1.0; // lower things do not hide the body from the raised camera
        private static readonly double[] Throws = { ElectrocutionLook.ThrownBackM, 0.8, 0.5, 0.2, 1.5, 2.0 };

        /// <summary>A fall straight back with nothing in the way.</summary>
        public static FallPlan Free(double facing, double elevation = 0) => new FallPlan(facing, 0, ElectrocutionLook.ThrownBackM, elevation, 0);

        /// <summary>Middle of the lying body in the rig's frame (x, z).</summary>
        public (double X, double Z) Middle => Along(Facing + Turn, Back + (FeetM + HeadM) / 2);

        /// <summary>
        /// The direction of (<paramref name="px"/>, <paramref name="pz"/>) seen from the feet at (x, z) looking along
        /// <paramref name="yaw"/> (player.js <c>angleTo</c>): 0 = straight ahead, positive = left.
        /// </summary>
        public static double AngleTo(double x, double z, double yaw, double px, double pz)
        {
            double dx = px - x, dz = pz - z, c = Math.Cos(yaw), s = Math.Sin(yaw);
            return Math.Atan2(-(dx * c - dz * s), -(dx * s + dz * c));
        }

        /// <summary>
        /// The fall of a worker at (<paramref name="x"/>, <paramref name="z"/>) looking along <paramref name="yaw"/>, struck
        /// from <paramref name="facing"/>, among the footprints of <paramref name="mover"/>.
        /// </summary>
        public static FallPlan For(FootprintMover mover, double yaw, double facing, double elevation)
        {
            var (x, z) = (mover.X, mover.Z);
            var best = Free(facing, elevation);
            var most = double.NegativeInfinity;
            foreach (var turn in Turns(Math.PI))
            {
                foreach (var back in Throws)
                {
                    var room = Room(mover, x, z, yaw + facing + turn, back);
                    if (room > most + 1e-9)
                    {
                        (best, most) = (new FallPlan(facing, turn, back, elevation, 0), room);
                    }
                    if (most >= HalfWidthM)
                    {
                        return best.With(Camera(mover, yaw, best));
                    }
                }
            }
            return best.With(Camera(mover, yaw, best));
        }

        /// <summary>
        /// Least distance of the lying body's axis to a footprint, metres, at most <see cref="HalfWidthM"/>; negative if
        /// it lies in one or would pass through one on the way (it may leave the one it starts in: a ladder's plinth).
        /// </summary>
        public static double Room(FootprintMover mover, double x, double z, double heading, double back)
        {
            var room = HalfWidthM;
            var left = false;
            for (var s = 0.0; s <= back + HeadM + 1e-9; s += 0.05)
            {
                var (dx, dz) = Along(heading, s);
                var clear = Clear(mover, x + dx, z + dz, 0);
                left |= clear >= 0;
                if (s >= back + FeetM)
                {
                    room = Math.Min(room, clear);
                }
                else if (left && clear < 0)
                {
                    room = Math.Min(room, -1 + s / 10); // through a wall: worse than touching it
                }
            }
            return room;
        }

        private FallPlan With(double cameraTurn) => new FallPlan(Facing, Turn, Back, Elevation, cameraTurn);

        private static double Camera(FootprintMover mover, double yaw, FallPlan plan)
        {
            var (mx, mz) = plan.Middle;
            var (c, s) = (Math.Cos(yaw), Math.Sin(yaw));
            var (x, z) = (mover.X + mx * c + mz * s, mover.Z - mx * s + mz * c);
            var (best, most) = (0.0, -1.0);
            foreach (var turn in Turns(Math.PI * 2 / 3))
            {
                var free = 0.0;
                while (free < CameraRoomM)
                {
                    var (dx, dz) = Along(yaw + turn, free + 0.1);
                    if (Clear(mover, x + dx, z + dz, ViewBlockingHeightM) < 0.15)
                    {
                        break;
                    }
                    free += 0.1;
                }
                if (free > most + 0.3)
                {
                    (best, most) = (turn, free);
                }
                if (most >= CameraRoomM)
                {
                    break;
                }
            }
            return best;
        }

        /// <summary>0, then steps of 15 degrees to either side up to <paramref name="limit"/>.</summary>
        private static IEnumerable<double> Turns(double limit)
        {
            yield return 0;
            for (var turn = Math.PI / 12; turn <= limit + 1e-9; turn += Math.PI / 12)
            {
                yield return turn;
                yield return -turn;
            }
        }

        private static (double X, double Z) Along(double heading, double metres) => (Math.Sin(heading) * metres, Math.Cos(heading) * metres);

        private static double Clear(FootprintMover mover, double x, double z, double minHeight) => mover.Obstacles
            .Where(b => b.Max.Y >= minHeight)
            .Select(b => FootprintMover.FootprintDistance(x, z, b))
            .Append(mover.Limit + 0.3 - Math.Max(Math.Abs(x), Math.Abs(z)))
            .Min();
    }
}
