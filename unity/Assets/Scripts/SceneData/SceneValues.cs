#nullable enable

using System;
using HvGame.Rules;

namespace HvGame.SceneData
{
    // The small values of scene.json, written there as lists of numbers. Metres, in the pool's axes: x right, y up,
    // z towards the gate (right-handed); SceneAxes converts them. Classes, not structs: IL2CPP needs no code of its
    // own for lists of them.

    /// <summary>A point, a direction, or a size (width, height, depth): <c>[x, y, z]</c>.</summary>
    public sealed class Point3
    {
        /// <summary>The origin.</summary>
        public static readonly Point3 Zero = new Point3(0, 0, 0);

        /// <summary>Create a point.</summary>
        public Point3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>x, or the width.</summary>
        public double X { get; }

        /// <summary>y, or the height.</summary>
        public double Y { get; }

        /// <summary>z, or the depth.</summary>
        public double Z { get; }

        /// <summary>Sum of two points.</summary>
        public static Point3 operator +(Point3 a, Point3 b) => new Point3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        /// <inheritdoc />
        public override string ToString() => FormattableString.Invariant($"({X}, {Y}, {Z})");
    }

    /// <summary>Two numbers: x and z on the ground, or x and y in a flat drawing.</summary>
    public sealed class Point2
    {
        /// <summary>Create a pair.</summary>
        public Point2(double a, double b)
        {
            A = a;
            B = b;
        }

        /// <summary>The first number (x, or a width).</summary>
        public double A { get; }

        /// <summary>The second number (z on the ground; y or a height in a flat drawing).</summary>
        public double B { get; }
    }

    /// <summary>A turn: the unit quaternion <c>[x, y, z, w]</c>, v' = q v q⁻¹.</summary>
    public sealed class Turn
    {
        /// <summary>No turn.</summary>
        public static readonly Turn None = new Turn(0, 0, 0, 1);

        /// <summary>Create a turn.</summary>
        public Turn(double x, double y, double z, double w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        /// <summary>x of the quaternion.</summary>
        public double X { get; }

        /// <summary>y of the quaternion.</summary>
        public double Y { get; }

        /// <summary>z of the quaternion.</summary>
        public double Z { get; }

        /// <summary>w of the quaternion.</summary>
        public double W { get; }

        /// <summary>A turn about the vertical, degrees (the pool's <c>facing_deg</c>: 90 turns +z to +x).</summary>
        public static Turn AboutUp(double degrees)
        {
            var half = degrees * Math.PI / 360;
            return new Turn(0, Math.Sin(half), 0, Math.Cos(half));
        }

        /// <summary>The turned point.</summary>
        public Point3 Apply(Point3 p)
        {
            // v + 2w(q x v) + 2 q x (q x v)
            double tx = 2 * (Y * p.Z - Z * p.Y), ty = 2 * (Z * p.X - X * p.Z), tz = 2 * (X * p.Y - Y * p.X);
            return new Point3(
                p.X + W * tx + Y * tz - Z * ty,
                p.Y + W * ty + Z * tx - X * tz,
                p.Z + W * tz + X * ty - Y * tx);
        }

        /// <summary>First <paramref name="b"/>, then <paramref name="a"/> (as a parent's turn times its child's).</summary>
        public static Turn operator *(Turn a, Turn b) => new Turn(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
    }

    /// <summary>A box along the axes: <c>[lowest x, y, z, highest x, y, z]</c>.</summary>
    public sealed class Extent
    {
        /// <summary>Create a box from its corners.</summary>
        public Extent(Point3 low, Point3 high)
        {
            Low = low;
            High = high;
        }

        /// <summary>Lowest corner.</summary>
        public Point3 Low { get; }

        /// <summary>Highest corner.</summary>
        public Point3 High { get; }

        /// <summary>The box as the rules take it.</summary>
        public Box ToRules() => new Box(new Vec3(Low.X, Low.Y, Low.Z), new Vec3(High.X, High.Y, High.Z));

        /// <summary>The box along the axes around this one after <paramref name="pose"/>.</summary>
        public Extent In(ScenePose pose)
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue;
            double x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
            for (var i = 0; i < 8; i++)
            {
                var p = pose.Point(new Point3((i & 1) == 0 ? Low.X : High.X, (i & 2) == 0 ? Low.Y : High.Y, (i & 4) == 0 ? Low.Z : High.Z));
                x0 = Math.Min(x0, p.X);
                y0 = Math.Min(y0, p.Y);
                z0 = Math.Min(z0, p.Z);
                x1 = Math.Max(x1, p.X);
                y1 = Math.Max(y1, p.Y);
                z1 = Math.Max(z1, p.Z);
            }
            return new Extent(new Point3(x0, y0, z0), new Point3(x1, y1, z1));
        }
    }

