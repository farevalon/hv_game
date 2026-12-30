#nullable enable

using System;
using System.Collections.Generic;
using HvGame.SceneData;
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
        private readonly List<Texture2D> _pictures = new List<Texture2D>();
        private Mesh? _middle, _foot;
        private Texture2D? _spot, _shade;

        /// <summary>The cards of a scene; their materials are among <see cref="SceneLooks.Made"/>.</summary>
        public SceneCards(SceneLooks looks) => _looks = looks;

        /// <summary>A soft round spot: smoke has no edge.</summary>
        public Texture2D Spot => _spot != null ? _spot : _spot = Picture("Smoke", 64, 64, (x, y) =>
        {
            var dense = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y));
            return new Color(1, 1, 1, dense * dense * (3 - 2 * dense));
        });

        /// <summary>A picture whose colour is a function of the place, −1 to 1 each way.</summary>
        public static Texture2D Picture(string name, int width, int height, Func<float, float, Color> colour)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            for (var i = 0; i < pixels.Length; i++)
            {
                float x = (i % width + 0.5f) / width * 2 - 1, y = (i / width + 0.5f) / height * 2 - 1;
                pixels[i] = colour(x, y);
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
                if (resource == SceneLooks.TranslucentResource)
                {
                    SceneSurfaces.Dull(material); // smoke does not shine
                }
            }
            renderer.sharedMaterial = material;
            renderer.enabled = false;
            var card = new Card(renderer, material, standing);
            _all.Add(card);
            return card;
        }

        /// <summary>A soft dark spot on the ground, hidden at first; it does not turn to the camera, whoever has it lays it down (T-483).</summary>
        public MeshRenderer Flat(string name, Transform parent)
        {
            if (_shade == null)
            {
                _shade = Picture("Contact spot", 64, 64, (x, y) => new Color(0, 0, 0, (float)ShadeSpots.Pixel(Mathf.Sqrt(x * x + y * y))));
            }
            var renderer = SceneView.Renderer(name, parent, _middle ??= Quad("Card", -0.5f));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = _looks.Shade(name, _shade);
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>A flame (T-417); <paramref name="seed"/> makes each another one.</summary>
        public Flame MakeFlame(string name, Transform parent, IReadOnlyList<Color> colours, double seed)
        {
            var picture = new Texture2D(Flame.Width, Flame.Height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
            _pictures.Add(picture);
            var card = Make(name, parent, SceneLooks.LettersResource, picture, standing: true);
            SceneLooks.ShinePicture(card.Material, picture);
            return new Flame(card, picture, colours, seed);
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

        /// <summary>Destroys the meshes and the pictures.</summary>
        public void Dispose()
        {
            foreach (var picture in _pictures)
            {
                SiteBuilder.DestroyNow(picture);
            }
            foreach (var made in new UnityEngine.Object?[] { _middle, _foot, _spot, _shade })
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

        /// <summary>
        /// A soft flame whose picture is drawn anew up to <see cref="PicturesPerSecond"/> times a second (<see cref="FlameLook.At"/>), or once with
        /// "Reduce flashing".
        /// </summary>
        public sealed class Flame
        {
            /// <summary>Pixels of the picture.</summary>
            public const int Width = 24, Height = 40;

            /// <summary>New pictures in a second; the pattern climbs smoothly enough with these.</summary>
            public const double PicturesPerSecond = 20;

            private readonly Texture2D _picture;
            private readonly Color32[] _pixels = new Color32[Width * Height];
            private readonly Color _tip, _middle, _core;
            private readonly double _seed;
            private double? _drawn;

            internal Flame(Card card, Texture2D picture, IReadOnlyList<Color> colours, double seed)
            {
                Card = card;
                _picture = picture;
                (_tip, _middle, _core) = (colours[0], colours[1], colours[2]);
                _seed = seed;
            }

            /// <summary>Its card.</summary>
            public Card Card { get; }

            /// <summary>Shows the flame at <paramref name="time"/> seconds.</summary>
            public void Show(double time, bool reduced)
            {
                Card.Shown = true;
                var clock = reduced ? 0 : Math.Floor(time * PicturesPerSecond) / PicturesPerSecond;
                if (clock == _drawn)
                {
                    return;
                }
                _drawn = clock;
                for (var i = 0; i < _pixels.Length; i++)
                {
                    var (heat, opacity) = FlameLook.At((i % Width + 0.5) / Width * 2 - 1, (i / Width + 0.5) / Height, clock, _seed);
                    var (tip, middle, core) = FlameLook.Colour(heat);
                    var colour = _tip * (float)tip + _middle * (float)middle + _core * (float)core;
                    colour.a = (float)opacity;
                    _pixels[i] = colour;
                }
                _picture.SetPixels32(_pixels);
                _picture.Apply(false);
            }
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

            /// <summary>The same card in the thermographic camera's picture (<see cref="HeatView"/>): it is seen when this one is.</summary>
            internal Renderer? Twin { get; set; }

            /// <summary>Called with the opacity of its smoke, 0-1.</summary>
            internal Action<float>? Faded { get; set; }

            /// <summary>It is seen.</summary>
            public bool Shown
            {
                get => Renderer.enabled;
                set
                {
                    Renderer.enabled = value;
                    if (Twin != null)
                    {
                        Twin.enabled = value;
                    }
                }
            }

            /// <summary>Shows it in one colour as smoke: lit by the scene, <paramref name="opacity"/> of it.</summary>
            public void Smoke(Particle particle, Vector3 at, double sizeM, Color colour, double opacity)
            {
                Shown = particle.Opacity * opacity > 0.004;
                if (Shown && Material != null)
                {
                    Put(at, (float)(particle.Size * sizeM), (float)(particle.Size * sizeM));
                    colour.a = SceneLooks.SeeThrough((float)(particle.Opacity * opacity), colour);
                    Material.color = colour;
                    Faded?.Invoke((float)(particle.Opacity * opacity));
                }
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
