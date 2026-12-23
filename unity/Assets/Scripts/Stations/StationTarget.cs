#nullable enable

using UnityEngine;

namespace HvGame.Game
{
    /// <summary>On the collider of a step target: the target name the steps use (pool <c>target</c>), for the aim raycast.</summary>
    public sealed class StationTarget : MonoBehaviour
    {
        /// <summary>Step target name, e.g. "barrier" or "phone".</summary>
        public string TargetName = "";
    }
}
