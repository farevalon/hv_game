#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>What the C10 casualty does (stations.js:340 <c>victim</c>, <c>state</c>).</summary>
    public enum CasualtyState
    {
        /// <summary>Rigid, one fist clenched on the live busbar.</summary>
        Stuck,

        /// <summary>The supply is off: collapsed on the back.</summary>
        Down,

        /// <summary>The same, head tilted back to check the breathing.</summary>
        Airway,

        /// <summary>On the side, in the recovery position.</summary>
        Recovery,
    }

    /// <summary>A jointed part of the figure, along its pivot's +z.</summary>
    public enum CasualtyJoint
    {
        /// <summary>From the hips to the neck.</summary>
        Torso,

        /// <summary>From the neck.</summary>
        Head,

        /// <summary>Right upper arm.</summary>
        UpperR,

        /// <summary>Right forearm and fist.</summary>
        ForeR,

        /// <summary>Left upper arm.</summary>
        UpperL,

        /// <summary>Left forearm and fist.</summary>
        ForeL,

        /// <summary>Right thigh.</summary>
        ThighR,

        /// <summary>Right shin and shoe.</summary>
        ShinR,

        /// <summary>Left thigh.</summary>
        ThighL,

        /// <summary>Left shin and shoe.</summary>
        ShinL,
    }

    /// <summary>A box of the figure on a joint: its cross-section, where it starts along the joint, its length and look.</summary>
    public readonly record struct CasualtyBox(CasualtyJoint Joint, float W, float D, float From, float Length, Look Look);

    /// <summary>
    /// The C10 casualty as pure data (stations.js:496-640 <c>CASUALTY_POSES</c>, <c>casualty()</c>): poses by joint
    /// directions in the figure's frame (feet at the origin, facing −z towards the panel, right hand at +x), blended by
    /// quaternions, and the boxes that hang on the joints. This is v1's box figure, shown only without
    /// Worker.glb; else <see cref="CasualtyRig"/> puts the rigged worker into the same poses. Each pose is lifted so that no box is below the floor, as v1 does
    /// with the model.
    /// </summary>
    public sealed class CasualtyFigure
    {
        /// <summary>The figure stands this far in front of the panel (stations.js:351).</summary>
        public const float StandZ = 0.55f;

        /// <summary>Where the palm meets the busbar in <see cref="CasualtyState.Stuck"/>, figure frame: the sparks' origin.</summary>
        public static readonly Vector3 Contact = new(0.125f, 1.5f, -0.628f);

        // stations.js:523 LIMB.
        private const float Upper = 0.3f, Fore = 0.24f, Thigh = 0.45f, Shin = 0.42f, Torso = 0.55f, Shoulder = 0.17f, Hip = 0.09f;

        /// <summary>The balls on the head joint of the box figure: the face and the hard hat (a half ball), radius and place along the joint, metres.</summary>
        public const float FaceR = 0.105f, FaceAt = 0.15f, HatR = 0.12f, HatAt = 0.18f;

        private static readonly int Joints = Enum.GetValues<CasualtyJoint>().Length;

        /// <summary>The boxes of the figure (the head and the hard hat are spheres, added by the builder).</summary>
        public static readonly IReadOnlyList<CasualtyBox> Boxes = new[]
        {
            new CasualtyBox(CasualtyJoint.Torso, 0.38f, 0.22f, 0, Torso, PoolLooks.CasualtyVest),
            new CasualtyBox(CasualtyJoint.Head, 0.07f, 0.07f, 0, 0.06f, PoolLooks.Skin),
            new CasualtyBox(CasualtyJoint.UpperR, 0.095f, 0.095f, 0, Upper, PoolLooks.CasualtyShirt),
            new CasualtyBox(CasualtyJoint.ForeR, 0.085f, 0.085f, 0, Fore, PoolLooks.CasualtyShirt),
            new CasualtyBox(CasualtyJoint.ForeR, 0.085f, 0.085f, Fore, 0.085f, PoolLooks.Skin),
            new CasualtyBox(CasualtyJoint.UpperL, 0.095f, 0.095f, 0, Upper, PoolLooks.CasualtyShirt),
            new CasualtyBox(CasualtyJoint.ForeL, 0.085f, 0.085f, 0, Fore, PoolLooks.CasualtyShirt),
            new CasualtyBox(CasualtyJoint.ForeL, 0.085f, 0.085f, Fore, 0.085f, PoolLooks.Skin),
            new CasualtyBox(CasualtyJoint.ThighR, 0.13f, 0.13f, 0, Thigh, PoolLooks.CasualtyTrousers),
            new CasualtyBox(CasualtyJoint.ShinR, 0.11f, 0.11f, 0, Shin, PoolLooks.CasualtyTrousers),
            new CasualtyBox(CasualtyJoint.ShinR, 0.12f, 0.12f, Shin, 0.07f, PoolLooks.Shoe),
            new CasualtyBox(CasualtyJoint.ThighL, 0.13f, 0.13f, 0, Thigh, PoolLooks.CasualtyTrousers),
            new CasualtyBox(CasualtyJoint.ShinL, 0.11f, 0.11f, 0, Shin, PoolLooks.CasualtyTrousers),
            new CasualtyBox(CasualtyJoint.ShinL, 0.12f, 0.12f, Shin, 0.07f, PoolLooks.Shoe),
        };

        private static readonly Dictionary<CasualtyState, Pose> Poses = new()
        {
            [CasualtyState.Stuck] = new Pose(new(0, 0.93f, 0), 0, new Vector3[]
            {
                new(0, 1, -0.05f), new(0, 0.96f, 0.28f), // head pressed back
                new(0, 0.061f, -0.581f), new(0, 0.061f, -0.581f), // rigid, straight arm: fist on the busbar
                new(-0.12f, -1, 0.12f), new(0.25f, 0.6f, -0.75f), // flexor cramp: fist clenched at the chest
                new(0.05f, -1, 0), new(0.04f, -1, 0.02f), new(-0.05f, -1, 0), new(-0.04f, -1, 0.02f),
            }),
            [CasualtyState.Down] = new Pose(new(0, 0.11f, 0.45f), 0, OnTheBack(new(0.25f, 0.1f, 1))),
            [CasualtyState.Airway] = new Pose(new(0, 0.11f, 0.45f), 0, OnTheBack(new(0, -0.05f, 1))),
            [CasualtyState.Recovery] = new Pose(new(0.1f, 0.21f, 0.4f), MathF.PI / 2, new Vector3[]
            {
                new(0, 0, 1), new(0.3f, -0.7f, 1), // on the left side, facing -x, the head tilted back
                new(-0.8f, -0.6f, -0.1f), new(0.15f, 0, 1), // the upper hand under the cheek
                new(-1, -0.35f, 0.3f), new(-0.35f, -0.1f, 1),
                new(-0.75f, -0.66f, 0.1f), new(0, -0.05f, -1), new(0, -0.12f, -1), new(0, -0.1f, -1),
            }),
        };

        private readonly Vector3[] _at = new Vector3[Joints];
        private Pose _pose;

        /// <summary>The figure in <see cref="CasualtyState.Stuck"/>.</summary>
        public CasualtyFigure()
        {
            _pose = Poses[CasualtyState.Stuck];
            Place(_pose);
        }

        /// <summary>Height added so that no box of the pose is below the floor, metres (blended between poses, as v1).</summary>
        public float Lift => _pose.Lift ?? 0;

        /// <summary>The joint's origin (figure frame, without <see cref="Lift"/>).</summary>
        public Vector3 At(CasualtyJoint joint) => _at[(int)joint];

        /// <summary>The joint's rotation: its +z is the direction of the part.</summary>
        public Quaternion Turn(CasualtyJoint joint) => _pose.Turns[(int)joint];

        /// <summary>The current pose, to blend from.</summary>
        internal Pose Current => _pose;

        internal static Pose PoseOf(CasualtyState state) => Poses[state];

        /// <summary>The pose a share <paramref name="k"/> of the way from <paramref name="a"/> to <paramref name="b"/>.</summary>
        internal void Blend(Pose a, Pose b, float k) => Place(k >= 1 ? b : new Pose(Vector3.Lerp(a.Hips, b.Hips, k),
            a.Turns.Select((q, i) => Quaternion.Slerp(q, b.Turns[i], k)).ToArray(),
            (a.Lift ?? 0) + (LiftOf(b) - (a.Lift ?? 0)) * k));

        /// <summary>The lift of a pose of <see cref="Poses"/>, measured once by placing the figure in it.</summary>
        private float LiftOf(Pose pose)
        {
            if (pose.Lift == null)
            {
                Place(pose);
            }
            return pose.Lift!.Value;
        }

        private static Vector3[] OnTheBack(Vector3 head) => new Vector3[]
        {
            new(0, 0, 1), head, // legs bent towards the panel (feet clear of it), arms limp
            new(0.8f, -0.1f, 0.4f), new(0.6f, -0.1f, -0.6f), new(-0.85f, -0.1f, 0.3f), new(-0.3f, -0.1f, 0.9f),
            new(0.15f, 0.45f, -0.89f), new(0.05f, -0.45f, -0.89f), new(-0.15f, 0.6f, -0.8f), new(-0.05f, -0.6f, -0.8f),
        };

        private void Place(Pose pose)
        {
            _pose = pose;
            Vector3 Axis(CasualtyJoint j) => Vector3.Transform(Vector3.UnitZ, pose.Turns[(int)j]);
            var side = Vector3.Transform(Vector3.UnitX, pose.Turns[(int)CasualtyJoint.Torso]);
            var spine = Axis(CasualtyJoint.Torso);
            _at[(int)CasualtyJoint.Torso] = pose.Hips;
            var neck = pose.Hips + spine * Torso;
            _at[(int)CasualtyJoint.Head] = neck;
            var shoulders = neck - spine * 0.06f;
            void Limb(CasualtyJoint first, CasualtyJoint second, Vector3 from, float length)
            {
                _at[(int)first] = from;
                _at[(int)second] = from + Axis(first) * length;
            }
            Limb(CasualtyJoint.UpperR, CasualtyJoint.ForeR, shoulders + side * Shoulder, Upper);
            Limb(CasualtyJoint.UpperL, CasualtyJoint.ForeL, shoulders - side * Shoulder, Upper);
            Limb(CasualtyJoint.ThighR, CasualtyJoint.ShinR, pose.Hips + side * Hip, Thigh);
            Limb(CasualtyJoint.ThighL, CasualtyJoint.ShinL, pose.Hips - side * Hip, Thigh);
            pose.Lift ??= Math.Max(0, -Boxes.Min(Lowest));
        }

        /// <summary>Height of the lowest corner of a box, without <see cref="Lift"/>.</summary>
        public float Lowest(CasualtyBox box)
        {
            var turn = Turn(box.Joint);
            float Drop(Vector3 half) => MathF.Abs(Vector3.Transform(half, turn).Y);
            var centre = At(box.Joint) + Vector3.Transform(new Vector3(0, 0, box.From + box.Length / 2), turn);
            return centre.Y - Drop(new(box.W / 2, 0, 0)) - Drop(new(0, box.D / 2, 0)) - Drop(new(0, 0, box.Length / 2));
        }

        /// <summary>Hips position and one rotation per joint (the form the blend interpolates).</summary>
        internal sealed class Pose
        {
            internal Pose(Vector3 hips, float roll, Vector3[] directions)
                : this(hips, directions.Select(d => FromZ(Vector3.Normalize(d))).ToArray())
            {
                // The torso also rolls about its own axis.
                Turns[0] *= Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll);
            }

            internal Pose(Vector3 hips, Quaternion[] turns, float? lift = null)
            {
                Hips = hips;
                Turns = turns;
                Lift = lift;
            }

            internal Vector3 Hips { get; }

            internal Quaternion[] Turns { get; }

            /// <summary>Height to add, or null until the figure was placed in the pose.</summary>
            internal float? Lift { get; set; }

            /// <summary>three.js <c>setFromUnitVectors(+z, to)</c>; no pose points a joint exactly at −z.</summary>
            private static Quaternion FromZ(Vector3 to)
            {
                var axis = Vector3.Cross(Vector3.UnitZ, to);
                return Quaternion.Normalize(new Quaternion(axis, 1 + to.Z));
            }
        }
    }

    /// <summary>
    /// The casualty over time (stations.js <c>s.animate</c>): the blend into the next pose, the fine tremor of a
    /// sustained cramp while the current flows, and the sparks at the fist. Pure; <c>CasualtyEffect</c> shows it.
    /// </summary>
    public sealed class CasualtyMotion
    {
        private CasualtyFigure.Pose _from;
        private CasualtyFigure.Pose _to;
        private double _progress = 1;
        private double _seconds = 1;

        /// <summary>A casualty stuck to the busbar; <paramref name="random"/> times and throws the sparks.</summary>
        public CasualtyMotion(Random random)
        {
            Sparks = new SparkBursts(random);
            _from = _to = Figure.Current;
        }

        /// <summary>The posed figure.</summary>
        public CasualtyFigure Figure { get; } = new();

        /// <summary>The sparks at the fist.</summary>
        public SparkBursts Sparks { get; }

        /// <summary>What the casualty does now.</summary>
        public CasualtyState State { get; private set; } = CasualtyState.Stuck;

        /// <summary>Share of the way into <see cref="State"/>, 0..1, eased.</summary>
        public float Share { get; private set; } = 1;

        /// <summary>Sideways shake, metres (about 2 mm at 9.3 Hz while stuck).</summary>
        public double ShakeX { get; private set; }

        /// <summary>Shake about z, radians (about 0.3 degrees at 12.7 Hz while stuck).</summary>
        public double ShakeRoll { get; private set; }

        /// <summary>Starts the move into <paramref name="next"/> (seconds as stations.js <c>go</c>).</summary>
        public void Go(CasualtyState next)
        {
            _from = Figure.Current;
            _to = CasualtyFigure.PoseOf(next);
            _progress = 0;
            _seconds = SecondsTo(next);
            State = next;
            Share = 0;
        }

        /// <summary>How long the move into <paramref name="next"/> takes, seconds.</summary>
        public static double SecondsTo(CasualtyState next) => next switch { CasualtyState.Down => 0.9, CasualtyState.Airway => 0.5, _ => 0.8 };

        /// <summary>One frame of <paramref name="dt"/> seconds at time <paramref name="t"/>; <paramref name="reduced"/>: "Reduce flashing".</summary>
        public void Update(double dt, double t, bool reduced = false)
        {
            if (_progress < 1)
            {
                _progress = Math.Min(1, _progress + dt / _seconds);
                var p = _progress;
                Share = (float)(State == CasualtyState.Down ? p * p : p * p * (3 - 2 * p)); // a fall accelerates
                Figure.Blend(_from, _to, Share);
            }
            var stuck = State == CasualtyState.Stuck;
            ShakeX = stuck ? 0.002 * Math.Sin(t * 2 * Math.PI * 9.3) : 0;
            ShakeRoll = stuck ? 0.005 * Math.Sin(t * 2 * Math.PI * 12.7 + 1.1) : 0;
            Sparks.Update(dt, stuck, reduced);
        }
    }

    /// <summary>
    /// Tiny spark bursts at one point (stations.js:450 <c>sparkBursts</c>): every 1.5-4 s while on, 4-6 sparks fly out
    /// mostly sideways along the panel face at no more than 0.8 m/s for at most 0.15 s, with one small flash at the start.
    /// Pure.
    /// </summary>
    public sealed class SparkBursts
    {
        /// <summary>Sparks at most.</summary>
        public const int Max = 6;

        private readonly Random _random;
        private readonly Vector3[] _velocity = new Vector3[Max];
        private double _life;
        private double _total = 1;
        private double _wait = 0.3;

        /// <summary>No burst yet; the first comes after 0.3 s.</summary>
        public SparkBursts(Random random)
        {
            _random = random;
        }

        /// <summary>Sparks of the current burst.</summary>
        public int Count { get; private set; }

        /// <summary>Their positions from the contact point, metres (the first <see cref="Count"/> count).</summary>
        public Vector3[] Positions { get; } = new Vector3[Max];

        /// <summary>Their warmth: 0 yellow (0xfff3a0) to 1 orange (0xff8a1a).</summary>
        public float[] Warmth { get; } = new float[Max];

        /// <summary>A burst is showing.</summary>
        public bool Visible { get; private set; }

        /// <summary>The flash at the start of a burst is showing.</summary>
        public bool Flash { get; private set; }

        /// <summary>Opacity of the sparks.</summary>
        public double Opacity { get; private set; }

        /// <summary>Opacity of the steady sparks.</summary>
        public const double SteadyOpacity = 0.35;

        private static readonly Vector3[] Steady = { new(-0.03f, 0.01f, 0.01f), new(0.025f, 0.02f, 0.015f), new(-0.012f, 0.03f, 0.01f), new(0.035f, -0.005f, 0.01f) };

        /// <summary>
        /// One frame; not <paramref name="on"/> ends a burst at once. With <paramref name="reduced"/> a few faint sparks stand still
        /// at the fist, without a flash: they still show that the current flows.
        /// </summary>
        public void Update(double dt, bool on, bool reduced = false)
        {
            if (on && reduced)
            {
                _life = 0;
                (Visible, Flash, Opacity, Count) = (true, false, SteadyOpacity, Steady.Length);
                Steady.CopyTo(Positions, 0);
                Array.Clear(Warmth);
                return;
            }
            if (!on)
            {
                _life = 0;
                Visible = Flash = false;
                return;
            }
            _wait -= dt;
            if (_wait <= 0)
            {
                _wait = 1.5 + _random.NextDouble() * 2.5;
                _life = _total = 0.1 + _random.NextDouble() * 0.05;
                Count = 4 + _random.Next(3);
                for (var i = 0; i < Count; i++)
                {
                    float Next(double from, double span) => (float)(from + _random.NextDouble() * span);
                    var side = _random.Next(2) == 0 ? -1 : 1;
                    var v = new Vector3(side * Next(0.5, 0.5), Next(-0.1, 0.4), Next(0, 0.2));
                    _velocity[i] = Vector3.Normalize(v) * Next(0.4, 0.4);
                    Positions[i] = Vector3.Zero;
                    Warmth[i] = Next(0, 1);
                }
            }
            _life -= dt;
            Visible = _life > 0;
            Flash = Visible && _total - _life < 0.05;
            if (!Visible)
            {
                return;
            }
            Opacity = Math.Min(1, _life / _total + 0.3);
            for (var i = 0; i < Count; i++)
            {
                _velocity[i].Y -= (float)(9.81 * dt);
                Positions[i] += _velocity[i] * (float)dt;
            }
        }
    }
}
