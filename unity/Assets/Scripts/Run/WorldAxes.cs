#nullable enable

using System;
using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>
    /// How the ground plane of the Unity scene lies to the pool's x and z, which the rules count in. The one place where a
    /// run changes between them: the player, the aim, the sounds and the builders ask it. <see cref="Pool"/> is version 2, whose scene
    /// uses the pool's x and z as they are (the mirror image of version 1); <see cref="Scene"/> is a run on the scene data,
    /// converted by <see cref="SceneAxes"/>. Both directions are the same call. Pure.
    /// </summary>
    public sealed class WorldAxes
    {
        /// <summary>Version 2: the scene has the pool's axes.</summary>
        public static readonly WorldAxes Pool = new WorldAxes(false);

        /// <summary>The scene data (version 4): the picture is right, z changes its sign.</summary>
        public static readonly WorldAxes Scene = new WorldAxes(true);

        private readonly bool _converted;

        private WorldAxes(bool converted) => _converted = converted;

        /// <summary>A place or direction on the ground, from the pool to Unity or back.</summary>
        public (double X, double Z) Ground(double x, double z)
        {
            if (!_converted)
            {
                return (x, z);
            }
            var p = SceneAxes.Point(new Point3(x, 0, z));
            return (p.X, p.Z);
        }

        /// <summary>
        /// A heading in <see cref="PlayerMotion"/>'s convention (radians, forward = (sin, cos) in x and z), from the pool to
        /// Unity or back.
        /// </summary>
        public float Heading(float yaw)
        {
            if (!_converted)
            {
                return yaw;
            }
            var (x, z) = Ground(Math.Sin(yaw), Math.Cos(yaw));
            return (float)Math.Atan2(x, z);
        }
    }
}
