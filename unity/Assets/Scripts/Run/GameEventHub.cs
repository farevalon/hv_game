#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>
    /// The rules' event names (game.js's, raised by <c>HvGame.Rules.Game</c> with the arguments in game.js's order).
    /// The panels subscribe to them on <see cref="GameRunner.Events"/>.
    /// </summary>
    public static class GameEventNames
    {
        /// <summary>A message: text, kind ("info", "warning", "danger", "success"), seconds.</summary>
        public const string Say = "say";

        /// <summary>A sound to play: its name.</summary>
        public const string Sound = "sound";

        /// <summary>An alarm flash (no arguments).</summary>
        public const string Alarm = "alarm";

        /// <summary>Entered a vicinity zone: part name, true if without the level's PPE.</summary>
        public const string Vicinity = "vicinity";

        /// <summary>A life lost: an <see cref="ElectrocutionInfo"/>.</summary>
        public const string Electrocuted = "electrocuted";

        /// <summary>End of the electrocution sequence: respawn x, z.</summary>
        public const string Respawn = "respawn";

        /// <summary>Lives left.</summary>
        public const string Lives = "lives";

        /// <summary>A case or the emergency ended: the case, its result.</summary>
        public const string CaseDone = "caseDone";

        /// <summary>The run ended: the report.</summary>
        public const string Finished = "finished";

        /// <summary>A choose step asks its question: the step.</summary>
        public const string Question = "question";

        /// <summary>The emergency started: the case, its seconds.</summary>
        public const string Emergency = "emergency";

        /// <summary>The emergency countdown ran out: the case.</summary>
        public const string Outage = "outage";

        /// <summary>The tool in hand changed: item id or null.</summary>
        public const string Held = "held";

        /// <summary>A step changed the scene: route index, target name.</summary>
        public const string Effect = "effect";

        /// <summary>A climb: a ClimbInfo.</summary>
        public const string Climb = "climb";

        /// <summary>Entered the heat of an open fire: the fire's label. The slice has no station with a fire.</summary>
        public const string Heat = "heat";

        /// <summary>A life lost to burning clothes: a BurnInfo. The slice has no station with a fire.</summary>
        public const string Burned = "burned";

        /// <summary>The rain or snow stopped at a station: route index. Only in a run with a weather.</summary>
        public const string WeatherStopped = "weatherStopped";

        /// <summary>The player started a station: route index. Only in a run in free order.</summary>
        public const string StationStarted = "stationStarted";

        /// <summary>Thunder is heard: no work until the player has waited in the shelter. Only in a run with a thunderstorm.</summary>
        public const string Storm = "storm";

        /// <summary>The player got into the shelter; the question follows. Only in a run with a thunderstorm.</summary>
        public const string Sheltered = "sheltered";

        /// <summary>The thunderstorm is over, the work goes on. Only in a run with a thunderstorm.</summary>
        public const string StormPassed = "stormPassed";

        /// <summary>Every name above.</summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            Say, Sound, Alarm, Vicinity, Electrocuted, Respawn, Lives, CaseDone, Finished, Question, Emergency, Outage,
            Held, Effect, Climb, Heat, Burned, WeatherStopped, StationStarted,
            Storm, Sheltered, StormPassed,
        };
    }

    /// <summary>
    /// The event hub of the Game scene (T-252): re-raises the rules' <c>Game.Emitted</c> events as C# events, so
    /// panels and scene effects subscribe here and never to the rules directly (the hub outlives a replaced game).
    /// Handlers run in subscription order; one that throws is logged and does not stop the others.
    /// </summary>
    public sealed class GameEventHub
    {
        private readonly Dictionary<string, List<Action<GameEvent>>> _named = new Dictionary<string, List<Action<GameEvent>>>();

        /// <summary>Every rules event, before the named handlers.</summary>
        public event Action<GameEvent>? Emitted;

        /// <summary>
        /// Raised once the world is built, the game exists, the player stands at the start and the panels have attached
        /// (after their first <c>Attach</c>, so a panel subscribing there gets it).
        /// </summary>
        public event Action<GameRunner>? Started;

        /// <summary>Raised every frame after <c>Game.Update</c>, with its result and the frame's dt.</summary>
        public event Action<UpdateResult, float>? Updated;

        /// <summary>Where a handler's exception goes (default: Unity's console).</summary>
        public Action<Exception> OnError { get; set; } = UnityEngine.Debug.LogException;

        /// <summary>Calls <paramref name="handler"/> for each event named <paramref name="name"/>; dispose to stop.</summary>
        public IDisposable On(string name, Action<GameEvent> handler)
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }
            if (!_named.TryGetValue(name, out var list))
            {
                _named[name] = list = new List<Action<GameEvent>>();
            }
            list.Add(handler);
            return new Subscription(() => list.Remove(handler));
        }

        /// <summary>Re-raise a rules event (GameRunner subscribes this to <c>Game.Emitted</c>).</summary>
        public void Raise(GameEvent e)
        {
            if (Emitted != null)
            {
                foreach (var handler in Emitted.GetInvocationList().Cast<Action<GameEvent>>())
                {
                    Call(() => handler(e));
                }
            }
            if (_named.TryGetValue(e.Name, out var list))
            {
                foreach (var handler in list.ToList())
                {
                    Call(() => handler(e));
                }
            }
        }

        internal void RaiseStarted(GameRunner runner) => Call(() => Started?.Invoke(runner));

        internal void RaiseUpdated(UpdateResult result, float dt) => Call(() => Updated?.Invoke(result, dt));

        private void Call(Action action)
        {
            try
            {
                action();
            }
            catch (Exception error) // a broken panel must not stop the frame loop or the other listeners
            {
                OnError(error);
            }
        }

        private sealed class Subscription : IDisposable
        {
            private Action? _dispose;

            public Subscription(Action dispose) => _dispose = dispose;

            public void Dispose()
            {
                _dispose?.Invoke();
                _dispose = null;
            }
        }
    }
}
