#nullable enable

using UnityEngine;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// The Game scene's entry (a stub until T-252 builds the world): takes the run Boot handed over in
    /// <see cref="RunContext"/>. Holds no rules; everything goes through the rules' <c>Game</c>.
    /// </summary>
    public sealed class GameRunner : MonoBehaviour
    {
        /// <summary>The GameRunner of the loaded scene, if any.</summary>
        public static GameRunner? Current { get; private set; }

        /// <summary>The handed-over run (null if the scene was opened without Boot).</summary>
        public BootResult? Run { get; private set; }

        /// <summary>The rules' game of the run.</summary>
        public RulesGame? Game => Run?.Game;

        private void Awake()
        {
            Current = this;
            Run = RunContext.Current;
            if (Run == null)
            {
                Debug.LogWarning("[Game] no run handed over; start from the Boot scene");
                return;
            }
            Debug.Log($"[Game] run: {string.Join(" ", System.Linq.Enumerable.Select(Run.Game!.Cases, c => c.Id))}");
        }

        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }
    }
}
