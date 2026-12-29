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
        private Material? _grass, _patches;
        private MeshRenderer _field = null!;
        private float _halfM;
        private bool _painted;

        /// <summary>The plants and the grass have their pictures.</summary>
        public bool Painted => _painted;

        /// <summary>The land of a scene under a new object "Land".</summary>
        public static LandView Build(SceneFile scene, SceneLooks looks, Transform parent)
        {
            var view = SceneView.Holder("Land", parent).gameObject.AddComponent<LandView>();
            view.Make(scene, looks);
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
            if (_grass != null && _patches != null)
            {
                // The mesh has metres. The patches lie on the very same triangles, so nothing flickers.
                _grass.mainTexture = Picture("Grass", LandPictures.GrassSize, LandPictures.GrassSize, grass, TextureWrapMode.Repeat, false);
                _grass.mainTextureScale = Vector2.one * (float)(1 / Land.GrassTileM);
                _grass.color = Bright(_grass.color, 1 / (float)Land.GrassMean);
                _patches.mainTexture = Picture("Patches", LandPictures.PatchSize, LandPictures.PatchSize, patches, TextureWrapMode.Clamp, false);
                _patches.mainTextureScale = Vector2.one / (2 * _halfM);
                _patches.mainTextureOffset = Vector2.one / 2;
                _field.sharedMaterials = new[] { _grass, _patches };
            }
        }

        private void Make(SceneFile scene, SceneLooks looks)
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
            _grass = looks.Land("Grass", false, null, own);
            _patches = looks.Own("Patches", SceneLooks.TranslucentResource);
            SceneSurfaces.Dull(_patches);
            _field = Draw("Grass", land.Grass, _grass);
            var solid = Picture("Colours", ColourSheet.Width, ColourSheet.Height, land.Colours.Paint(), TextureWrapMode.Clamp, null);
            Draw("Building and lines", land.Solid, looks.Land("Building and lines", false, solid, System.Numerics.Vector3.One));
            _cut.Add(Draw("Edges", land.Edges, looks.Land("Edges", true, null, own / (float)Land.GrassMean)));
            for (var i = 0; i < Land.Tones; i++)
            {
                _cut.Add(Draw($"Plants {i + 1}", land.Plants[i], looks.Land($"Plants {i + 1}", true, null, Land.Tone(i))));
            }
            foreach (var renderer in _cut)
            {
                renderer.enabled = false; // until the picture is there
            }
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
            static Vector3 Of(System.Numerics.Vector3 p) => new Vector3(p.X, p.Y, p.Z);
            var mesh = new Mesh { name = name, indexFormat = shape.Points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(shape.Points.Select(Of).ToList());
            mesh.SetNormals(shape.Normals.Select(Of).ToList());
            mesh.SetUVs(0, shape.Uvs.Select(uv => new Vector2(uv.X, uv.Y)).ToList());
            mesh.SetTriangles(shape.Triangles, 0);
            mesh.RecalculateBounds();
            _made.Add(mesh);
            var renderer = SceneView.Renderer(name, transform, mesh);
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }
    }
}
