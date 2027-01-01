#nullable enable

using System;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What a camera has to draw, counted from the scene (T-550), as version 3's <c>DrawCostRuntimeTests</c>: one draw call for each material of each
    /// body in its view, and the triangles behind it. The renderer's own number (<see cref="DrawCount"/>) must be near it: it joins what it draws in one call and adds what only it knows, e.g. the
    /// sky and the copies of the picture.
    /// </summary>
    internal static class HeadsetCost
    {
        /// <summary>The directions looked in at every place.</summary>
        public const int Directions = 16;

        /// <summary>Draw calls and triangles for <paramref name="camera"/> as it stands.</summary>
        public static (int Draws, long Triangles) Seen(Camera camera)
        {
            var (draws, triangles) = (0, 0L);
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            foreach (var body in UnityEngine.Object.FindObjectsByType<Renderer>())
            {
                if (!body.enabled || body.forceRenderingOff || (camera.cullingMask & (1 << body.gameObject.layer)) == 0 || !GeometryUtility.TestPlanesAABB(planes, body.bounds))
                {
                    continue;
                }
                var mesh = body is SkinnedMeshRenderer skin ? skin.sharedMesh : body.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                var materials = body.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null)
                    {
                        continue;
                    }
                    draws++;
                    if (mesh != null && mesh.subMeshCount > 0)
                    {
                        triangles += mesh.GetIndexCount(Math.Min(i, mesh.subMeshCount - 1)) / 3; // a material more than parts draws the last part again
                    }
                }
            }
            return (draws, triangles);
        }
    }
}
