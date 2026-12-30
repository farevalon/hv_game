#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>The sounds of the worker's shoes (T-471), quiet: one dull sound per ground, in four variants. Version 3's. Pure.</summary>
    public static class StepSounds
    {
        /// <summary>What is stepped on.</summary>
        public const string Gravel = "gravel", Paving = "paving", Wet = "wet", Snow = "snow", Ash = "ash", Ladder = "ladder";

        /// <inheritdoc cref="Gravel"/>
        public static readonly IReadOnlyList<string> Grounds = new[] { Gravel, Paving, Wet, Snow, Ash, Ladder };

        /// <summary>Variants per ground, so that no two steps in a row are the same.</summary>
        public const int Variants = 4;

        /// <summary>The loudest 50 ms of every clip (root mean square); <see cref="Gain"/> makes it quiet.</summary>
        public const double Rms = 0.1;

        /// <summary>
        /// The volume of a step: on every ground its loudest moment is <see cref="WeatherAmbience.StepLevel"/> to the ear (T-473), as loud as steady
        /// rain, so that it is heard in every weather; quieter than the worker's voice and far below the warning's 0.028.
        /// </summary>
        public static double Gain(string ground) => WeatherAmbience.StepLevel * ground switch
        {
            Gravel => 9.05,
            Wet => 9.3,
            Paving => 9.75,
            Snow => 10.6,
            Ash => 10.7,
            _ => 11.95,
        };

        /// <summary>One step on <paramref name="ground"/>.</summary>
        public static float[] Render(string ground, int variant, int sampleRate = SoundSynth.SampleRate)
        {
            var random = new Random(459 + 10 * variant);
            var pitch = 0.92 + 0.16 * random.NextDouble();
            // Length, rise, how fast it dies, centre and width of the noise, how grainy it is.
            var (length, rise, decay, centre, q, grain) = ground switch
            {
                Gravel => (0.17, 0.012, 4.5, 1500.0, 0.6, 0.85),
                Paving => (0.10, 0.006, 6.0, 520.0, 0.7, 0.0),
                Wet => (0.20, 0.015, 4.0, 1150.0, 0.5, 0.35),
                Snow => (0.24, 0.035, 3.0, 430.0, 0.7, 0.6),
                Ash => (0.17, 0.030, 4.0, 340.0, 0.7, 0.15),
                Ladder => (0.16, 0.005, 6.0, 700.0, 0.8, 0.0),
                _ => throw new ArgumentException($"unknown ground '{ground}'", nameof(ground)),
            };
            var data = new float[SoundSynth.Samples(length, sampleRate)];
            var band = SoundSynth.Biquad.BandPass(centre * pitch, q, sampleRate);
            var (cut, again) = (SoundSynth.Biquad.HighPass(160, Math.Sqrt(0.5), sampleRate), SoundSynth.Biquad.HighPass(160, Math.Sqrt(0.5), sampleRate));
            double crunch = 1, next = 1;
            for (var i = 0; i < data.Length; i++)
            {
                var (t, share) = ((double)i / sampleRate, (double)i / data.Length);
                if (i % (sampleRate / 250) == 0)
                {
                    next = 1 - grain * random.NextDouble();
                }
                crunch += (next - crunch) * 0.02;
                var body = band.Process(random.NextDouble() * 2 - 1) * crunch * crunch;
                if (ground == Ladder) // a rung under a rubber sole: short, no ringing
                {
                    body = 0.5 * body + 0.25 * Math.Sin(2 * Math.PI * 365 * pitch * t) * Math.Exp(-45 * t) + 0.14 * Math.Sin(2 * Math.PI * 1010 * pitch * t) * Math.Exp(-60 * t);
                }
                data[i] = (float)(again.Process(cut.Process(body)) * Math.Min(1, t / rise) * Math.Exp(-decay * share) * Math.Min(1, (1 - share) / 0.25));
            }
            var factor = Rms / Loudest(data, sampleRate);
            for (var i = 0; i < data.Length; i++)
            {
                data[i] = (float)Math.Max(-1, Math.Min(1, data[i] * factor));
            }
            return data;
        }

        /// <summary>The root mean square of the loudest 50 ms of <paramref name="data"/>: how loud a short sound seems.</summary>
        public static double Loudest(float[] data, int sampleRate = SoundSynth.SampleRate)
        {
            var (window, sum, most) = (sampleRate / 20, 0.0, 0.0);
            for (var i = 0; i < data.Length; i++)
            {
                sum += (double)data[i] * data[i] - (i >= window ? (double)data[i - window] * data[i - window] : 0);
                most = Math.Max(most, sum);
            }
            return Math.Sqrt(most / window);
        }
    }

    /// <summary>
    /// When a foot comes down (T-471): with the drawn worker when his foot does, else (in a headset) after the length of a step. Standing, turning
    /// and being put somewhere make no sound; a climb gives a few rungs one after the other. Version 3's. Pure.
    /// </summary>
    public sealed class StepClock
    {
        /// <summary>
        /// The ankle, metres above the worker's feet: above <see cref="LiftedM"/> the foot is in the air, below <see cref="LandedM"/> it stands.
        /// Measured from the walk and the run of Worker.glb by a test.
        /// </summary>
        public const double LiftedM = 0.13, LandedM = 0.085;

        /// <summary>The length of a step of the walk and of the run, metres: the clips' speed times half their length.</summary>
        public const double WalkStepM = 0.87, RunStepM = 1.24;

        /// <summary>Distance and time between two rungs.</summary>
        public const double RungM = 0.3, RungS = 0.3;

        /// <summary>More than this in one frame is no walking.</summary>
        private const double JumpM = 0.5;

        private readonly bool[] _lifted = new bool[2];
        private double _x = double.NaN, _z, _height, _way, _speed, _still = 1, _since = 1, _rungIn;
        private int _rungs;
        private bool _counted;

        /// <summary>
        /// One frame with the worker at (<paramref name="x"/>, <paramref name="z"/>), <paramref name="height"/> up a ladder;
        /// <paramref name="ankles"/>: the heights of the drawn feet, or null; <paramref name="counts"/>: false while he falls or play stands still.
        /// </summary>
        /// <returns>True if a foot comes down now; <paramref name="rung"/>: on a ladder.</returns>
        public bool Tick(double dt, double x, double z, double height, (double Left, double Right)? ankles, bool counts, out bool rung)
        {
            var moved = double.IsNaN(_x) ? 0 : Math.Sqrt((x - _x) * (x - _x) + (z - _z) * (z - _z));
            var climbed = !_counted ? 0 : // back on his feet after a fall is no climb
                 Math.Abs(height - _height);
            (_x, _z, _height) = (x, z, height);
            rung = false;
            _counted = counts;
            if (!counts || dt <= 0)
            {
                (_rungs, _way, _still, _speed) = (0, 0, 1, 0);
                (_lifted[0], _lifted[1]) = (false, false);
                return false;
            }
            _since += dt;
            if (climbed > 0.05)
            {
                (_rungs, _rungIn) = (Math.Max(1, Math.Min(5, (int)Math.Round(climbed / RungM))), 0.12);
            }
            if (_rungs > 0 && (_rungIn -= dt) <= 0)
            {
                (_rungs, _rungIn, rung) = (_rungs - 1, _rungIn + RungS, true);
                return true;
            }
            if (moved > JumpM || height > 0)
            {
                (_way, _still) = (0, 1);
                return false;
            }
            _still = moved > 0.001 ? 0 : _still + dt;
            _speed += (moved / dt - _speed) * (1 - Math.Exp(-dt / 0.15));
            var walks = _still < 0.2;
            var down = false;
            if (ankles is { } a)
            {
                for (var i = 0; i < 2; i++)
                {
                    var now = i == 0 ? a.Left : a.Right;
                    down |= _lifted[i] && now < LandedM;
                    _lifted[i] = now > LiftedM || _lifted[i] && now >= LandedM;
                }
            }
            else
            {
                _way = walks ? _way + moved : 0.5 * WalkStepM; // the first foot comes down after half a step
                var step = _speed > 2.9 ? RunStepM : WalkStepM;
                if (_way >= step)
                {
                    (_way, down) = (_way - step, true);
                }
            }
            if (!down || !walks || _since < 0.12)
            {
                return false;
            }
            _since = 0;
            return true;
        }
    }
}
