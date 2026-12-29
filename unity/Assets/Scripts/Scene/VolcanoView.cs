#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// Draws the quiet <see cref="Volcano"/> on the horizon (T-452): one picture on a round screen, behind the towers, without light, shadow, collider or aim.
    /// A thread paints it; it then comes out of the haze within a second. The eruption follows with T-457.
    /// </summary>
    public sealed class VolcanoView : MonoBehaviour
    {
        private const int Pieces = 24; // of the round screen
        private const int BehindAll = 400; // of what is see-through: just after the sky
        private const float FadeSeconds = 1;

        private static readonly int GoneId = Shader.PropertyToID("_Gone"), StrengthId = Shader.PropertyToID("_Strength");

        // Runs in the same weather share the picture.
        private static (string Name, Task<(byte[] Picture, byte[]? Heat)> Task)? _painting;

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private Atmosphere _air = null!;
        private SceneAtmosphere _sky = null!;
        private Material? _material;
        private MeshRenderer _cone = null!;
        private float _seen, _light = 1;
        private double _gone;

        /// <summary>The weather it is painted for.</summary>
        internal Atmosphere Air => _air;

        /// <summary>It has its picture.</summary>
        public bool Painted { get; private set; }

        /// <summary>Its screen with its picture and, in an eruption, how hot each place is; null until it is painted.</summary>
        internal (Mesh Screen, Texture Picture, Texture? Heat)? Seen { get; private set; }

        /// <summary>The volcano painted for the weather <paramref name="air"/>, in the light of <paramref name="sky"/>.</summary>
        internal static VolcanoView Build(SceneAtmosphere sky, Atmosphere air, SceneLooks looks, Transform parent)
        {
            var view = SceneView.Holder("Volcano", parent).gameObject.AddComponent<VolcanoView>();
            (view._air, view._gone) = (air, air.VolcanoGone);
            view._sky = sky;
            var mesh = Screen();
            view._made.Add(mesh);
            view._cone = SceneView.Renderer("Cone", view.transform, mesh);
            view._cone.shadowCastingMode = ShadowCastingMode.Off;
            view._cone.receiveShadows = false;
            view._cone.enabled = false;
            view._material = looks.Own("Volcano", SceneLooks.VolcanoResource);
            view._cone.sharedMaterial = view._material;
            if (view._material != null)
            {
                view._material.renderQueue -= BehindAll;
            }
            if (_painting is not { } painting || painting.Name != air.Name || painting.Task.IsFaulted)
            {
                _painting = (air.Name, Task.Run(() => Pictures(air)));
            }
            return view;
        }

        /// <summary>Waits for the picture and shows it at once; the game waits in <see cref="Update"/>.</summary>
        public void Finish()
        {
            Paint();
            _seen = 1;
            Show();
        }

        /// <summary>A storm before it (T-450): the share that its clouds hide, and the light on it as a share of what it is painted with.</summary>
        internal void Weather(double gone, double light) => (_gone, _light) = (gone, (float)light);

        private void Update()
        {
            if (!Painted)
            {
                if (!_painting!.Value.Task.IsCompleted)
                {
                    return;
                }
                Paint();
            }
            _seen = Mathf.MoveTowards(_seen, 1, Time.deltaTime / FadeSeconds);
            Show();
        }

        private void Show()
        {
            if (_material != null)
            {
                _material.SetFloat(GoneId, 1 - _seen * (float)(1 - _gone));
                _material.SetFloat(StrengthId, _sky.Share * _light);
            }
        }

        private void Paint()
        {
            if (Painted)
            {
                return;
            }
            Painted = true;
            (byte[] Picture, byte[]? Heat) pixels;
            try
            {
                pixels = _painting!.Value.Task.GetAwaiter().GetResult();
            }
            catch (Exception error)
            {
                Debug.LogError($"[Scene] the picture of the volcano failed: {error.Message}");
                return;
            }
            var picture = new Texture2D(Volcano.Width, Volcano.Height, TextureFormat.RGBA32, true) { name = "Volcano", wrapMode = TextureWrapMode.Clamp };
            picture.SetPixelData(pixels.Picture, 0);
            picture.Apply(true, true);
            _made.Add(picture);
            Texture2D? heat = null;
            if (pixels.Heat != null)
            {
                heat = new Texture2D(Volcano.Width, Volcano.Height, TextureFormat.R8, true, true) { name = "Lava", wrapMode = TextureWrapMode.Clamp };
                heat.SetPixelData(pixels.Heat, 0);
                heat.Apply(true, true);
                _made.Add(heat);
            }
            Seen = (_cone.GetComponent<MeshFilter>().sharedMesh, picture, heat);
            if (_material != null)
            {
                _material.mainTexture = picture;
                _cone.enabled = true;
            }
        }

        // Without an eruption nothing on it is hot.
        private static (byte[] Picture, byte[]? Heat) Pictures(Atmosphere air)
        {
            var (picture, heat) = Volcano.Paint(air);
            return (TopLast(picture), air.Erupts ? TopLast(heat) : null);
        }

        // Unity's pictures begin with the lowest row.
        private static byte[] TopLast(byte[] picture)
        {
            var row = picture.Length / Volcano.Height;
            var turned = new byte[picture.Length];
            for (var y = 0; y < Volcano.Height; y++)
            {
                Buffer.BlockCopy(picture, y * row, turned, (Volcano.Height - 1 - y) * row, row);
            }
            return turned;
        }

        private static Mesh Screen()
        {
            var (points, uvs, triangles) = (new List<Vector3>(), new List<Vector2>(), new List<int>());
            for (var i = 0; i <= Pieces; i++)
            {
                var right = Volcano.HalfM * (2.0 * i / Pieces - 1);
                foreach (var up in new[] { 0, Volcano.TopM })
                {
                    var (x, y, z) = Volcano.At(right, up);
                    points.Add(SceneView.ToUnity(SceneAxes.Point(new Point3(x, y, z))));
                    uvs.Add(new Vector2((float)i / Pieces, up > 0 ? 1 : 0));
                }
                if (i < Pieces)
                {
                    var k = 2 * i;
                    triangles.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                }
            }
            var mesh = new Mesh { name = "Volcano" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var made in _made)
            {
                SiteBuilder.DestroyNow(made);
            }
        }
    }
}
