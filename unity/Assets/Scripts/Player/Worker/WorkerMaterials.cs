#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The materials of one worker (T-422): version 3's colours and finishes (its <c>WorkerMeshes.Finish</c>) on copies of the assets in
    /// <c>Resources/Worker</c>, whose shader multiplies the colours of the points. Soot falls on the clothes only, the glow on everything.
    /// </summary>
    public sealed class WorkerMaterials : IDisposable
    {
        /// <summary>Cloth and leather, with a relief; everything else on the worker; and the tools, whose gloss is a picture.</summary>
        public const string ClothResource = "Worker/Cloth", SmoothResource = "Worker/Smooth", ToolResource = "Worker/Tool";

        /// <summary>The number of finishes a tool's parts can have.</summary>
        public static readonly int Finishes = Enum.GetValues(typeof(ToolFinish)).Length;

        /// <summary>
        /// Bare metal shows its surroundings, and the scene has no reflections to show: with version 3's full share it would be black.
        /// </summary>
        public const float MetalShare = 0.4f;

        private static readonly int BumpMap = Shader.PropertyToID("_BumpMap"), BumpScale = Shader.PropertyToID("_BumpScale"), Smoothness = Shader.PropertyToID("_Smoothness"),
            Emission = Shader.PropertyToID("_EmissionColor"), GlossMap = Shader.PropertyToID("_MetallicGlossMap"), Cull = Shader.PropertyToID("_Cull");

        private static readonly Color Shine = new Color(0.05f, 0.05f, 0.045f); // reflective tape stays visible in the shade
        private static readonly Color SootColour = Srgb(0x1c1a18), GlowColour = Srgb(0x9fd0ff);

        private readonly Dictionary<(string Name, bool OnHead, WorkerFinish Finish), Material> _parts = new Dictionary<(string, bool, WorkerFinish), Material>();
        private readonly Dictionary<(uint, WorkerFinish), Material> _arms = new Dictionary<(uint, WorkerFinish), Material>();
        private readonly Dictionary<string, Texture2D> _pictures = new Dictionary<string, Texture2D>();
        private readonly Func<string, bool, uint> _own;
        private readonly Func<string, bool, uint?>? _paint;
        private readonly bool _closedEyes;
        private Material? _tool, _visor;
        private WorkerLook? _look;
        private (double Soot, double Glow) _tint;

        /// <summary>
        /// For a worker whose model has the colours <paramref name="own"/> (name of the material, on the head). <paramref name="paint"/> are
        /// the colours of somebody without a <see cref="WorkerLook"/> (null = the model's own): the casualty, whose eyes are closed.
        /// </summary>
        public WorkerMaterials(Func<string, bool, uint> own, Func<string, bool, uint?>? paint = null, bool closedEyes = false) =>
            (_own, _paint, _closedEyes) = (own, paint, closedEyes);

        /// <summary>The colours in the imported file, for the constructor.</summary>
        public static Func<string, bool, uint> OfModel()
        {
            var own = new Dictionary<(string, bool), uint>();
            var prefab = Resources.Load<GameObject>(PlayerView.WorkerResource);
            foreach (var name in prefab != null ? WorkerMeshes.Names : Array.Empty<string>())
            {
                foreach (var m in WorkerMeshes.SkinsOf(prefab!, name).SelectMany(s => s.sharedMaterials).Where(m => m != null))
                {
                    if (SiteBuilder.BaseColourOf(m) is { } c)
                    {
                        Color32 b = c;
                        own[(m.name, name.Contains("Head"))] = (uint)(b.r << 16 | b.g << 8 | b.b);
                    }
                }
            }
            return (name, head) => own.TryGetValue((name, head), out var rgb) ? rgb : 0xffffff;
        }

        /// <summary>A colour 0xRRGGBB.</summary>
        public static Color Srgb(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <summary>The material of a part of the worker in <paramref name="look"/>; call <see cref="Dress"/> first.</summary>
        public Material? Part(string name, bool onHead)
        {
            var finish = _look?.Finish(name, onHead) ?? WorkerLook.FinishOf(name, onHead);
            if (!_parts.TryGetValue((name, onHead, finish), out var material))
            {
                if (Made(finish) is not { } made)
                {
                    return null;
                }
                made.name = $"Worker {name}";
                _parts[(name, onHead, finish)] = material = made;
                Tint(name, onHead, finish, material);
            }
            return material;
        }

        /// <summary>The colours of <paramref name="look"/>.</summary>
        public void Dress(WorkerLook look)
        {
            _look = look;
            TintAll();
        }

        /// <summary>Soot on the clothes and a glow over the whole body, each 0..1.</summary>
        public void Burn(double soot, double glow)
        {
            if (_tint != (soot, glow))
            {
                _tint = (soot, glow);
                TintAll();
            }
        }

        /// <summary>The sleeve, or the glove or bare hand, of the first-person view.</summary>
        public Material? Arm(uint colour, WorkerFinish finish)
        {
            if (!_arms.TryGetValue((colour, finish), out var material) && Made(finish) is { } made)
            {
                made.name = $"Arm {colour:x6}";
                made.color = Srgb(colour);
                made.SetColor(Emission, Color.black);
                _arms[(colour, finish)] = material = made;
            }
            return material;
        }

        /// <summary>The material of every tool: colours from the points, gloss and metal from a picture with one texel per finish.</summary>
        public Material? Tool
        {
            get
            {
                if (_tool == null && Copy(ToolResource) is { } tool)
                {
                    var gloss = new byte[4 * Finishes];
                    foreach (ToolFinish finish in Enum.GetValues(typeof(ToolFinish)))
                    {
                        var (roughness, metallic) = HandTools.Gloss(finish);
                        gloss[4 * (int)finish] = (byte)Math.Round(255 * metallic * MetalShare);
                        gloss[4 * (int)finish + 3] = (byte)Math.Round(255 * (1 - roughness));
                    }
                    var picture = Picture("gloss", Finishes, 1, true, () => gloss);
                    picture.filterMode = FilterMode.Point;
                    tool.SetTexture(GlossMap, picture);
                    tool.SetFloat(Smoothness, 1);
                    _tool = tool;
                }
                return _tool;
            }
        }

        /// <summary>The clear face shield, seen from both sides.</summary>
        public Material? Visor
        {
            get
            {
                if (_visor == null && Copy(SceneLooks.TranslucentResource) is { } visor)
                {
                    var colour = Srgb(HandTools.VisorColour);
                    colour.a = (float)HandTools.VisorOpacity;
                    visor.color = colour;
                    visor.SetFloat(Cull, 0);
                    _visor = visor;
                }
                return _visor;
            }
        }

        /// <summary>Destroys what it made.</summary>
        public void Dispose()
        {
            foreach (var made in _parts.Values.Concat(_arms.Values).Append(_tool).Append(_visor))
            {
                SiteBuilder.DestroyNow(made);
            }
            foreach (var picture in _pictures.Values)
            {
                SiteBuilder.DestroyNow(picture);
            }
            _parts.Clear();
            _arms.Clear();
            _pictures.Clear();
            (_tool, _visor) = (null, null);
        }

        private void TintAll()
        {
            foreach (var part in _parts)
            {
                Tint(part.Key.Name, part.Key.OnHead, part.Key.Finish, part.Value);
            }
        }

        private void Tint(string name, bool onHead, WorkerFinish finish, Material material)
        {
            var rgb = name == WorkerKit.Name ? 0xffffffu : (_look != null ? _look.Paint(name, onHead) : _paint?.Invoke(name, onHead)) ?? _own(name, onHead);
            var clean = Srgb(rgb);
            var clothes = !onHead && finish != WorkerFinish.Skin && name != WorkerHands.GloveMaterial;
            if (finish == WorkerFinish.Face || finish == WorkerFinish.Reflective)
            {
                // The picture is laid over the colour once; the material only darkens it.
                material.mainTexture = finish == WorkerFinish.Face
                    ? Picture($"face {rgb:x6}", WorkerPaint.Size, WorkerPaint.Size, false, () => WorkerPaint.Over(WorkerPaint.Face(_closedEyes), rgb))
                    : Picture($"band {rgb:x6}", WorkerPaint.BandWidth, 1, false, () => WorkerPaint.Over(WorkerPaint.Band(), rgb));
                clean = Color.white;
            }
            material.color = clothes ? Color.Lerp(clean, SootColour, 0.7f * (float)_tint.Soot) : clean;
            var glow = GlowColour * (float)(_tint.Glow * ElectrocutionLook.BodyGlow);
            material.SetColor(Emission, finish == WorkerFinish.Reflective ? glow + Shine : glow);
        }

        private Material? Made(WorkerFinish finish)
        {
            var cloth = finish == WorkerFinish.Cloth || finish == WorkerFinish.Leather;
            if (Copy(cloth ? ClothResource : SmoothResource) is not { } m)
            {
                return null;
            }
            m.SetFloat(Smoothness, 1 - finish switch
            {
                WorkerFinish.Plastic => 0.3f,
                WorkerFinish.Rubber => 0.38f,
                WorkerFinish.Reflective => 0.35f,
                WorkerFinish.Leather => 0.6f,
                WorkerFinish.Skin or WorkerFinish.Face => 0.6f,
                WorkerFinish.Hair => 0.7f,
                WorkerFinish.Kit => 0.5f,
                _ => 0.8f, // a soft sheen: the folds of dark cloth stay visible
            });
            if (cloth)
            {
                m.SetTexture(BumpMap, Picture("cloth", WorkerPaint.Size, WorkerPaint.Size, true, () => WithAlpha(WorkerPaint.Cloth())));
                m.SetFloat(BumpScale, finish == WorkerFinish.Leather ? 0.5f : 1);
                m.mainTextureScale = Vector2.one * (float)(1 / (WorkerPaint.ClothM * (finish == WorkerFinish.Leather ? 0.5 : 1)));
            }
            else if (finish == WorkerFinish.Face)
            {
                var scale = (float)(1 / WorkerPaint.FaceM);
                m.mainTextureScale = Vector2.one * scale;
                m.mainTextureOffset = new Vector2(0.5f, 0.5f + (float)WorkerPaint.FaceMiddleM * scale);
            }
            return m;
        }

        private static byte[] WithAlpha(byte[] rgb)
        {
            var pixels = new byte[rgb.Length / 3 * 4];
            for (var i = 0; i < rgb.Length / 3; i++)
            {
                (pixels[4 * i], pixels[4 * i + 1], pixels[4 * i + 2], pixels[4 * i + 3]) = (rgb[3 * i], rgb[3 * i + 1], rgb[3 * i + 2], 255);
            }
            return pixels;
        }

        // Rows in version 3's order: the coordinates are its own too. Data (reliefs, gloss) is not a colour.
        private Texture2D Picture(string name, int width, int height, bool data, Func<byte[]> pixels)
        {
            if (!_pictures.TryGetValue(name, out var picture))
            {
                _pictures[name] = picture = new Texture2D(width, height, TextureFormat.RGBA32, name != "gloss", data)
                {
                    name = $"Worker {name}",
                    wrapMode = name == "cloth" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                    anisoLevel = 4,
                };
                picture.SetPixelData(pixels(), 0);
                picture.Apply(name != "gloss", true);
            }
            return picture;
        }

        private static Material? Copy(string resource)
        {
            var asset = Resources.Load<Material>(resource);
            if (asset == null)
            {
                Debug.LogError($"[Worker] material Resources/{resource} is missing");
                return null;
            }
            return new Material(asset);
        }
    }
}
