#nullable enable

using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// The route version 2.0.0 plays: the vertical slice, case C01 then emergency E04. This is the one place the slice
    /// lives (docs/future-features.md lists what comes after it). It is not a pool release, since a release needs at
    /// least five cases (schema.py); Python and JS are unchanged. Boot plays it when the address names no release;
    /// <c>?release=v2.0</c> still draws with the seed. The rules place the emergency at
    /// <c>Min(Game.EmergencyAfter, 1) = 1</c>, after C01. For comparison, /v1/play/?seed=35 starts with C01 and also
    /// draws E04.
    /// </summary>
    public static class SliceRoute
    {
        /// <summary>The slice's name on the start screen's run label.</summary>
        public const string Name = "v2.0.0 slice";

        /// <summary>The slice: cases in route order, then the emergency.</summary>
        public static readonly (IReadOnlyList<string> Cases, string Emergency) Route = (new[] { "C01" }, "E04");
    }
}
