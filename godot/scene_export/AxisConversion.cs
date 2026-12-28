#nullable enable

using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The scene's coordinates in the other engines (T-409, docs/scene-data.md). Here x points to the right, y up and z towards the viewer
    /// (right-handed, metres), as in the pool, three.js and Godot. Both conversions mirror one axis because both engines are
    /// left-handed, so the picture stays the same. A turn is a quaternion (x, y, z, w) with v' = q v q⁻¹.
    /// </summary>
    public static class AxisConversion
    {
        /// <summary>Centimetres in a metre.</summary>
        public const float UnrealScale = 100;

        /// <summary>A place in Unreal: x forward (−z here), y to the right, z up, centimetres.</summary>
        public static Vector3 UnrealPoint(Vector3 p) => new Vector3(-p.Z, p.X, p.Y) * UnrealScale;

        /// <summary>A turn in Unreal (<c>FQuat(X, Y, Z, W)</c>).</summary>
        public static Quaternion UnrealTurn(Quaternion q) => new(q.Z, -q.X, -q.Y, q.W);

        /// <summary>A place in Unity: x to the right, y up, z forward, metres.</summary>
        public static Vector3 UnityPoint(Vector3 p) => new(p.X, p.Y, -p.Z);

        /// <summary>A turn in Unity (<c>new Quaternion(x, y, z, w)</c>).</summary>
        public static Quaternion UnityTurn(Quaternion q) => new(-q.X, -q.Y, q.Z, q.W);
    }
}
