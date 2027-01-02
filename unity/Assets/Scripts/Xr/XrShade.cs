#nullable enable

using System.Collections.Generic;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What fills the whole view, equal for both eyes, on the head: the darkness and the edges of <see cref="XrComfort"/>, its flash and its glow, drawn by
    /// Shaders/XrShade.shader. Version 3's class of the same name.
    /// </summary>
    public sealed class XrShade : MonoBehaviour
    {
        private static readonly int Dark = Shader.PropertyToID("_Dark"), Clear = Shader.PropertyToID("_Clear"), Flash = Shader.PropertyToID("_Flash"),
            Glow = Shader.PropertyToID("_Glow"), Angles = Shader.PropertyToID("_Angles");

        private MeshRenderer _ball = null!;
        private Color _tint, _glow;

        /// <summary>What it shows now.</summary>
        public XrCover Cover { get; private set; }

        /// <summary>It covers a part of the view now.</summary>
        public bool Covers => _ball.enabled;

        /// <summary>The ball around <paramref name="head"/>, hidden while the view is clear.</summary>
        public static XrShade On(Transform head)
        {
            var material = XrLooks.Copy(XrLooks.ShadeResource, XrBoards.ShadeLayer,
                m => m.SetVector(Angles, new Vector4((float)XrComfort.EdgeRad, (float)XrComfort.GlowFromRad, (float)XrComfort.GlowFullRad)));
            var ball = XrRoom.Part("Shade", head, Ball(), material);
            ball.enabled = false;
            var shade = ball.gameObject.AddComponent<XrShade>();
            (shade._ball, shade._glow) = (ball, PictogramView.InkOf(Palette.Token(HeatGlow.Token)));
            return shade;
        }

        /// <summary>Shows <paramref name="cover"/>, with a flash in <paramref name="colour"/>; one that is held keeps its colour.</summary>
        public void Show(XrCover cover, Color colour)
        {
            Cover = cover;
            if (colour.a > 0)
            {
                _tint = colour;
            }
            _ball.enabled = cover.Dark > 0.001 || cover.ClearDeg < XrComfort.OpenDeg || cover.Flash > 0 || cover.Glow > 0;
            if (!_ball.enabled || _ball.sharedMaterial is not { } material || material == null)
            {
                return;
            }
            material.SetFloat(Dark, (float)cover.Dark);
            material.SetFloat(Clear, (float)cover.ClearDeg * Mathf.Deg2Rad);
            (_tint.a, _glow.a) = ((float)cover.Flash, (float)cover.Glow);
            material.SetColor(Flash, _tint);
            material.SetColor(Glow, _glow);
        }

        /// <summary>Black, before anything has been counted: for the first picture of a scene (<see cref="XrOpening"/>).</summary>
        public void Close() => Show(new XrCover(1, XrComfort.OpenDeg, 0, 0), Color.clear);

        // Half a metre: well behind the near plane and before everything else in the order of drawing.
        private static Mesh Ball()
        {
            const int around = 24, down = 12;
            var (points, triangles) = (new List<Vector3>(), new List<int>());
            for (var y = 0; y <= down; y++)
            {
                for (var x = 0; x <= around; x++)
                {
                    var (a, b) = (y * Mathf.PI / down, x * 2 * Mathf.PI / around);
                    points.Add(0.5f * new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)));
                    if (y < down && x < around)
                    {
                        var at = y * (around + 1) + x;
                        triangles.AddRange(new[] { at, at + 1, at + around + 1, at + 1, at + around + 2, at + around + 1 });
                    }
                }
            }
            var mesh = new Mesh { name = "Shade" };
            mesh.SetVertices(points);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            SiteBuilder.DestroyNow(_ball.GetComponent<MeshFilter>().sharedMesh);
            SiteBuilder.DestroyNow(_ball.sharedMaterial);
        }
    }
}
