#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// How the worker's body moves beyond its clips, pure, as version 3's class of the same name: the legs turn towards the way walked (sideways and backwards),
    /// and a standing worker breathes and shifts the weight a little. Visual only; the rules' position and facing do not change.
    /// </summary>
    public sealed class WorkerMotion
    {
        /// <summary>The legs turn at most this far from the view, radians.</summary>
        public const double MaxTurn = 1.05;

        /// <summary>One calm breath and one shift of the weight, seconds.</summary>
        public const double BreathS = 3.6, ShiftS = 9.5;

        private double _time;

        /// <summary>The turn of the legs, radians (positive = left); the upper body turns back by as much.</summary>
        public double Legs { get; private set; }

        /// <summary>The steps run backwards.</summary>
        public bool Backwards { get; private set; }

        /// <summary>The chest leans back while breathing in, radians.</summary>
        public double Breath { get; private set; }

        /// <summary>The upper body leans to the side, radians.</summary>
        public double Lean { get; private set; }

        /// <summary>A slow glance to the side, radians.</summary>
        public double Glance { get; private set; }

        /// <summary>
        /// One frame: <paramref name="right"/> and <paramref name="ahead"/> are the metres moved in the body's frame,
        /// <paramref name="still"/> is the share of standing (0..1), 0 also while something else moves the body.
        /// </summary>
        public void Update(double right, double ahead, double still, double dt)
        {
            var target = 0.0;
            if (right * right + ahead * ahead > 1e-8)
            {
                var way = Math.Atan2(-right, ahead); // positive = left, as the yaw
                // Straight sideways stays with the direction it had, so that the steps do not flip to and fro.
                Backwards = Math.Abs(way) > (Backwards ? 1.45 : 1.75);
                target = Math.Clamp(Backwards ? Math.IEEERemainder(way - Math.PI, 2 * Math.PI) : way, -MaxTurn, MaxTurn);
            }
            Legs += (target - Legs) * (1 - Math.Exp(-9 * Math.Max(0, dt)));
            if (target == 0 && Math.Abs(Legs) < 1e-3)
            {
                Legs = 0;
            }
            _time += dt;
            Breath = 0.014 * still * Math.Sin(2 * Math.PI * _time / BreathS);
            Lean = 0.013 * still * Math.Sin(2 * Math.PI * _time / ShiftS);
            Glance = 0.07 * still * Math.Sin(2 * Math.PI * _time / (2.7 * ShiftS)) * Math.Sin(2 * Math.PI * _time / ShiftS + 1);
        }

        /// <summary>Straight and still at once (the electrocution, a restart).</summary>
        public void Reset() => (Legs, Backwards, Breath, Lean, Glance) = (0, false, 0, 0, 0);
    }
}
