#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Flat pictures that turn to the camera (T-417): sparks, smoke and flames. Each has a material of its own, as they fade one by
    /// one. They have no colliders and throw no shadows.
    /// </summary>
    public sealed class SceneCards : IDisposable
    {
        private readonly SceneLooks _looks;
        private readonly List<Card> _all = new List<Card>();
        private Mesh? _middle, _foot;
        private Texture2D? _spot;

        /// <summary>The cards of a scene; their materials are among <see cref="SceneLooks.Made"/>.</summary>
        public SceneCards(SceneLooks looks) => _looks = looks;

        /// <summary>A soft round spot: smoke has no edge.</summary>
        public Texture2D Spot => _spot != null ? _spot : _spot = Picture("Smoke", 64, 64, (x, y) =>
        {
            var dense = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
            return dense * dense * (3 - 2 * dense);
        });

        /// <summary>A white picture whose opacity is a function of the place, −1 to 1 each way.</summary>
        public static Texture2D Picture(string name, int width, int height, Func<float, float, float> opacity)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++)
            {
                float x = (i % width + 0.5f) / width * 2 - 1, y = (i / width + 0.5f) / height * 2 - 1;
                pixels[i] = new Color32(255, 255, 255, (byte)(255 * opacity(x, y)));
            }
            picture.SetPixels32(pixels);
            picture.Apply();
            return picture;
        }

        /// <summary>
        /// A card of 1 x 1 m, hidden at first. A <paramref name="standing"/> one stands on its place and turns about the vertical
        /// only; else the place is its middle.
        /// </summary>
        public Card Make(string name, Transform parent, string resource, Texture picture, bool standing = false)
        {
            var mesh = standing ? _foot ??= Quad("Standing card", 0) : _middle ??= Quad("Card", -0.5f);
            var renderer = SceneView.Renderer(name, parent, mesh);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = _looks.Own(name, resource);
            if (material != null)
            {
                material.mainTexture = picture;
            }
            renderer.sharedMaterial = material;
            renderer.enabled = false;
            var card = new Card(renderer, material, standing);
            _all.Add(card);
            return card;
        }

        /// <summary>Turns every card that is seen to a camera.</summary>
        public void Face(Transform eye)
        {
            foreach (var card in _all)
            {
                if (!card.Renderer.enabled)
                {
                    continue;
                }
                var there = card.Renderer.transform;
                if (!card.Standing)
                {
                    there.rotation = eye.rotation;
                    continue;
                }
                var away = there.position - eye.position;
                away.y = 0;
                if (away.sqrMagnitude > 1e-6f)
                {
                    there.rotation = Quaternion.LookRotation(away);
                }
            }
        }

        /// <summary>Destroys the meshes and the spot.</summary>
        public void Dispose()
        {
            foreach (var made in new UnityEngine.Object?[] { _middle, _foot, _spot })
            {
                SiteBuilder.DestroyNow(made);
            }
        }

        // Its front is −z: it looks at a camera that looks along +z.
        private static Mesh Quad(string name, float bottom)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, bottom, 0), new Vector3(0.5f, bottom, 0), new Vector3(0.5f, bottom + 1, 0), new Vector3(-0.5f, bottom + 1, 0),
            });
            mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetTriangles(new List<int> { 0, 3, 2, 0, 2, 1 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>One card.</summary>
        public sealed class Card
        {
            internal Card(MeshRenderer renderer, Material? material, bool standing)
            {
                Renderer = renderer;
                Material = material;
                Standing = standing;
            }

            /// <summary>What draws it.</summary>
            public MeshRenderer Renderer { get; }

            /// <summary>Its own material, or null if the asset is missing.</summary>
            public Material? Material { get; }

            /// <summary>It turns about the vertical only.</summary>
            public bool Standing { get; }

            /// <summary>It is seen.</summary>
            public bool Shown
            {
                get => Renderer.enabled;
                set => Renderer.enabled = value;
            }

            /// <summary>Puts it at a place of its parent, <paramref name="width"/> x <paramref name="height"/> metres.</summary>
            public void Put(Vector3 at, float width, float height)
            {
                Renderer.transform.localPosition = at;
                Renderer.transform.localScale = new Vector3(width, height, 1);
            }
        }
    }
}
