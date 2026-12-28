#nullable enable

namespace HvGame.World
{
    /// <summary>
    /// The physics layers of the world (bit values), pure so the plan code and its tests name them too. Colliders only
    /// serve the camera pull-in and the aim ray: movement uses the rules' footprints.
    /// </summary>
    public static class PhysicsLayers
    {
        /// <summary>No collider.</summary>
        public const uint None = 0;

        /// <summary>Visible solid parts of the site and the stations: they block the camera pull-in and the aim ray.</summary>
        public const uint Solid = 1;

        /// <summary>The aimable things (targets, live parts, the SCADA screen): areas, not obstacles.</summary>
        public const uint Aim = 2;

        /// <summary>The player's body (nothing collides with it; rays exclude it).</summary>
        public const uint Player = 4;

        /// <summary>
        /// Hidden solid parts (C05's full-size body of the open LV panel, T-296 review): they pull the camera in like a
        /// wall but never block the aim ray, as v1 keeps that body out of the raycast list.
        /// </summary>
        public const uint CameraOnly = 8;

        /// <summary>What the camera pull-in ray stops at.</summary>
        public const uint CameraRay = Solid | CameraOnly;

        /// <summary>What the aim ray stops at (areas carry the hit, solids block).</summary>
        public const uint AimRay = Solid | Aim;
    }
}
