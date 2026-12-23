#nullable enable

using UnityEngine;

namespace HvGame.Game
{
    /// <summary>On the collider of a live part: its index in the station's <c>StationData.Live</c> (the rules' <c>Hit.Live</c>).</summary>
    public sealed class StationLive : MonoBehaviour
    {
        /// <summary>Index in the station's live list.</summary>
        public int Index;

        /// <summary>Rule label of the part.</summary>
        public string Label = "";
    }
}
