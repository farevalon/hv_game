#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Hands the run from the Boot scene to the Game scene: Start stores the ready <see cref="BootResult"/> (pool,
    /// route and the rules' <c>Game</c>) here before loading the Game scene, whose <see cref="GameRunner"/> reads it.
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

        /// <summary>Forget the run (tests, and a return to Boot).</summary>
        public static void Clear() => Current = null;
    }
}
