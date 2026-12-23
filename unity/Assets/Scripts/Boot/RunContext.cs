#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Hands the run from the Boot scene to the Game scene: Start stores the ready <see cref="BootResult"/> (pool,
    /// route and the rules' <c>Game</c>) here before loading the Game scene, whose <see cref="GameRunner"/> takes it (<see cref="Take"/>).
    /// Static, so it survives the scene change; holds no rules.
    /// </summary>
    public static class RunContext
    {
        /// <summary>The handed-over run, or null when none was started (e.g. the Game scene opened on its own).</summary>
        public static BootResult? Current { get; private set; }

        /// <summary>Store a ready run for the Game scene.</summary>
        /// <exception cref="ArgumentException">The result is not ready (no Game to hand over).</exception>
        public static void Set(BootResult result)
        {
            if (result == null || result.Status != BootStatus.Ready || result.Game == null)
            {
                throw new ArgumentException("only a ready Boot result can be handed to the Game scene", nameof(result));
            }
            Current = result;
        }

        /// <summary>
        /// Take the run and forget it (GameRunner does, so a later Game scene without a new Start gets none instead
        /// of replaying a finished run).
        /// </summary>
        public static BootResult? Take()
        {
            var result = Current;
            Current = null;
            return result;
        }

        /// <summary>Forget the run (tests, and a return to Boot).</summary>
        public static void Clear() => Current = null;

        // Domain reload is off (Enter Play Mode options): statics survive between play sessions unless reset here.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;
    }
}
