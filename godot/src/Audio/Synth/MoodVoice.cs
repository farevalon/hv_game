#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Player;
using HvGame.Ui;

namespace HvGame.Audio
{
    /// <summary>
    /// When the worker hums or mumbles (T-470): now and then, irregularly, only while nothing disturbs (<see cref="MoodCalm"/>), and he breaks off at
    /// once when something does. Quiet has no voice. In ash the voices are the same ones through the dust mask (<see cref="MoodSounds.Muffle"/>). Pure.
    /// </summary>
    public sealed class MoodVoice
    {
        /// <summary>The first sound comes after this time of play, and between two there is this much, seconds.</summary>
        public const double FirstS = 4, FirstMoreS = 4, RestS = 15, RestMoreS = 15;

        /// <summary>It has been calm for this long before he begins, seconds.</summary>
        public const double CalmS = 2;

        /// <summary>Breaking off takes this long, so that it does not click, seconds.</summary>
        public const double BreakS = 0.06;

        /// <summary>The weather begins to dip this long before he begins: a little more than <see cref="WeatherAmbience.DipS"/>, seconds.</summary>
        public const double LeadS = WeatherAmbience.DipS + 0.05;

        /// <summary>The weather in which he speaks through the dust mask.</summary>
        public const string Ash = "volcanic_ash";

        private readonly double[] _lengths;
        private readonly Random _random;
        private readonly List<int> _bag = new List<int>();
        private double _wait, _calm, _left, _lead;
        private int _last = -1;

        /// <summary>The voice of <paramref name="mood"/> in <paramref name="weather"/>; <paramref name="random"/> is never the run's seed.</summary>
        public MoodVoice(WorkerMood? mood, string? weather, Random random)
        {
            Mood = mood;
            _random = random;
            Masked = weather == Ash;
            _lengths = !MoodChoice.ShowsIn(weather) ? Array.Empty<double>() : Lengths(mood);
            _wait = FirstS + FirstMoreS * random.NextDouble();
        }

        /// <summary>The mood, or null for none.</summary>
        public WorkerMood? Mood { get; }

        /// <summary>His voice comes through the dust mask in this run.</summary>
        public bool Masked { get; }

        /// <summary>He can be heard in this run at all.</summary>
        public bool HasVoice => _lengths.Length > 0;

        /// <summary>How many different sounds he has.</summary>
        public int Count => _lengths.Length;

        /// <summary>The sound that plays (its place among the mumbles or tunes), or null.</summary>
        public int? Playing { get; private set; }

        /// <summary>It began in this frame.</summary>
        public bool Began { get; private set; }

        /// <summary>He is about to begin or is heard: the weather makes room for him.</summary>
        public bool Coming => Playing != null || _lead > 0;

        /// <summary>Its volume, 1, and going to 0 when he breaks off.</summary>
        public double Level { get; private set; }

        /// <summary>One frame of <paramref name="dt"/> seconds of play (also behind a dialog, so that he breaks off just as fast).</summary>
        public void Tick(double dt, Hush hush)
        {
            Began = false;
            if (!HasVoice)
            {
                return;
            }
            _calm = hush == Hush.None ? _calm + dt : 0;
            if (Playing != null)
            {
                _left -= dt;
                Level = hush == Hush.None && Level >= 1 ? 1 : Level - Math.Max(dt, 1.0 / 120) / BreakS;
                if (_left <= 0 || Level <= 0)
                {
                    (Playing, Level) = (null, 0);
                    _wait = RestS + RestMoreS * _random.NextDouble();
                }
                return;
            }
            _wait -= hush == Hush.Dialog ? 0 : dt; // only play counts
            _lead = _wait <= LeadS && _calm >= CalmS ? _lead + dt : 0;
            if (_wait <= 0 && _lead >= LeadS)
            {
                _lead = 0;
                (Playing, Level, Began) = (Next(), 1, true);
                _left = _lengths[Playing!.Value];
            }
        }

        /// <summary>The samples of sound <paramref name="index"/> of <paramref name="mood"/>; <paramref name="mask"/>: through the dust mask.</summary>
        public static float[] Render(WorkerMood mood, int index, bool mask = false) =>
            mood == WorkerMood.Cheerful ? MoodSounds.Hum(index, mask: mask) : Mumbling.Render(index, mask: mask);

        // Every sound once before one comes again, and never the same twice in a row.
        private int Next()
        {
            if (_bag.Count == 0)
            {
                _bag.AddRange(Enumerable.Range(0, _lengths.Length).Where(i => i != _last));
            }
            var place = _random.Next(_bag.Count);
            _last = _bag[place];
            _bag.RemoveAt(place);
            return _last;
        }

        private static double[] Lengths(WorkerMood? mood) => mood switch
        {
            WorkerMood.Grumpy => Enumerable.Range(0, Mumbling.Count).Select(Mumbling.Seconds).ToArray(),
            WorkerMood.Cheerful => Enumerable.Range(0, MoodSounds.Tunes.Count).Select(MoodSounds.HumSeconds).ToArray(),
            _ => Array.Empty<double>(),
        };
    }
}
