#nullable enable

using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        /// <summary>The final report (game.js <c>report()</c>), also carried by the <c>finished</c> event.</summary>
        public Report Report() => new Report
        {
            Seed = Seed,
            Score = Score,
            Max = Cases.Count * 100,
            GameOver = GameOver,
            TimeUp = TimeUp,
            Outages = Outages,
            Completed = Results.Count(r => r.Completed),
        };
    }

    /// <summary>The final report of a run (game.js <c>report()</c>).</summary>
    public sealed class Report
    {
        /// <summary>The run's seed.</summary>
        public long Seed { get; set; }

        /// <summary>Points of the completed stations.</summary>
        public int Score { get; set; }

        /// <summary>100 per route station, the emergency included.</summary>
        public int Max { get; set; }

        /// <summary>No lives left.</summary>
        public bool GameOver { get; set; }

        /// <summary>The route clock ran out.</summary>
        public bool TimeUp { get; set; }

        /// <summary>Emergency time-outs.</summary>
        public int Outages { get; set; }

        /// <summary>Completed stations.</summary>
        public int Completed { get; set; }
    }
}
