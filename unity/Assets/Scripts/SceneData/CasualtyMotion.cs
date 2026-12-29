#nullable enable

using System;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The casualty over time (stations.js <c>s.animate</c>): the blend into the next pose, the fine tremor of a
    /// sustained cramp while the current flows, and the sparks at the fist. Pure, as version 3's class of the same name;
    /// <c>CasualtyView</c> shows it.
    /// </summary>
    public sealed class CasualtyMotion
    {
        private readonly SceneCasualty _casualty;
        private double _progress = 1;
        private double _seconds = 1;

        /// <summary>A casualty stuck to the busbar; <paramref name="random"/> times and throws the sparks.</summary>
        public CasualtyMotion(SceneCasualty casualty, Random random)
        {
            _casualty = casualty;
            Sparks = new SparkBursts(random);
        }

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

        /// <summary>Starts the move into <paramref name="pose"/> (scene.json's name), if it is not there or on the way already.</summary>
        public void Go(string pose)
        {
            var next = (CasualtyState)Enum.Parse(typeof(CasualtyState), pose, true);
            if (next == State)
            {
                return;
            }
            _progress = 0;
            _seconds = _casualty.Poses[pose].Seconds ?? 0.001;
            State = next;
            Share = 0;
        }

        /// <summary>One frame of <paramref name="dt"/> seconds at time <paramref name="t"/>; <paramref name="reduced"/>: "Reduce flashing".</summary>
        public void Update(double dt, double t, bool reduced = false)
        {
            if (_progress < 1)
            {
                _progress = Math.Min(1, _progress + dt / _seconds);
                var p = _progress;
                Share = (float)(State == CasualtyState.Down ? p * p : p * p * (3 - 2 * p)); // a fall accelerates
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

        private static readonly Vector3[] Steady =
        {
            new Vector3(-0.03f, 0.01f, 0.01f), new Vector3(0.025f, 0.02f, 0.015f), new Vector3(-0.012f, 0.03f, 0.01f), new Vector3(0.035f, -0.005f, 0.01f),
        };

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
                Array.Clear(Warmth, 0, Max);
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