    /// <summary>A place and a turn: a point p of the thing's own frame is at <c>At + Turn * p</c>.</summary>
    public sealed class ScenePose
    {
        /// <summary>At the origin, not turned.</summary>
        public static readonly ScenePose Origin = new ScenePose(Point3.Zero);

        /// <summary>Create a pose; without <paramref name="turn"/> nothing is turned.</summary>
        public ScenePose(Point3 at, Turn? turn = null)
        {
            At = at;
            Turn = turn ?? Turn.None;
        }

        /// <summary>The place.</summary>
        public Point3 At { get; }

        /// <summary>The turn.</summary>
        public Turn Turn { get; }

        /// <summary>Where a point of this frame is in the parent's frame.</summary>
        public Point3 Point(Point3 local) => At + Turn.Apply(local);

        /// <summary>A child's pose in the frame this pose is given in.</summary>
        public ScenePose Of(ScenePose child) => new ScenePose(Point(child.At), Turn * child.Turn);
    }

    /// <summary>A box that may be turned: <see cref="Pose"/> is its middle. For colliders and aim boxes.</summary>
    public sealed class PlacedBox
    {
        /// <summary>Create a box around the middle <paramref name="pose"/>.</summary>
        public PlacedBox(ScenePose pose, Point3 size)
        {
            Pose = pose;
            Size = size;
        }

        /// <summary>Middle and turn.</summary>
        public ScenePose Pose { get; }

        /// <summary>Width, height, depth.</summary>
        public Point3 Size { get; }

        /// <summary>The box along the axes around it.</summary>
        public Extent Bounds() =>
            new Extent(new Point3(-Size.X / 2, -Size.Y / 2, -Size.Z / 2), new Point3(Size.X / 2, Size.Y / 2, Size.Z / 2)).In(Pose);
    }

    /// <summary>A plant outside the fence: <c>[x, z, height, crown radius]</c>.</summary>
    public sealed class Plant
    {
        /// <summary>Create a plant.</summary>
        public Plant(double x, double z, double height, double crownRadius)
        {
            X = x;
            Z = z;
            Height = height;
            CrownRadius = crownRadius;
        }

        /// <summary>x, metres.</summary>
        public double X { get; }

        /// <summary>z, metres.</summary>
        public double Z { get; }

        /// <summary>Height, metres.</summary>
        public double Height { get; }

        /// <summary>Radius of the crown, metres.</summary>
        public double CrownRadius { get; }
    }

    /// <summary>A rectangle on the ground: <c>[x0, x1, z0, z1]</c> (trench covers, joints, grass fields).</summary>
    public sealed class GroundStrip
    {
        /// <summary>Create a strip.</summary>
        public GroundStrip(double x0, double x1, double z0, double z1)
        {
            X0 = x0;
            X1 = x1;
            Z0 = z0;
            Z1 = z1;
        }

        /// <summary>Lowest x.</summary>
        public double X0 { get; }

        /// <summary>Highest x.</summary>
        public double X1 { get; }

        /// <summary>Lowest z.</summary>
        public double Z0 { get; }

        /// <summary>Highest z.</summary>
        public double Z1 { get; }
    }

    /// <summary>A bar of a pylon: <c>[x, y, z, x, y, z, thickness]</c>.</summary>
    public sealed class TowerMember
    {
        /// <summary>Create a bar.</summary>
        public TowerMember(Point3 from, Point3 to, double thickness)
        {
            From = from;
            To = to;
            Thickness = thickness;
        }

        /// <summary>One end.</summary>
        public Point3 From { get; }

        /// <summary>The other end.</summary>
        public Point3 To { get; }

        /// <summary>Thickness, metres.</summary>
        public double Thickness { get; }
    }
}
