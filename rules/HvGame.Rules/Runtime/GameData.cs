#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    // Values the Game reports: its events and the objects game.js returns. Names follow game.js.

    /// <summary>
    /// One event of the game, with game.js's name (<c>say</c>, <c>sound</c>, <c>caseDone</c>, ...) and arguments in
    /// game.js's order, e.g. <c>say</c> = (text, level, seconds). All events go through one ordered stream
    /// (<see cref="Game.Emitted"/>), so a C# run can be compared with a web run event by event.
    /// </summary>
    public sealed class GameEvent
    {
        /// <summary>Create an event.</summary>
        public GameEvent(string name, IReadOnlyList<object?> args)
        {
            Name = name;
            Args = args;
        }

        /// <summary>game.js's event name.</summary>
        public string Name { get; }

        /// <summary>The arguments, in game.js's order.</summary>
        public IReadOnlyList<object?> Args { get; }

        /// <summary>Argument <paramref name="index"/> as <typeparamref name="T"/>.</summary>
        public T Arg<T>(int index) => (T)Args[index]!;

        /// <inheritdoc/>
        public override string ToString() => $"{Name}({string.Join(", ", Args.Select(a => a?.ToString() ?? "null"))})";
    }

    /// <summary>A penalty or outage entry of a station's result (game.js <c>{kind, text, penalty}</c>).</summary>
    public sealed class ResultEvent
    {
        /// <summary>Create an entry.</summary>
        public ResultEvent(string kind, string text, int penalty)
        {
            Kind = kind;
            Text = text;
            Penalty = penalty;
        }

        /// <summary>Key of <see cref="Game.Penalty"/>.</summary>
        public string Kind { get; }

        /// <summary>What happened.</summary>
        public string Text { get; }

        /// <summary>Points the kind costs.</summary>
        public int Penalty { get; }
    }

    /// <summary>The result of one station of the route.</summary>
    public sealed class CaseResult
    {
        /// <summary>Case id.</summary>
        public string Id { get; set; } = "";

        /// <summary>Title; an emergency's starts with "Emergency: ".</summary>
        public string Title { get; set; } = "";

        /// <summary>True for the emergency.</summary>
        public bool Emergency { get; set; }

        /// <summary>Points left, 0 to 100.</summary>
        public int Points { get; set; } = 100;

        /// <summary>All steps done (only completed stations score).</summary>
        public bool Completed { get; set; }

        /// <summary>Penalties and outages, in order.</summary>
        public List<ResultEvent> Events { get; } = new List<ResultEvent>();
    }

    /// <summary>The clock that runs now (game.js <c>clock</c>).</summary>
    public sealed class ClockInfo
    {
        internal ClockInfo(double seconds, double total, bool emergency)
        {
            Seconds = seconds;
            Total = total;
            Emergency = emergency;
        }

        /// <summary>Seconds left.</summary>
        public double Seconds { get; }

        /// <summary>Seconds allowed.</summary>
        public double Total { get; }

        /// <summary>The emergency countdown (else the route clock).</summary>
        public bool Emergency { get; }
    }

    /// <summary>Station number along the route (game.js <c>progress</c>).</summary>
    public sealed class ProgressInfo
    {
        internal ProgressInfo(int number, int total, bool emergency)
        {
            Number = number;
            Total = total;
            Emergency = emergency;
        }

        /// <summary>Number of the current route station, 1-based (emergencies don't count).</summary>
        public int Number { get; }

        /// <summary>Route stations without the emergency.</summary>
        public int Total { get; }

        /// <summary>An emergency is running.</summary>
        public bool Emergency { get; }
    }
}
