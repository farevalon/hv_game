#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The dust mask and the goggles the worker wears while volcanic ash falls (T-456), as the weather's advice says: a small cup over nose and mouth with
    /// an edge, a valve and two straps, and goggles over eyes and brows below the helmet's brim. No item of the inventory and no rule. Version 3's class
    /// of the same name, compared by test: change both. Pure; places are in the model's frame, metres, facing −z, on the face of Worker.glb.
    /// </summary>
    public static class DustMask
    {
        /// <summary>The colours.</summary>
        public const uint Cup = 0xe4e6e3, Edge = 0x8f9aa1, Valve = 0x4f7ea6, Frame = 0x2b3034, Glass = 0xa9bfc6, Strap = 0x5f8fb5;

        /// <summary>Nothing here is farther in front of the model's middle; a face shield is.</summary>
        public const float FrontM = 0.2f;

        /// <summary>The middle of the cup, its half height and half width.</summary>
        private const float CupY = 1.563f, CupHigh = 0.049f, CupWide = 0.05f;

        // A strap's way on one side of the head, from the cup to the back: to the side and forwards.
        private static readonly Vector2[] UpperWay = { new(0.04f, 0.146f), new(0.06f, 0.1415f), new(0.073f, 0.12f), new(0.076f, 0.08f), new(0.076f, 0.03f), new(0.07f, -0.012f), new(0.043f, -0.036f), new(0, -0.042f) };
        private static readonly Vector2[] LowerWay = { new(0.034f, 0.146f), new(0.05f, 0.138f), new(0.06f, 0.112f), new(0.06f, 0.07f), new(0.056f, 0.03f), new(0.04f, -0.004f), new(0, -0.015f) };

        /// <summary>Mask and goggles in the frame of the head's bone at <paramref name="head"/>.</summary>
        public static ToolMesh Of(Vector3 head)
        {
            var mesh = new ToolMesh();
            Around(mesh, head, UpperWay, 1.583f, 1.589f, Strap);
            Around(mesh, head, LowerWay, 1.537f, 1.543f, Strap);
            // The goggles: the glass, its frame above, below and at both ends, and their strap below the helmet.
            const float end = 1.12f, wide = 0.098f, deep = 0.1f, middle = 0.082f, low = 1.622f, high = 1.676f;
            Band(mesh, head, low, high, wide, deep, middle, -end, end, Glass, 24, true);
            Band(mesh, head, low - 0.005f, low + 0.004f, wide + 0.003f, deep + 0.003f, middle, -end, end, Frame, 24, true);
            Band(mesh, head, high - 0.004f, high + 0.004f, wide + 0.003f, deep + 0.003f, middle, -end, end, Frame, 24);
            foreach (var side in new[] { -1, 1 })
            {
                var (from, to) = side < 0 ? (-end - 0.2f, -end + 0.08f) : (end - 0.08f, end + 0.2f);
                Band(mesh, head, low - 0.005f, high + 0.004f, wide + 0.003f, deep + 0.003f, middle, from, to, Frame, 4);
            }
            Band(mesh, head, 1.643f, 1.659f, 0.104f, 0.115f, 0.035f, 1.1f, 2 * MathF.PI - 1.1f, Frame, 28);
            Dome(mesh, head);
            Disc(mesh, head, new Vector3(0, 1.552f, 0), 0.0125f, 0.193f, 0.012f);
            return mesh;
        }

        /// <summary>
        /// A piece of an elliptic ring that stands upright; angle 0 is the front. With <paramref name="nose"/> its lower part rises over the
        /// bridge of the nose.
        /// </summary>
        private static void Band(ToolMesh mesh, Vector3 head, float low, float high, float wide, float deep, float middle, float from, float to, uint colour, int steps, bool nose = false)
        {
            var frame = nose && high - low < 0.02f;
            Strip(mesh, head, Enumerable.Range(0, steps + 1).Select(i =>
            {
                var (sin, cos) = Compat.SinCos(from + (to - from) * i / steps);
                var up = nose ? 0.014f * MathF.Exp(-MathF.Pow(wide * sin / 0.017f, 2)) : 0;
                return (new Vector2(wide * sin, middle + deep * cos), new Vector2(sin / wide, cos / deep), low + up, frame ? high + up : high);
            }).ToList(), colour);
        }

        /// <summary>A strap around the head along <paramref name="way"/> and back on the other side.</summary>
        private static void Around(ToolMesh mesh, Vector3 head, Vector2[] way, float low, float high, uint colour)
        {
            var all = way.Concat(way.Reverse().Skip(1).Select(p => new Vector2(-p.X, p.Y))).ToArray();
            Strip(mesh, head, all.Select((p, i) =>
            {
                var along = all[Math.Min(i + 1, all.Length - 1)] - all[Math.Max(i - 1, 0)];
                return (p, new Vector2(-along.Y, along.X), low, high); // to the left of the way: outwards
            }).ToList(), colour);
        }

        /// <summary>An upright strip through places given to the side and forwards, with the direction it looks.</summary>
        private static void Strip(ToolMesh mesh, Vector3 head, IReadOnlyList<(Vector2 At, Vector2 Out, float Low, float High)> way, uint colour)
        {
            var first = mesh.Points.Count;
            foreach (var (at, outwards, low, high) in way)
            {
                foreach (var y in new[] { high, low })
                {
                    mesh.Points.Add(new Vector3(at.X, y, -at.Y) - head);
                    mesh.Normals.Add(Vector3.Normalize(new Vector3(outwards.X, 0, -outwards.Y)));
                    mesh.Colours.Add(colour);
                }
            }
            for (var i = 0; i < way.Count - 1; i++)
            {
                Quad(mesh, first + 2 * i, first + 2 * i + 1, first + 2 * i + 2, first + 2 * i + 3);
            }
        }

        /// <summary>Two triangles between the edges a-b and c-d, clockwise as seen from where their normals point.</summary>
        private static void Quad(ToolMesh mesh, int a, int b, int c, int d)
        {
            foreach (var (p, q, r) in new[] { (a, b, c), (c, b, d) })
            {
                var face = Vector3.Cross(mesh.Points[q] - mesh.Points[p], mesh.Points[r] - mesh.Points[p]);
                var turned = Vector3.Dot(face, mesh.Normals[p] + mesh.Normals[q] + mesh.Normals[r]) > 0;
                mesh.Triangles.AddRange(turned ? new[] { p, r, q } : new[] { p, q, r });
            }
        }

        /// <summary>The cup: narrow on the bridge of the nose, widest at the mouth, down to the chin, with a gray edge on the skin.</summary>
        private static void Dome(ToolMesh mesh, Vector3 head)
        {
            const int rings = 9, around = 32;
            static Vector3 At(float r, float a)
            {
                var (sin, cos) = Compat.SinCos(a);
                var (u, v) = (r * sin, r * cos);
                var wide = CupWide * (v > 0 ? 1 - 0.42f * v * v : 1 - 0.3f * v * v);
                var skin = 0.146f + (v > 0 ? 0.018f : -0.002f) * v * v - 0.014f * u * u; // where the edge lies on the face
                return new Vector3(wide * u, CupY + CupHigh * v, -(skin + 0.04f * MathF.Pow(MathF.Max(1 - r * r, 0), 0.6f)));
            }
            void Rings(int from, int to, uint colour)
            {
                var first = mesh.Points.Count;
                for (var k = from; k <= to; k++)
                {
                    for (var i = 0; i <= around; i++)
                    {
                        var p = At(MathF.Sin(MathF.PI / 2 * k / rings), 2 * MathF.PI * i / around); // closer rings at the steep edge
                        mesh.Points.Add(p - head);
                        mesh.Normals.Add(Vector3.Normalize(p - new Vector3(0, CupY, -0.115f)));
                        mesh.Colours.Add(colour);
                    }
                }
                for (var k = 0; k < to - from; k++)
                {
                    for (var i = 0; i < around; i++)
                    {
                        var a = first + k * (around + 1) + i;
                        Quad(mesh, a, a + 1, a + around + 1, a + around + 2);
                    }
                }
            }
            Rings(0, rings - 2, Cup);
            Rings(rings - 2, rings, Edge);
        }

        /// <summary>The valve: a flat round cap with its front at <paramref name="front"/>, <paramref name="deep"/> thick.</summary>
        private static void Disc(ToolMesh mesh, Vector3 head, Vector3 at, float radius, float front, float deep)
        {
            const int around = 16;
            void Ring(float r, float z, Func<float, float, Vector3> normal, uint colour)
            {
                for (var i = 0; i <= around; i++)
                {
                    var (sin, cos) = Compat.SinCos(2 * MathF.PI * i / around);
                    mesh.Points.Add(at + new Vector3(r * sin, r * cos, -z) - head);
                    mesh.Normals.Add(normal(sin, cos));
                    mesh.Colours.Add(colour);
                }
            }
            void Join(float r0, float z0, float r1, float z1, Func<float, float, Vector3> normal, uint colour)
            {
                var first = mesh.Points.Count;
                Ring(r0, z0, normal, colour);
                Ring(r1, z1, normal, colour);
                for (var i = 0; i < around; i++)
                {
                    Quad(mesh, first + i, first + i + 1, first + around + 1 + i, first + around + 2 + i);
                }
            }
            Join(0, front, 0.7f * radius, front, (_, _) => -Vector3.UnitZ, Valve);
            Join(0.7f * radius, front, radius, front, (_, _) => -Vector3.UnitZ, Frame);
            Join(radius, front, radius, front - deep, (sin, cos) => new Vector3(sin, cos, 0), Valve);
        }
    }
}
