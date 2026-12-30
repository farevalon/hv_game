#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Puddles, a thin cover of snow or a gray film of ash on the ground of a run (T-435, T-457): skins on what looks up, with pictures of <see cref="GroundLook"/>. For the
    /// eye only: no colliders, and a millimetre high, so the yellow line stays on top. A day without either makes nothing. How dark and
    /// glossy the wet ground itself is belongs to its materials (<see cref="SceneSurfaces"/>).
    /// </summary>
    internal sealed class WeatherGround : IDisposable
    {
        private const double LiftM = 0.001;
        private const int Below = 20; // before the shade at the foot of equipment, which lies on snow too

        private static readonly int Mirror = Shader.PropertyToID("_Mirror"), Most = Shader.PropertyToID("_Most"), Through = Shader.PropertyToID("_Through"), Amount = Shader.PropertyToID("_Amount");

        private static readonly int PatchesId = Shader.PropertyToID("_Patches"), ColourId = Shader.PropertyToID("_Colour"), SnowId = Shader.PropertyToID("_Snow"), DustId = Shader.PropertyToID("_Dust"),
            CutId = Shader.PropertyToID("_Cut"), RowsId = Shader.PropertyToID("_Rows"), EavesId = Shader.PropertyToID("_Eaves"), EavesYId = Shader.PropertyToID("_EavesY"), EavesMId = Shader.PropertyToID("_EavesM"), EavesToneId = Shader.PropertyToID("_EavesTone");

        private readonly Atmosphere _air;
        private readonly SceneLooks _looks;
        private readonly IReadOnlyList<Point2> _clear;
        private readonly GroundRoof? _roof;
        private readonly Dictionary<GroundKind, ShapeMesh> _skins = new Dictionary<GroundKind, ShapeMesh>();
        private readonly List<Material> _puddles = new List<Material>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();

        /// <summary>The ground of a run; <paramref name="clear"/> are the places kept free of snow and ash.</summary>
        public WeatherGround(Atmosphere air, SceneLooks looks, IReadOnlyList<Point2> clear, GroundRoof? roof)
        {
            _air = air;
            _looks = looks;
            _clear = clear;
            _roof = roof;
        }

        /// <summary>What <see cref="Draw"/> made, or null.</summary>
        internal GameObject? Drawn { get; private set; }

        /// <summary>The weather lies on the ground.</summary>
        public bool Lies => _air.Puddles > 0 || _air.Snow > 0 || _air.Ash > 0;

        /// <summary>Adds the ground of a drawing that stands at <paramref name="pose"/>.</summary>
        public void Add(SceneFile scene, Dictionary<string, ShapeMesh> meshes, ScenePose pose)
        {
            if (!Lies)
            {
                return;
            }
            foreach (var (look, mesh) in meshes.Select(m => (m.Key, m.Value)))
            {
                if (SceneSurfaces.GroundOf(scene.Looks[look].Surface) is { } kind)
                {
                    if (!_skins.TryGetValue(kind, out var skin))
                    {
                        skin = _skins[kind] = new ShapeMesh();
                    }
                    skin.Add(mesh.Top(pose, LiftM), ScenePose.Origin);
                }
            }
        }

        /// <summary>Draws what was added, under a new object "Weather ground".</summary>
        public void Draw(Transform parent)
        {
            if (!Lies)
            {
                return;
            }
            var root = SceneView.Holder("Weather ground", parent);
            Drawn = root.gameObject;
            foreach (var (kind, skin) in _skins.Select(s => (s.Key, s.Value)))
            {
                var (_, puddles, snow, ash) = GroundLook.On(_air, kind);
                if (skin.Triangles.Count == 0 || puddles <= 0 && snow <= 0 && ash <= 0)
                {
                    continue;
                }
                var mesh = SceneView.ToMesh($"{kind}", skin.InUnity());
                _made.Add(mesh);
                var renderer = SceneView.Renderer(snow > 0 ? $"Snow on {kind}" : ash > 0 ? $"Ash on {kind}" : $"Puddles on {kind}", root, mesh);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterial = snow > 0
                    ? Dry($"Snow on {kind}", GroundLook.SnowColour, GroundLook.SitePixels, GroundLook.SiteM, (x, z) => GroundLook.SnowAt(x, z, snow, _clear, _roof))
                    : ash > 0 ? Dry($"Ash on {kind}", GroundLook.AshColour, GroundLook.SitePixels, GroundLook.SiteM, (x, z) => GroundLook.AshAt(x, z, ash, _clear, _roof), true)
                    : Puddles($"Puddles on {kind}", (x, z) => GroundLook.PuddleAt(x, z, puddles, _roof));
            }
        }

        /// <summary>How far the puddles of a coming storm have filled (T-450): 0 none, 1 as in the look of the weather.</summary>
        public void Soak(double share)
        {
            foreach (var puddle in _puddles)
            {
                if (puddle != null)
                {
                    puddle.SetFloat(Amount, (float)share);
                }
            }
        }

        /// <summary>
        /// The snow or ash on the land outside as a second material over its own (T-471), or null on a day without. <paramref name="cut"/>: only where the picture of the
        /// plants is opaque (its property <see cref="CutPicture"/>); <paramref name="building"/>: the one whose roof is covered as a whole.
        /// </summary>
        public Material? OnLand(GroundKind kind, bool cut = false, SceneBuilding? building = null)
        {
            var (_, _, snow, ash) = GroundLook.On(_air, kind);
            var material = snow > 0 || ash > 0 ? _looks.Own($"{(snow > 0 ? "Snow" : "Ash")} on {kind}", SceneLooks.LandCoverResource) : null;
            if (material == null)
            {
                return null;
            }
            var colour = snow > 0 ? GroundLook.SnowColour : GroundLook.AshColour;
            material.renderQueue -= Below;
            material.SetTexture(PatchesId, _looks.Patches);
            material.SetVector(ColourId, new Vector4((float)colour.X, (float)colour.Y, (float)colour.Z, 1)); // linear
            material.SetFloat(SnowId, (float)snow);
            material.SetFloat(DustId, (float)(GroundLook.AshHides * ash));
            material.SetFloat(CutId, cut ? 1 : 0);
            material.SetFloat(RowsId, kind == GroundKind.Plants ? (float)PlantPictures.Height / PlantPictures.Cell : 0);
            if (building != null)
            {
                const float over = 0.5f; // the roof stands out this far at most
                material.SetVector(EavesId, new Vector4((float)building.Min.X - over, (float)building.Min.Z - over, (float)building.Max.X + over, (float)building.Max.Z + over));
                material.SetFloat(EavesYId, (float)(building.Max.Y + GroundLook.RoofThickM));
                material.SetFloat(EavesMId, (float)(snow > 0 ? GroundLook.EavesSnowM : GroundLook.EavesAshM));
                material.SetVector(EavesToneId, new Vector4((float)GroundLook.EavesTone.Upper, (float)GroundLook.EavesTone.Lower));
            }
            return material;
        }

        /// <summary>The picture that cuts <see cref="OnLand"/> out.</summary>
        public static readonly int CutPicture = Shader.PropertyToID("_Main");

        /// <summary>Destroys the meshes and pictures.</summary>
        public void Dispose()
        {
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
            _made.Clear();
        }

        private Material? Dry(string name, Point3 colour, int pixels, double sideM, Func<double, double, double> opacity, bool ash = false)
        {
            var material = Cover(name, SceneLooks.TranslucentResource, pixels, sideM, opacity, ash);
            var most = ash ? GroundLook.AshLightest : 1;
            var (r, g, b) = (most * colour.X, most * colour.Y, most * colour.Z);
            if (material != null)
            {
                material.color = new Color((float)r, (float)g, (float)b).gamma;
                SceneSurfaces.Dull(material);
            }
            return material;
        }

        private Material? Puddles(string name, Func<double, double, double> opacity)
        {
            var material = Cover(name, SceneLooks.PuddleResource, GroundLook.SitePixels, GroundLook.SiteM, opacity);
            if (material != null)
            {
                var (down, most, through) = Atmosphere.Water;
                material.SetFloat(Mirror, (float)down);
                material.SetFloat(Most, (float)most);
                material.SetFloat(Through, (float)through);
                _puddles.Add(material);
            }
            return material;
        }

        private Material? Cover(string name, string resource, int pixels, double sideM, Func<double, double, double> opacity, bool ash = false)
        {
            var material = _looks.Own(name, resource);
            if (material == null)
            {
                return null;
            }
            var picture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, true) { name = name, anisoLevel = 8 };
            var cover = Array.ConvertAll(GroundLook.Paint(pixels, sideM, opacity), a => new Color32(255, 255, 255, a));
            if (ash)
            {
                var shades = GroundLook.Paint(pixels, sideM, GroundLook.AshShadeSeen);
                for (var i = 0; i < cover.Length; i++)
                {
                    cover[i] = new Color32(shades[i], shades[i], shades[i], cover[i].a);
                }
            }
            picture.SetPixels32(cover);
            picture.Apply(true, true);
            _made.Add(picture);
            material.mainTexture = picture;
            material.mainTextureScale = Vector2.one * (float)(1 / sideM); // the skins have metres
            material.renderQueue -= Below;
            return material;
        }
    }
}
