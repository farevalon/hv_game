#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>The worker's mood (T-471, docs/worker-mood.md): sounds and gestures in extreme weather, never a rule.</summary>
    public enum WorkerMood
    {
        /// <summary>Calm, without a voice.</summary>
        Quiet,

        /// <summary>Hums short tunes.</summary>
        Cheerful,

        /// <summary>Mumbles at the weather, at nothing else.</summary>
        Grumpy,
    }

    /// <summary>
    /// The moods, their names and the draw. The draw has nothing to do with the
    /// seed: the same seed gives the same stations, weather and emergency in every mood. Pure.
    /// </summary>
    public static class MoodChoice
    {
        /// <summary>The setting that draws a mood for each new route.</summary>
        public const string Random = "random";

        /// <summary>The settings in the order of the list: random, then the moods.</summary>
        public static readonly IReadOnlyList<string> Ids = ((WorkerMood[])Enum.GetValues(typeof(WorkerMood))).Select(IdOf).Prepend(Random).ToArray();

        /// <summary>The texts of the list on the start screen, in the order of <see cref="Ids"/>.</summary>
        public static readonly IReadOnlyList<string> Labels = Ids.Select(id => $"Worker's mood: {id}").ToArray();

        /// <summary>The weathers in which the mood shows; in all others the worker is as without one.</summary>
        public static readonly IReadOnlyList<string> Weathers = new[] { "heavy_rain", "thunderstorm", "extreme_heat", "snow", "volcanic_ash" };

        /// <summary>"grumpy".</summary>
        public static string IdOf(WorkerMood mood) => mood.ToString().ToLowerInvariant();

        /// <summary>The mood shows in the weather <paramref name="weather"/> (null: a run without one).</summary>
        public static bool ShowsIn(string? weather) => weather != null && Weathers.Contains(weather);

        /// <summary>A stored setting, or <see cref="Random"/> if it is none.</summary>
        public static string Parse(string? stored) => stored != null && Ids.Contains(stored) ? stored : Random;

        /// <summary>The mood of a run with the setting <paramref name="id"/>; <paramref name="random"/> is never the run's seed.</summary>
        public static WorkerMood Draw(string id, Random random)
        {
            var place = Ids.ToList().IndexOf(Parse(id));
            return (WorkerMood)(place > 0 ? place - 1 : random.Next(Ids.Count - 1));
        }
    }
}
