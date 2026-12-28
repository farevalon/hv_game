#nullable enable

using Godot;
using HvGame.Rules;

namespace HvGame.World
{
    /// <summary>
    /// The collider of a solid part (<see cref="Shapes.Collider"/>). A visible one carries the rules' hit of plain
    /// equipment (T-369; main.js registers every obstacle): the station without a target, or no station for the site's
    /// tank, fence and portal.
    /// </summary>
    public partial class SolidBody : StaticBody3D, IAimTarget
    {
        /// <inheritdoc/>
        public Hit? Hit { get; set; }

        /// <inheritdoc/>
        public bool Screen => false;
    }
}
