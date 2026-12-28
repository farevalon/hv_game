#nullable enable

using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// On every collider that the scene data builds for the aim (T-416): what it is. Version 2's builders use
    /// <see cref="StationTarget"/>, <see cref="StationLive"/> and <see cref="StationScreen"/> instead.
    /// </summary>
    public sealed class AimMarker : MonoBehaviour
    {
        private AimCandidate _what;

        /// <summary>What the collider is; its point and distance are empty.</summary>
        public AimCandidate What => _what;

        /// <summary>Marks <paramref name="on"/>.</summary>
        public static AimMarker Add(GameObject on, AimCandidate what)
        {
            var marker = on.AddComponent<AimMarker>();
            marker._what = what;
            return marker;
        }

        /// <summary>The candidate where the ray hit it: the point in the pool's axes.</summary>
        public AimCandidate Candidate(double x, double z, double distance) =>
            new AimCandidate(_what.Kind, _what.Station, _what.Target, _what.Live, x, z, distance);
    }
}
