#nullable enable

using System;
using System.Collections.Generic;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The lit materials of the desktop version (T-421): Unity's Lit shader with version 3's textures at their real size, their relief and
    /// gloss, bare metal, the slow change of a surface from place to place, the wires of the fence and the dirt at the foot of steel
    /// (<see cref="SurfacePictures"/>). Which maps are used follows <see cref="SceneQuality.Current"/>, also while a run is shown.
    /// <para>Every combination of maps has an asset in <c>Resources/Scene</c>: a build keeps only the shader variants of its materials.
    /// The Editor takes a keyword away from an asset whose slot is empty, so the slots hold <c>NeutralNormal</c> and <c>NeutralGrey</c>, which
    /// change nothing where a look has no picture of its own. In a
    /// browser build these textures are 32 pixels wide (their import settings) and the Lit shader is left out (<c>WebShaders</c>), because
    /// version 2 draws no scene data.</para>
    /// </summary>
    internal sealed class SceneSurfaces : IDisposable
    {
        /// <summary>The assets: with a texture (no map, relief, relief and gloss), without one, and glowing (also with a relief).</summary>
        public const string Surface = "Scene/Surface", Relief = "Scene/SurfaceRelief", Gloss = "Scene/SurfaceGloss", Plain = "Scene/Plain",
            Shining = "Scene/Shining", ShiningRelief = "Scene/ShiningRelief";

        /// <summary>The folder of the textures under <c>Resources</c>; the file names are the scene file's.</summary>
        public const string Textures = "Scene/Textures/";

        // The light of the fence's wires, about: in the sun and in the shade.
        private const double WireLight = 0.3;

        /// <summary>How bright the ground of the site is seen, for <see cref="ToneMap.Opacity"/>.</summary>
        internal const double GravelSeen = 0.47;

        /// <summary>The stripes are version 1's and stay in its material.</summary>
        private const string Stripes = "Materials/HazardStripes";

        private static readonly int BumpMap = Shader.PropertyToID("_BumpMap"), GlossMap = Shader.PropertyToID("_MetallicGlossMap"),
            DetailMap = Shader.PropertyToID("_DetailAlbedoMap"), Smoothness = Shader.PropertyToID("_Smoothness"),
            Metallic = Shader.PropertyToID("_Metallic"), Emission = Shader.PropertyToID("_EmissionColor"), Specular = Shader.PropertyToID("_SpecColor");

        private readonly List<Made> _made = new List<Made>();
        private readonly Dictionary<string, Texture2D> _pictures = new Dictionary<string, Texture2D>();
        private readonly Func<string, string, Action<Material>, Material?> _copy;

        private readonly Atmosphere? _air;
        private double _soaked = 1; // how far the ground has the wetness of _air

        /// <summary>Makes materials with <paramref name="copy"/>: a name, the asset, and what to set. <paramref name="air"/> is the weather.</summary>
        public SceneSurfaces(Func<string, string, Action<Material>, Material?> copy, Atmosphere? air = null)
        {
            _air = air;
            _copy = copy;
            SceneQuality.Changed += Follow;
        }

        /// <summary>The kind of ground a surface is, or null for everything that stands on it.</summary>
        public static GroundKind? GroundOf(SceneSurface surface) => surface switch
        {
            SceneSurface.Gravel => GroundKind.Gravel,
            SceneSurface.Path => GroundKind.Walkway,
            SceneSurface.Concrete => GroundKind.Slab,
            _ => null,
        };

        /// <summary>A colour (sRGB) times a linear factor.</summary>
        public static Color Tinted(Color colour, Point3 factor)
        {
            var light = colour.linear;
            var tinted = new Color(light.r * (float)factor.X, light.g * (float)factor.Y, light.b * (float)factor.Z).gamma;
            tinted.a = colour.a;
            return tinted;
        }

        /// <summary>The asset of a lit look at a quality.</summary>
        public static string Resource(SceneLook look, SceneQuality quality)
        {
            if (look.Textures is { } textures)
            {
                return quality.RoughnessMaps && textures.Roughness != null ? Gloss : quality.NormalMaps ? Relief : Surface;
            }
            return look.Emission == null ? Plain : look.Relief != null && quality.NormalMaps ? ShiningRelief : Shining;
        }

        /// <summary>The material of a lit look in <paramref name="colour"/> (sRGB).</summary>
        public Material? Lit(string name, SceneLook look, Color colour) => _copy(name, Resource(look, SceneQuality.Current), material =>
        {
            material.color = colour;
            if (look.Emission != null)
            {
                material.SetColor(Emission, SceneLooks.Colour(look.Emission).linear); // an HDR property: Unity does not convert it
            }
            if (look.Relief is { } relief)
            {
                var stranded = relief == SceneRelief.Stranded;
                material.SetTexture(BumpMap, Bump(stranded));
                material.mainTextureScale = stranded
                    ? new Vector2((float)(1 / SurfacePictures.StrandsAroundM), (float)(1 / SurfacePictures.StrandsAlongM))
                    : Vector2.one * (float)(1 / SurfacePictures.BrushedM);
            }
            if (look.Textures is { } textures)
            {
                Texture(material, look, textures);
            }
            var made = new Made(material, look, colour);
            _made.Add(made);
            Set(made);
        });

        /// <summary>How far the rain of a coming storm has soaked the ground (T-450): 0 dry, 1 as wet as in the look of the weather.</summary>
        public void Soak(double share)
        {
            if (_soaked != share)
            {
                _soaked = share;
                foreach (var made in _made)
                {
                    if (made.Material != null && GroundOf(made.Look.Surface) != null)
                    {
                        Set(made);
                    }
                }
            }
        }

        /// <summary>The fence: painted wires that one sees through. Its smaller pictures are denser, so that it stays a grey veil in the distance.</summary>
        public Material? Fence(string name, SceneLook look, Color colour) => _copy(name, SceneLooks.TranslucentResource, material =>
        {
            const float gain = (float)ToneMap.MostGain; // the picture takes it back where a pixel is all wire
            material.color = Tinted(colour, new Point3(gain, gain, gain));
            material.mainTexture = Picture("Wires", () =>
            {
                var veils = SurfacePictures.Veils(WireLight);
                var size = SurfacePictures.WireSize;
                var picture = new Texture2D(size, size, TextureFormat.RGBA32, true);
                var wires = SurfacePictures.Wires();
                for (var level = 0; level < picture.mipmapCount; level++)
                {
                    var at = level;
                    picture.SetPixels32(Array.ConvertAll(wires, w => veils[SurfacePictures.Boosted(w, at)] is var (gray, opacity) ? new Color32(gray, gray, gray, opacity) : default), level);
                    wires = size > 1 ? SurfacePictures.Half(wires, size) : wires;
                    size /= 2;
                }
                picture.anisoLevel = 8;
                picture.Apply(false, true);
                return picture;
            });
            material.mainTextureScale = Vector2.one * (float)(1 / look.TileM!.Value);
            Dull(material);
        });

        /// <summary>The dirt at the foot of a surface, for <see cref="ShapeMesh.Foot"/>.</summary>
        public Material? Dirt(string name, double strength) => _copy(name, SceneLooks.TranslucentResource, material =>
        {
            material.color = SceneLooks.Colour("#1e160d");
            material.mainTexture = Picture(name, () =>
            {
                var picture = new Texture2D(SurfacePictures.DirtWidth, SurfacePictures.DirtHeight, TextureFormat.RGBA32, true)
                {
                    wrapModeV = TextureWrapMode.Clamp,
                };
                picture.SetPixels32(Array.ConvertAll(SurfacePictures.Dirt(strength), a => new Color32(255, 255, 255, a)));
                picture.Apply(true, true);
                return picture;
            });
            material.mainTextureScale = new Vector2((float)(1 / SurfacePictures.DirtM), 1);
            Dull(material);
        });

        /// <summary>
        /// A rough wall with the picture of a look, whose light changes only with the height: <paramref name="shade"/> (twice the value, 0-1) from the ground up to
        /// <paramref name="topM"/> metres. Without relief: nobody comes near.
        /// </summary>
        public Material? Plaster(string name, SceneLook look, Color colour, byte[] shade, float topM) => _copy(name, Surface, material =>
        {
            var tile = (float)look.TileM!.Value;
            material.color = colour;
            material.mainTexture = Load(look.Textures!.Albedo);
            material.mainTextureScale = Vector2.one / tile; // the mesh has metres
            material.SetTexture(DetailMap, Picture(name, () =>
            {
                var picture = new Texture2D(1, shade.Length, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
                picture.SetPixels32(Array.ConvertAll(shade, v => new Color32(v, v, v, 255)));
                picture.Apply(false, true);
                return picture;
            }));
            material.SetTextureScale(DetailMap, new Vector2(0, tile / topM)); // on top of the main scale
            material.SetFloat(Smoothness, 0.05f);
            material.SetFloat(Metallic, 0);
        });

        /// <inheritdoc/>
        public void Dispose()
        {
            SceneQuality.Changed -= Follow;
            foreach (var picture in _pictures.Values)
            {
                SiteBuilder.DestroyNow(picture);
            }
            _pictures.Clear();
            _made.Clear();
        }

        /// <summary>Takes the shine from a see-through material.</summary>
        internal static void Dull(Material? material)
        {
            if (material == null)
            {
                return;
            }
            material.SetFloat(Smoothness, 0);
            material.SetColor(Specular, Color.clear);
        }

        private void Texture(Material material, SceneLook look, SceneTextures textures)
        {
            if (look.Surface == SceneSurface.HazardStripes)
            {
                var stripes = Resources.Load<Material>(Stripes);
                material.mainTexture = stripes.mainTexture;
                material.SetTexture(BumpMap, stripes.GetTexture(BumpMap));
            }
            else
            {
                material.mainTexture = Load(textures.Albedo);
                material.SetTexture(BumpMap, textures.Normal != null ? Load(textures.Normal) : null);
            }
            var tile = (float)look.TileM!.Value;
            material.mainTextureScale = Vector2.one / tile; // the meshes have metres
            if (SurfacePictures.Range(look.Surface) > 0)
            {
                material.SetTexture(DetailMap, Picture($"Patches {look.Surface}", () => Grey(SurfacePictures.Patches(look.Surface), SurfacePictures.PatchSize)));
                material.SetTextureScale(DetailMap, Vector2.one * (tile / (float)SurfacePictures.PatchM)); // on top of the main scale
            }
            if (textures.Roughness is { } roughness)
            {
                var metallic = (byte)Math.Round(255 * (look.Metallic ?? 0));
                material.SetTexture(GlossMap, Picture($"Gloss {FileName(roughness)} {metallic}", () => PackGloss(Load(roughness), metallic, r => Wetted(look, r))));
            }
        }

        private static string FileName(string file) => System.IO.Path.GetFileNameWithoutExtension(file);

        private static Texture2D? Load(string file)
        {
            var texture = Resources.Load<Texture2D>(Textures + FileName(file));
            if (texture == null)
            {
                Debug.LogError($"[Scene] texture Resources/{Textures}{FileName(file)} is missing");
            }
            return texture;
        }

        // Unity reads metal from red and smoothness from alpha of one picture; the files hold roughness as grey.
        private static Texture2D PackGloss(Texture2D? rough, byte metallic, Func<double, double> wet)
        {
            if (rough == null)
            {
                return Grey(new byte[] { 128 }, 1);
            }
            var pixels = Array.ConvertAll(rough.GetPixels32(), p => new Color32(metallic, 0, 0, (byte)Math.Round(255 * (1 - wet(p.r / 255.0)))));
            var gloss = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, true, true) { anisoLevel = 4 };
            gloss.SetPixels32(pixels);
            gloss.Apply(true, true);
            return gloss;
        }

        private static Texture2D Grey(byte[] values, int size)
        {
            var picture = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            picture.SetPixels32(Array.ConvertAll(values, v => new Color32(v, v, v, 255)));
            picture.Apply(true, true);
            return picture;
        }

        private Texture2D Bump(bool stranded) => Picture(stranded ? "Strands" : "Brushed", () =>
        {
            var bytes = SurfacePictures.Relief(stranded);
            var pixels = new Color32[bytes.Length / 3];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(bytes[3 * i], bytes[3 * i + 1], bytes[3 * i + 2], 255); // alpha 1: x is in red
            }
            var picture = new Texture2D(SurfacePictures.ReliefSize, SurfacePictures.ReliefSize, TextureFormat.RGBA32, true, true) { anisoLevel = 8 };
            picture.SetPixels32(pixels);
            picture.Apply(true, true);
            return picture;
        });

        private Texture2D Picture(string name, Func<Texture2D> paint)
        {
            if (!_pictures.TryGetValue(name, out var picture))
            {
                picture = _pictures[name] = paint();
                picture.name = name;
            }
            return picture;
        }

        // The roughness in this weather.
        private double Wetted(SceneLook look, double dry) => _air != null && GroundOf(look.Surface) is { } ground ? GroundLook.Roughness(_air, ground, dry) : dry;

        private void Follow()
        {
            foreach (var made in _made)
            {
                if (made.Material != null)
                {
                    Set(made);
                }
            }
        }

        // The keywords of the asset of this quality; a build has no other combinations.
        private void Set(Made made)
        {
            var (material, look) = (made.Material, made.Look);
            var resource = Resource(look, SceneQuality.Current);
            void Use(string keyword, bool on)
            {
                if (on)
                {
                    material.EnableKeyword(keyword);
                }
                else
                {
                    material.DisableKeyword(keyword);
                }
            }
            Use("_NORMALMAP", resource == Relief || resource == Gloss || resource == ShiningRelief);
            Use("_METALLICSPECGLOSSMAP", resource == Gloss);
            var tint = _air != null && GroundOf(look.Surface) is { } ground ? GroundLook.Tint(_air, ground) : new Point3(1, 1, 1);
            double Part(double wet) => 1 + (wet - 1) * _soaked;
            material.color = OnLit(look, Tinted(made.Colour, new Point3(Part(tint.X), Part(tint.Y), Part(tint.Z))));
            // With the map, which is painted wet, the number only scales it.
            var (dry, now) = (1 - (look.Roughness ?? 1), 1 - Wetted(look, look.Roughness ?? 1));
            var soaked = dry + (now - dry) * _soaked;
            material.SetFloat(Smoothness, (float)(resource != Gloss ? soaked : now > 0 ? soaked / now : 1));
            material.SetFloat(Metallic, (float)(look.Metallic ?? 0));
        }

        // Metal mirrors in its own colour, as in version 3.
        private static Color OnLit(SceneLook look, Color colour)
        {
            var (light, metal) = (colour.linear, look.Metallic ?? 0);
            var lit = SurfacePictures.OnLit(look.Surface, new Point3(light.r, light.g, light.b));
            float Of(double own, double shown) => (float)(shown + (own - shown) * metal);
            var made = new Color(Of(light.r, lit.X), Of(light.g, lit.Y), Of(light.b, lit.Z)).gamma;
            made.a = colour.a;
            return made;
        }

        private readonly struct Made
        {
            public Made(Material material, SceneLook look, Color colour)
            {
                Colour = colour;
                Material = material;
                Look = look;
            }

            public Material Material { get; }

            public SceneLook Look { get; }

            /// <summary>Its colour when it is dry.</summary>
            public Color Colour { get; }
        }
    }
}
