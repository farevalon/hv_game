#nullable enable

using Godot;

namespace HvGame.Xr
{
    /// <summary>
    /// A ray asked for now, at the same place in the frame as <c>IntersectRay</c> and with the same answer; that one makes a dictionary with every answer,
    /// and the headset asks two to forty times a frame.
    /// </summary>
    public partial class XrRay : RayCast3D
    {
        /// <summary>The ray for <paramref name="mask"/>, with the aim areas or without; add it to the tree.</summary>
        public static XrRay Of(string name, uint mask, bool areas = false) => new()
        {
            Name = name, Enabled = false, TopLevel = true, CollisionMask = mask, CollideWithAreas = areas, // it asks only when told to, and stands in the world
        };

        /// <summary>Something is between <paramref name="from"/> and <paramref name="to"/>.</summary>
        public bool Hits(Vector3 from, Vector3 to)
        {
            GlobalPosition = from;
            TargetPosition = to - from;
            ForceRaycastUpdate();
            return IsColliding();
        }
    }
}
