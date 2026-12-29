#nullable enable

using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The worker's bones in Unity and in the pool's axes (T-417). glTFast mirrors the model at x = 0 and <see cref="SceneAxes"/> the
    /// scene at z = 0: together a half turn about up, so a bone's own x and z point the other way than in version 3. Code that
    /// counts on the directions of a bone's axes (palms, fingers, the nod of the head) gets them as version 3 has them. Pure.
    /// </summary>
    public static class WorkerBones
    {
        private static readonly Quaternion HalfTurn = new Quaternion(0, 1, 0, 0);

        /// <summary>A place in Unity in the pool's axes; the same call converts back.</summary>
        public static Vector3 At(Vector3 p) => new Vector3(p.X, p.Y, -p.Z);

        /// <summary>The turn of a bone in Unity in the pool's axes, with the bone's own axes as version 3 has them.</summary>
        public static Quaternion FromUnity(Quaternion q) => Quaternion.Normalize(Mirrored(q) * HalfTurn);

        /// <summary>The turn for Unity of a bone in the pool's axes.</summary>
        public static Quaternion ToUnity(Quaternion q) => Quaternion.Normalize(Mirrored(q * Quaternion.Conjugate(HalfTurn)));

        /// <summary>A bone's turn in its parent's frame, from version 3's axes to Unity's; the same call converts back.</summary>
        public static Quaternion Local(Quaternion q) => new Quaternion(q.X, -q.Y, -q.Z, q.W);

        /// <summary>A turn of the file for the calculation.</summary>
        internal static Quaternion Of(Turn q) => Quaternion.Normalize(new Quaternion((float)q.X, (float)q.Y, (float)q.Z, (float)q.W));

        private static Quaternion Mirrored(Quaternion q) => new Quaternion(-q.X, -q.Y, q.Z, q.W);
    }
}
