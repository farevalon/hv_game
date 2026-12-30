#nullable enable

using System;
using System.Collections.Generic;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// One material per look of scene.json (T-416): a copy of a material asset, never made from a shader by name, which would be
    /// stripped from the build. What light falls on is made by <see cref="SceneSurfaces"/> (T-421); displays, transparency and letters have
    /// assets of their own in <c>Resources/Scene</c>.
    /// </summary>
    public sealed class SceneLooks : IDisposable
    {
        /// <summary>The asset for looks that glow or are drawn without light.</summary>
        public const string GlowResource = "Scene/Glow";

        /// <summary>The asset for looks one can see through, and smoke.</summary>
        public const string TranslucentResource = "Scene/Translucent";

        /// <summary>The asset for the letters of signs: transparent, and they glow in the colour of the ink.</summary>
        public const string LettersResource = "Scene/Letters";

        /// <summary>The asset of puddles: the ground shows through, and they mirror the sky.</summary>
        public const string PuddleResource = "Scene/Puddle";

        /// <summary>The asset of the volcano on the horizon.</summary>
        public const string VolcanoResource = "Scene/Volcano";

        /// <summary>The asset of an eruption's column of ash and fountain of lava.</summary>
        public const string EruptionResource = "Scene/Eruption";

        /// <summary>The asset of the film of ash on the equipment.</summary>
        public const string AshFilmResource = "Scene/AshFilm";

        /// <summary>The asset of the snow on the equipment.</summary>
        public const string SnowFilmResource = "Scene/SnowFilm";

        /// <summary>The asset of the snow or ash on what lies outside the fence.</summary>
        public const string LandCoverResource = "Scene/LandCover";

        /// <summary>The shimmering air in extreme heat (T-471).</summary>
        public const string ShimmerResource = "Scene/Shimmer";

        /// <summary>The asset of the lines of lightning between clouds.</summary>
        public const string LightningResource = "Scene/Lightning";

        /// <summary>The assets of the thermographic camera's picture: what is solid, and what one looks through.</summary>
        public const string HeatResource = "Scene/Heat", HeatSeeThroughResource = "Scene/HeatSeeThrough";

        /// <summary>The asset of rain and snow in the air.</summary>
        public const string FallingResource = "Scene/Falling";

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int SpecularId = Shader.PropertyToID("_SpecColor");

        private static readonly int AlphaToMaskId = Shader.PropertyToID("_AlphaToMask");
        private static readonly int InkSeenId = Shader.PropertyToID("_InkSeen");
        private static readonly int BehindSeenId = Shader.PropertyToID("_BehindSeen");

        private const float Sheen = 0.04f; // what paint and plastic mirror

        private readonly SceneFile _scene;
        private readonly Dictionary<string, Material?> _materials = new Dictionary<string, Material?>();
        private readonly List<Material> _own = new List<Material>();

        private readonly SceneSurfaces _surfaces;

        /// <summary>The looks of a scene; in the weather <paramref name="air"/> the ground is wet or bleached (T-435).</summary>
        public SceneLooks(SceneFile scene, Atmosphere? air = null)
        {
            _scene = scene;
            _surfaces = new SceneSurfaces(Copy, air);
        }

        private Texture2D? _patches;

        /// <summary>The soft patches of <see cref="GroundLook.PatchPicture"/> as a grey picture that repeats.</summary>
        public Texture2D Patches
        {
            get
            {
                if (_patches == null)
                {
                    _patches = new Texture2D(GroundLook.PatchSide, GroundLook.PatchSide, TextureFormat.R8, true, true) { name = "Patches" };
                    _patches.SetPixelData(GroundLook.PatchPicture(), 0);
                    _patches.Apply(true, true);
                }
                return _patches;
            }
        }

        /// <summary>Every material made so far.</summary>
        public IEnumerable<Material> Made
        {
            get
            {
                foreach (var material in _own)
                {
                    yield return material;
                }
                foreach (var material in _materials.Values)
                {
                    if (material != null)
                    {
                        yield return material;
                    }
                }
            }
        }

        /// <summary>Destroys the materials and their painted pictures.</summary>
        public void Dispose()
        {
            foreach (var material in Made)
            {
                SiteBuilder.DestroyNow(material);
            }
            _surfaces.Dispose();
            SiteBuilder.DestroyNow(_patches);
        }

        /// <summary>How wet the ground is, as a share of the weather's look (<see cref="SceneSurfaces.Soak"/>).</summary>
        public void Soak(double share) => _surfaces.Soak(share);

        /// <summary>The material of a look, or null (with an error in the log) if its asset is missing.</summary>
        public Material? For(string look)
        {
            if (!_materials.TryGetValue(look, out var material))
            {
                material = _materials[look] = Make(look, _scene.Looks[look]);
            }
            return material;
        }

        /// <summary>The material of letters in <paramref name="ink"/> with the picture of a font.</summary>
        public Material? Letters(string ink, Texture picture) => Special($"letters {ink}", LettersResource, m =>
        {
            m.color = Color.black;
            m.mainTexture = picture;
            m.SetColor(EmissionId, Colour(ink));
            // Dark letters stand on light boards, light ones on dark boards.
            var seen = Colour(ink).grayscale;
            m.SetFloat(InkSeenId, seen);
            m.SetFloat(BehindSeenId, seen < 0.5f ? 0.9f : 0.3f);
        });

        /// <summary>The dirt at the foot of what has this look, or null if it stays clean.</summary>
        public Material? DirtOn(string look)
        {
            var strength = SurfacePictures.DirtOn(_scene.Looks[look].Surface);
            var name = $"Dirt {strength}";
            if (strength > 0 && !_materials.ContainsKey(name))
            {
                _materials[name] = _surfaces.Dirt(name, strength);
            }
            return strength > 0 ? _materials[name] : null;
        }

        /// <summary>A shade on the ground: black, as dark as the picture is opaque.</summary>
        public Material? Shade(string name, Texture picture)
        {
            var material = Own(name, TranslucentResource);
            if (material != null)
            {
                material.color = Color.black;
                material.mainTexture = picture;
                SceneSurfaces.Dull(material);
                material.renderQueue -= 10; // below everything else that is see-through
            }
            return material;
        }

        /// <summary>
        /// The opacity for something in <paramref name="colour"/> that looks as in version 3 (<see cref="ToneMap.Opacity"/>), in front of the site.
        /// The darkest part of the colour decides: that is where a bright background would shine through most.
        /// </summary>
        public static float SeeThrough(float opacity, Color colour) =>
            (float)ToneMap.Opacity(opacity, Mathf.Min(colour.r, Mathf.Min(colour.g, colour.b)), SceneSurfaces.GravelSeen);

        /// <summary>The colour of a look, with its opacity.</summary>
        public Color ColourOf(string look) => Base(_scene.Looks[look]);

        /// <summary>
        /// A material that shows <paramref name="picture"/> in <paramref name="colour"/> (linear, may be above 1) without any shine, for what lies outside the
        /// fence (T-417). The fence's asset cuts out what is clear in the picture, so plants need no asset and no shader variant of their own.
        /// </summary>
        public Material? Land(string name, bool cutOut, Texture? picture, System.Numerics.Vector3 colour)
        {
            var material = Own(name, cutOut ? "Materials/Fence_ChainLink" : SiteBuilder.GreyboxResource);
            if (material != null)
            {
                material.mainTexture = picture;
                material.mainTextureScale = Vector2.one;
                material.color = new Color(Mathf.LinearToGammaSpace(colour.X), Mathf.LinearToGammaSpace(colour.Y), Mathf.LinearToGammaSpace(colour.Z));
                SceneSurfaces.Dull(material);
                material.SetFloat(AlphaToMaskId, cutOut ? 1 : 0); // with samples at edges, leaves and grass are cut out smoothly
            }
            return material;
        }

        /// <summary>The walls outside (T-476): <paramref name="look"/>'s picture as a rough plaster in <paramref name="colour"/>, shaded from the ground up to <paramref name="topM"/>.</summary>
        public Material? Plaster(string look, System.Numerics.Vector3 colour, byte[] shade, float topM)
        {
            var own = _scene.Looks[look];
            var tint = own.Tint ?? new Point3(1, 1, 1);
            var material = own.Textures == null ? null : _surfaces.Plaster($"Plaster {look}", own, new Color(Mathf.LinearToGammaSpace(colour.X * (float)tint.X),
                Mathf.LinearToGammaSpace(colour.Y * (float)tint.Y), Mathf.LinearToGammaSpace(colour.Z * (float)tint.Z)), shade, topM);
            if (material != null)
            {
                _own.Add(material);
            }
            return material;
        }

        /// <summary>A material of its own for something that changes while it is seen (T-417): <paramref name="resource"/> is one of the assets above.</summary>
        public Material? Own(string name, string resource)
        {
            var material = Copy(name, resource, _ => { });
            if (material != null)
            {
                _own.Add(material);
            }
            return material;
        }

        /// <summary>Lets a material glow in <paramref name="colour"/>, whatever light falls on it; <paramref name="opacity"/> counts for a transparent one.</summary>
        public static void Shine(Material? material, Color colour, float opacity = 1)
        {
            if (material == null)
            {
                return;
            }
            material.color = new Color(0, 0, 0, opacity);
            material.SetColor(EmissionId, colour);
        }

        /// <summary>As <see cref="Shine"/>, in the colours of a picture.</summary>
        public static void ShinePicture(Material? material, Texture picture)
        {
            if (material != null)
            {
                material.mainTexture = picture;
                material.SetTexture(EmissionMapId, picture);
                Shine(material, Color.white);
            }
        }

        /// <summary>A light that throws no shadow is not blocked: signs drawn without light, and what one can see through.</summary>
        public bool CastsShadow(string look) =>
            !_scene.Looks[look].Unlit && _scene.Looks[look].Alpha == null && _scene.Looks[look].Surface != SceneSurface.ChainLink;

        /// <summary>A colour <c>#rrggbb</c> of the file (sRGB).</summary>
        public static Color Colour(string hex) => new Color32(Convert.ToByte(hex.Substring(1, 2), 16),
            Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16), 255);

        // The texture is multiplied with the tint. A material's colour is sRGB, and Unity makes it linear again.
        private static Color Base(SceneLook look)
        {
            if (look.Unlit)
            {
                return Color.black;
            }
            var tint = look.Tint ?? new Point3(1, 1, 1);
            return new Color(Mathf.LinearToGammaSpace((float)tint.X), Mathf.LinearToGammaSpace((float)tint.Y),
                Mathf.LinearToGammaSpace((float)tint.Z), (float)(look.Alpha ?? 1));
        }

        private Material? Make(string name, SceneLook look)
        {
            if (look.Surface == SceneSurface.ChainLink)
            {
                return _surfaces.Fence(name, look, Base(look));
            }
            if (look.Unlit)
            {
                return Copy(name, GlowResource, m => Shine(m, Colour(look.Colour)));
            }
            return look.Alpha == null ? _surfaces.Lit(name, look, Base(look)) : Copy(name, TranslucentResource, m =>
            {
                var colour = Base(look);
                colour.a = SeeThrough(colour.a, colour);
                m.color = colour;
                // Simple Lit reads the smoothness from the alpha of the specular colour (as SiteBuilder.MaterialFor).
                var smoothness = (float)(1 - (look.Roughness ?? 1));
                m.SetFloat(SmoothnessId, smoothness);
                m.SetColor(SpecularId, new Color(Sheen, Sheen, Sheen, smoothness));
            });
        }

        private Material? Special(string key, string resource, Action<Material> set)
        {
            if (!_materials.TryGetValue(key, out var material))
            {
                material = _materials[key] = Copy(key, resource, set);
            }
            return material;
        }

        private static Material? Copy(string name, string resource, Action<Material> set)
        {
            var asset = Resources.Load<Material>(resource);
            if (asset == null)
            {
                Debug.LogError($"[Scene] material Resources/{resource} is missing: {name} stays unshaded");
                return null;
            }
            var material = new Material(asset) { name = name };
            set(material);
            return material;
        }
    }
}
