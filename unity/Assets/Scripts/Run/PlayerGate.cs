#nullable enable

using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Runs <see cref="GameRunner.GatePlayer"/> early in the frame, before <see cref="FirstPersonPlayer"/> moves (the
    /// runner itself runs late, after the player, to pass the new feet to <c>Game.Update</c>): an open panel never
    /// lets the player walk, not even for the frame in which it opened. Added by the runner; no rules.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerGate : MonoBehaviour
    {
        /// <summary>The runner whose panels gate the player.</summary>
        public GameRunner? Runner { get; set; }

        private void Update() => Runner?.GatePlayer();
    }
}
