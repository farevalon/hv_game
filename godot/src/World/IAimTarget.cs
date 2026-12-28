#nullable enable

using HvGame.Rules;

namespace HvGame.World
{
    /// <summary>
    /// A physics object the aim ray can answer with (main.js <c>register</c>): an <see cref="AimArea"/>, or a
    /// <see cref="SolidBody"/> such as a station's housing. The nearest one blocks what is behind it.
    /// </summary>
    public interface IAimTarget
    {
        /// <summary>What the rules get when the player aims here; null: the ray only stops here (the ground).</summary>
        Hit? Hit { get; }

        /// <summary>True for the kiosk's SCADA screen.</summary>
        bool Screen { get; }
    }
}
