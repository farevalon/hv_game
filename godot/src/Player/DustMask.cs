#nullable enable

using System;
using System.Numerics;

namespace HvGame.Player
{
    /// <summary>
    /// The dust mask and the goggles the worker wears while volcanic ash falls (T-456), as the weather's advice says: a white cup over nose and mouth,
    /// clear goggles in a dark frame below the helmet's brim, and their straps. No item of the inventory and no rule. Pure (no
    /// Godot types); places are in the model's frame, metres, facing −z, on the face of Worker.glb.
    /// </summary>
    public static class DustMask
    {
        /// <summary>The colours.</summary>
        public const uint Cup = 0xe4e6e3, Frame = 0x2b3034, Glass = 0xa9bfc6, Strap = 0x4a5056;

        /// <summary>The face shield's distance from the middle: nothing here reaches it.</summary>
        public const float FrontM = 0.2f;

        /// <summary>Mask and goggles in the frame of the head's bone at <paramref name="head"/>.</summary>
        public static ToolMesh Of(Vector3 head)
        {
            var mesh = new ToolMesh();
            // Straps first: around the head, below the helmet, from one side of the face to the other.
            Band(mesh, head, 1.612f, 1.63f, 0.101f, 0.095f, 0.03f, 1.35f, 2 * MathF.PI - 1.35f, Strap, 28);
            Band(mesh, head, 1.55f, 1.56f, 0.088f, 0.09f, 0.025f, 1.3f, 2 * MathF.PI - 1.3f, Cup, 28);
            // The goggles: the glass, its frame above, below and at both ends.
            const float end = 1.2f, wide = 0.1f, deep = 0.1f, middle = 0.074f;
            Band(mesh, head, 1.61f, 1.655f, wide, deep, middle, -end, end, Glass, 20);
            Band(mesh, head, 1.603f, 1.613f, wide + 0.004f, deep + 0.004f, middle, -end, end, Frame, 20);
            Band(mesh, head, 1.649f, 1.659f, wide + 0.004f, deep + 0.004f, middle, -end, end, Frame, 20);
            foreach (var side in new[] { -1, 1 })
            {
                var (from, to) = side < 0 ? (-end - 0.32f, -end + 0.1f) : (end - 0.1f, end + 0.32f);
                Band(mesh, head, 1.603f, 1.659f, wide + 0.004f, deep + 0.004f, middle, from, to, Frame, 5);
            }
            Dome(mesh, head);
            return mesh;
        }

        /// <summary>A piece of an elliptic ring that stands upright; angle 0 is the front.</summary>
        private static void Band(ToolMesh mesh, Vector3 head, float low, float high, float wide, float deep, float middle, float from, float to, uint colour, int steps)
        {
            var first = mesh.Points.Count;
            for (var i = 0; i <= steps; i++)
            {
                var (sin, cos) = MathF.SinCos(from + (to - from) * i / steps);
                foreach (var y in new[] { high, low })
                {
                    mesh.Points.Add(new Vector3(wide * sin, y, -(middle + deep * cos)) - head);
                    mesh.Normals.Add(Vector3.Normalize(new Vector3(sin / wide, 0, -cos / deep)));
                    mesh.Colours.Add(colour);
                }
                if (i < steps)
                {
                    var a = first + 2 * i;
                    mesh.Triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
                }
            }
        }

        /// <summary>The mask: a cup from the bridge of the nose to below the chin.</summary>
        private static void Dome(ToolMesh mesh, Vector3 head)
        {
            const int rings = 7, around = 28;
            static Vector3 At(float r, float a)
            {
                var (sin, cos) = MathF.SinCos(a);
                var (u, v) = (r * sin, r * cos);
                var front = 0.128f + 0.032f * v - 0.03f * u * u + 0.058f * MathF.Sqrt(MathF.Max(1 - r * r, 0));
                return new Vector3(0.06f * u, 1.555f + 0.05f * v, -front);
            }
            var first = mesh.Points.Count;
            for (var k = 0; k <= rings; k++)
            {
                for (var i = 0; i <= around; i++)
                {
                    var (r, a) = (MathF.Sin(MathF.PI / 2 * k / rings), 2 * MathF.PI * i / around); // closer rings at the steep edge
                    var p = At(r, a);
                    mesh.Points.Add(p - head);
                    mesh.Normals.Add(Vector3.Normalize(p - new Vector3(0, 1.555f, -0.1f)));
                    mesh.Colours.Add(Cup);
                }
            }
            for (var k = 0; k < rings; k++)
            {
                for (var i = 0; i < around; i++)
                {
                    var a = first + k * (around + 1) + i;
                    mesh.Triangles.AddRange(new[] { a, a + 1, a + around + 1, a + 1, a + around + 2, a + around + 1 });
                }
            }
        }
    }
}
