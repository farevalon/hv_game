#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Draws the land outside the fence (<see cref="Land"/>, T-417): a few meshes without shadows, colliders or anything to aim at. Its pictures are painted
    /// once, on a thread of their own, as that takes a second or more; until then the plants are not seen and the grass has one colour.
    /// </summary>
    public sealed class LandView : MonoBehaviour
    {
        // The same in every run, so a new route does not paint them again.
        private static Task<(byte[] Plants, byte[] Grass, byte[] Patches)>? _painting;

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<MeshRenderer> _cut = new List<MeshRenderer>();
        private Material? _grass, _patches, _cover;
        private MeshRenderer _field = null!;
        private float _halfM;
        private bool _painted;

        /// <summary>The plants and the grass have their pictures.</summary>
        public bool Painted => _painted;

        /// <summary>The picture of the plants, or null until it is painted.</summary>
        internal Texture2D? Leaves { get; private set; }

        /// <summary>The snow or ash on the grass is drawn (<c>--benchmark --off=ash</c>).</summary>
        internal bool Covered
        {
            set
            {
                if (_cover != null)
                {
                    _field.sharedMaterials = value ? new[] { _grass, _cover } : new[] { _grass };
                }
            }
        }

        /// <summary>The land of a scene under a new object "Land", in the weather <paramref name="air"/> with the snow or ash of <paramref name="ground"/>.</summary>
        internal static LandView Build(SceneFile scene, SceneLooks looks, Transform parent, Atmosphere? air = null, WeatherGround? ground = null, HeatView? heat = null)
        {
            var view = SceneView.Holder("Land", parent).gameObject.AddComponent<LandView>();
            view.Make(scene, looks, air ?? Atmosphere.Normal(scene.Light), ground, heat);
            return view;
        }

        /// <summary>Waits for the pictures and shows them; tests call it, the game waits in <see cref="Update"/>.</summary>
        public void Finish()
        {
            if (_painted)
            {
                return;
            }
            _painted = true;
            enabled = false;
            byte[] plants, grass, patches;
            try
            {
                (plants, grass, patches) = _painting!.GetAwaiter().GetResult();
            }
            catch (Exception error)
            {
                _painting = null; // a new run tries again
                Debug.LogError($"[Scene] the pictures of the land failed: {error.Message}");
                return;
            }
            var leaves = Picture("Plants", PlantPictures.Width, PlantPictures.Height, plants, TextureWrapMode.Clamp, true);
            foreach (var renderer in _cut)
            {
                if (renderer.sharedMaterial != null)
                {
                    renderer.sharedMaterial.mainTexture = leaves;
                    renderer.enabled = true;
                }
            }
            Leaves = leaves;
            if (_grass != null && _patches != null)
            {
                // The mesh has metres. The patches lie on the very same triangles, so nothing flickers.
                _grass.mainTexture = Picture("Grass", LandPictures.GrassSize, LandPictures.GrassSize, grass, TextureWrapMode.Repeat, false);
                _grass.mainTextureScale = Vector2.one * (float)(1 / Land.GrassTileM);
                _grass.color = Bright(_grass.color, 1 / (float)Land.GrassMean);
                _patches.mainTexture = Picture("Patches", LandPictures.PatchSize, LandPictures.PatchSize, patches, TextureWrapMode.Clamp, false);
                _patches.mainTextureScale = Vector2.one / (2 * _halfM);
                _patches.mainTextureOffset = Vector2.one / 2;
                _field.sharedMaterials = _cover != null ? new[] { _grass, _cover } : new[] { _grass, _patches };
            }
        }

        private void Make(SceneFile scene, SceneLooks looks, Atmosphere air, WeatherGround? ground, HeatView? heat)
        {
            var land = new Land(scene);
            var colours = scene.Surroundings.Grass.Colours;
            _halfM = (float)scene.Surroundings.Grass.Fields.Max(f => f.X1);
            if (_painting == null || _painting.IsFaulted)
            {
                double half = _halfM;
                _painting = Task.Run(() => (PlantPictures.Paint(), LandPictures.Grass(), LandPictures.Patches(colours, half)));
            }
            var own = LandMesh.Linear(colours[0]);
            static System.Numerics.Vector3 Of(Point3 p) => new System.Numerics.Vector3((float)p.X, (float)p.Y, (float)p.Z);
            var (meadow, plants) = (Of(GroundLook.Tint(air, GroundKind.Grass)), Of(GroundLook.Tint(air, GroundKind.Plants)));
            // Snow or ash on leaves and blades: their green goes towards its colour.
            var ash = air.Ash > 0;
            var frosted = 0.7f * Of(ash ? GroundLook.AshColour : GroundLook.SnowColour) / own;
            float Covered(GroundKind kind) => (float)(ash ? 0.6 * GroundLook.AshHides * GroundLook.On(air, kind).Ash : GroundLook.On(air, kind).Snow); // little on what stands upright
            plants = System.Numerics.Vector3.Lerp(plants, frosted, Covered(GroundKind.Plants));
            var edges = System.Numerics.Vector3.Lerp(meadow, frosted, Covered(GroundKind.Grass));
            _grass = looks.Land("Grass", false, null, own * meadow);
            _patches = looks.Own("Patches", SceneLooks.TranslucentResource);
            SceneSurfaces.Dull(_patches);
            if (_patches != null)
            {
                _patches.color = SceneSurfaces.Tinted(Color.white, GroundLook.Tint(air, GroundKind.Grass));
            }
            _field = Draw("Grass", land.Grass, _grass);
            _cover = ground?.OnLand(GroundKind.Grass);
            if (_cover != null && _grass != null)
            {
                _field.sharedMaterials = new[] { _grass, _cover };
            }
            var solid = Picture("Colours", ColourSheet.Width, ColourSheet.Height, land.Colours.Paint(), TextureWrapMode.Clamp, null);
            Draw("Building and lines", land.Solid, looks.Land("Building and lines", false, solid, Of(GroundLook.Tint(air, GroundKind.Walls))));
            if (ground?.OnLand(GroundKind.Walls) is { } white)
            {
                Draw(ash ? "Ash on roofs" : "Snow on roofs", land.Solid.Top(0.02f), white);
            }
            _cut.Add(Draw("Edges", land.Edges, looks.Land("Edges", true, null, own * edges / (float)Land.GrassMean)));
            for (var i = 0; i < Land.Tones; i++)
            {
                _cut.Add(Draw($"Plants {i + 1}", land.Plants[i], looks.Land($"Plants {i + 1}", true, null, Land.Tone(i) * plants)));
            }
            foreach (var renderer in _cut)
            {
                renderer.enabled = false; // until the picture is there
            }
            heat?.AddLand(land, _field.GetComponent<MeshFilter>().sharedMesh, _cut.Select(r => r.GetComponent<MeshFilter>().sharedMesh), scene.Light.ToSun);
        }

        private void Update()
        {
            if (_painting == null || _painting.IsCompleted)
            {
                Finish();
            }
        }

        private void OnDestroy()
        {
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }

        private static Color Bright(Color colour, float gain)
        {
            var linear = colour.linear * gain;
            linear.a = 1;
            return linear.gamma;
        }

        // `mips`: true = the bytes hold them, false = Unity makes them, null = none (colours side by side must not mix).
        private Texture2D Picture(string name, int width, int height, byte[] pixels, TextureWrapMode wrap, bool? mips)
        {
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, mips != null) { name = name, wrapMode = wrap, anisoLevel = 4 };
            if (mips == true)
            {
                picture.LoadRawTextureData(pixels);
                picture.Apply(false, true);
            }
            else
            {
                picture.SetPixelData(pixels, 0);
                picture.Apply(mips == false, true);
            }
            _made.Add(picture);
            return picture;
        }

        private MeshRenderer Draw(string name, LandMesh shape, Material? material)
        {
            var mesh = SceneView.ToMesh(name, shape);
            _made.Add(mesh);
            var renderer = SceneView.Renderer(name, transform, mesh);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }
    }
}
