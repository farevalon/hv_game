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

    /// <summary>
    /// A set that iterates in insertion order like a JavaScript <c>Set</c> (removing and adding again moves an item to
    /// the end), so texts that list equipped items read as in game.js.
    /// </summary>
    public sealed class OrderedSet : IReadOnlyCollection<string>
    {
        private readonly List<string> _order = new List<string>();
        private readonly HashSet<string> _members = new HashSet<string>();

        /// <summary>Number of items.</summary>
        public int Count => _order.Count;

        /// <summary>True if the item is in the set.</summary>
        public bool Contains(string item) => _members.Contains(item);

        /// <summary>Add at the end; false if already present.</summary>
        public bool Add(string item)
        {
            if (!_members.Add(item))
            {
                return false;
            }
            _order.Add(item);
            return true;
        }

        /// <summary>Remove; false if absent.</summary>
        public bool Remove(string item)
        {
            if (!_members.Remove(item))
            {
                return false;
            }
            _order.Remove(item);
            return true;
        }

        /// <inheritdoc/>
        public IEnumerator<string> GetEnumerator() => _order.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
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

    /// <summary>The nearest live part within <see cref="Game.NearestRangeM"/> (game.js <c>update().nearest</c>).</summary>
    public sealed class NearestPart
    {
        internal NearestPart(string label, double distance, Zone zone, bool victim)
        {
            Label = label;
            Distance = distance;
            Zone = zone;
            Victim = victim;
        }

        /// <summary>Part name with its voltage.</summary>
        public string Label { get; }

        /// <summary>Distance by the zone rule, metres.</summary>
        public double Distance { get; }

        /// <summary>Zone the player is in for this part.</summary>
        public Zone Zone { get; }

        /// <summary>The part is a casualty in contact.</summary>
        public bool Victim { get; }
    }

    /// <summary>What <see cref="Game.Update"/> reports for the HUD.</summary>
    public sealed class UpdateResult
    {
        internal UpdateResult(NearestPart? nearest, Verdict verdict)
        {
            Nearest = nearest;
            Verdict = verdict;
        }

        /// <summary>The nearest live part within range, or null.</summary>
        public NearestPart? Nearest { get; }

        /// <summary>The worst verdict over all live parts.</summary>
        public Verdict Verdict { get; }
    }

    /// <summary>The argument of the <c>electrocuted</c> event.</summary>
    public sealed class ElectrocutionInfo
    {
        internal ElectrocutionInfo(string name, string voltage, string text, Vec3 point, FloorPoint player, int lives, bool gameOver)
        {
            Name = name;
            Voltage = voltage;
            Text = text;
            Point = point;
            Player = player;
            Lives = lives;
            GameOver = gameOver;
        }

        /// <summary>Part name with its voltage.</summary>
        public string Name { get; }

        /// <summary>Voltage label.</summary>
        public string Voltage { get; }

        /// <summary>What happened.</summary>
        public string Text { get; }

        /// <summary>Where the arc strikes from, on the part.</summary>
        public Vec3 Point { get; }

        /// <summary>Where the player stood.</summary>
        public FloorPoint Player { get; }

        /// <summary>Lives left.</summary>
        public int Lives { get; }

        /// <summary>That was the last life.</summary>
        public bool GameOver { get; }
    }

    /// <summary>The argument of the <c>burned</c> event: the clothes caught fire (C11).</summary>
    public sealed class BurnInfo
    {
        internal BurnInfo(string name, string text, string advice, Vec3 point, FloorPoint player, int lives, bool gameOver)
        {
            Name = name;
            Text = text;
            Advice = advice;
            Point = point;
            Player = player;
            Lives = lives;
            GameOver = gameOver;
        }

        /// <summary>What burns (<see cref="StationFire.Label"/>).</summary>
        public string Name { get; }

        /// <summary>What happened.</summary>
        public string Text { get; }

        /// <summary>What to do when clothes burn (<see cref="Game.BurnAdvice"/>).</summary>
        public string Advice { get; }

        /// <summary>The nearest point of the flames.</summary>
        public Vec3 Point { get; }

        /// <summary>Where the player stood.</summary>
        public FloorPoint Player { get; }

        /// <summary>Lives left.</summary>
        public int Lives { get; }

        /// <summary>That was the last life.</summary>
        public bool GameOver { get; }
    }

    /// <summary>
    /// What E (<see cref="Game.ActionFor"/>) or X (<see cref="Game.UseAction"/>) does on an aimed object: game.js's
    /// <c>{kind, prompt}</c>, with the later step for <c>later</c>/<c>climb</c> and the part for the casualty kinds.
    /// </summary>
    public sealed class GameAction
    {
        /// <summary>No input now.</summary>
        public static readonly GameAction None = new GameAction("none", "");

        /// <summary>Create an action.</summary>
        public GameAction(string kind, string prompt, InteractStep? step = null, LivePart? part = null, int? station = null)
        {
            Kind = kind;
            Prompt = prompt;
            Step = step;
            Part = part;
            Station = station;
        }

        /// <summary>game.js's kind, e.g. <c>step</c>, <c>later</c>, <c>inspect</c>, <c>use</c>.</summary>
        public string Kind { get; }

        /// <summary>The prompt to show ("" for none).</summary>
        public string Prompt { get; }

        /// <summary>The later step (<c>later</c>, <c>climb</c>), or null.</summary>
        public InteractStep? Step { get; }

        /// <summary>The casualty's live part (C10), or null.</summary>
        public LivePart? Part { get; }

        /// <summary>Route index of the station that E starts (<c>start</c>, free order), or null.</summary>
        public int? Station { get; }

        /// <inheritdoc/>
        public override string ToString() => $"{Kind}: {Prompt}";
    }

    /// <summary>The result of answering a question (game.js <c>answer()</c>).</summary>
    public sealed class AnswerResult
    {
        internal AnswerResult(bool correct, string explanation, string answer)
        {
            Correct = correct;
            Explanation = explanation;
            Answer = answer;
        }

        /// <summary>The chosen option was the right one.</summary>
        public bool Correct { get; }

        /// <summary>Why.</summary>
        public string Explanation { get; }

        /// <summary>The right option's text.</summary>
        public string Answer { get; }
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
