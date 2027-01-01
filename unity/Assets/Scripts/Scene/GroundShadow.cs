#nullable enable

using System.Linq;
using HvGame.SceneData;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// The sun's shadows on the ground as one picture, drawn once (T-550, version 3's <c>GroundShadow</c>): everything that casts a shadow is flattened along the
    /// sun's rays into a view from above, and a see-through sheet just above the walkway shows it. In the headset it stands for the sun's live shadows, which draw
    /// everything twice in every picture. It does not follow what moves, and puts no shadow on walls. For the eye only.
    /// </summary>
    public sealed class GroundShadow : MonoBehaviour
    {
        /// <summary>Side of the square around the section's centre, metres, and of the picture, pixels (version 3's).</summary>
        public const int SideM = 26, SizePx = 2048;

        /// <summary>Darkness of a shadow (version 3's): shaded gravel has about 45 % of the brightness in the sun.</summary>
        public const double Darkness = 0.55;

        private const string Resource = "Scene/GroundShadow";
        private const float LiftM = 0.014f; // above the walkway's legs and the route line
        private static readonly int Flat = Shader.PropertyToID("_GroundShadowFlat");

        private Transform _world = null!, _sun = null!;
        private RenderTexture? _picture;
        private Material? _sheet, _black;
        private Mesh? _quad;

        /// <summary>How many draw calls the picture took.</summary>
        public int Drawn { get; private set; }

        /// <summary>The share of the shadows' darkness shown, 0 to 1: less under the clouds of a storm.</summary>
        public double Strength
        {
            set
            {
                if (_sheet != null)
                {
                    _sheet.color = new Color(0, 0, 0, (float)ToneMap.Shadow(Darkness * value));
                }
            }
        }

        /// <summary>The shadows of what is shown below <paramref name="world"/> now, in the light of <paramref name="sun"/>; null without the material.</summary>
        internal static GroundShadow? Of(Transform world, Transform sun, SceneLooks looks, Transform parent)
        {
            var black = Resources.Load<Material>(Resource);
            if (black == null)
            {
                Debug.LogError($"[Scene] material Resources/{Resource} is missing: no shadows on the ground");
                return null;
            }
            var half = SideM / 2f;
            var quad = new Mesh
            {
                name = "Ground shadow",
                vertices = new[] { new Vector3(-half, LiftM, -half), new Vector3(-half, LiftM, half), new Vector3(half, LiftM, half), new Vector3(half, LiftM, -half) },
                normals = Enumerable.Repeat(Vector3.up, 4).ToArray(),
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            quad.RecalculateBounds();
            var renderer = SceneView.Renderer("Ground shadow", parent, quad);
            (renderer.shadowCastingMode, renderer.receiveShadows) = (ShadowCastingMode.Off, false);
            var made = renderer.gameObject.AddComponent<GroundShadow>();
            (made._world, made._sun, made._black, made._quad) = (world, sun, black, quad);
            made._picture = new RenderTexture(SizePx, SizePx, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Ground shadow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4, // it is looked at from the side
                useMipMap = true,
                autoGenerateMips = false,
            };
            made.Draw();
            made._sheet = looks.Shade("Ground shadow", made._picture);
            renderer.sharedMaterial = made._sheet;
            made.Strength = 1;
            return made;
        }

        private void Draw()
        {
            var casting = _world.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && r.shadowCastingMode != ShadowCastingMode.Off && r.gameObject.layer != HeatView.Layer)
                .Select(r => (Mesh: r.GetComponent<MeshFilter>() is { } filter && filter != null ? filter.sharedMesh : null, At: r.localToWorldMatrix))
                .Where(c => c.Mesh != null).ToList();
            Drawn = casting.Sum(c => c.Mesh!.subMeshCount);
            if (!CameraPicture.CanDraw)
            {
                return; // without a graphics device nothing of this exists: no pass, no picture
            }
            var rays = _sun.forward; // down
            var (x, z) = (rays.x / -rays.y, rays.z / -rays.y); // how far the shadow of a point one metre up falls from its foot
            const float half = SideM / 2f;
            var flat = new Matrix4x4(new Vector4(1 / half, 0, 0, 0), new Vector4(x / half, z / half, 0, 0), new Vector4(0, 1 / half, 0, 0), new Vector4(0, 0, 0, 1));
            var clear = RenderTexture.GetTemporary(SizePx, SizePx, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, 4);
            using var commands = new CommandBuffer { name = "Ground shadow" };
            commands.SetRenderTarget(clear);
            commands.ClearRenderTarget(false, true, Color.clear);
            commands.SetGlobalMatrix(Flat, GL.GetGPUProjectionMatrix(flat, true));
            foreach (var (mesh, at) in casting)
            {
                for (var part = 0; part < mesh!.subMeshCount; part++)
                {
                    commands.DrawMesh(mesh, at, _black, part, 0);
                }
            }
            Graphics.ExecuteCommandBuffer(commands);
            Graphics.Blit(clear, _picture);
            RenderTexture.ReleaseTemporary(clear);
            _picture!.GenerateMips();
            Debug.Log($"[Scene] shadows on the ground: {Drawn} draw calls, once");
        }

        /// <summary>The share of the square that lies in shadow, read back from the picture's smallest step: for the scripted runs, as it makes the processor wait.</summary>
        internal float Covered()
        {
            var one = RenderTexture.GetTemporary(1, 1, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(_picture, one);
            var (before, pixel) = (RenderTexture.active, new Texture2D(1, 1, TextureFormat.RGBA32, false, true));
            RenderTexture.active = one;
            pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(one);
            var share = pixel.GetPixel(0, 0).a;
            SiteBuilder.DestroyNow(pixel);
            return share;
        }

        // The system may have taken the picture away while the app was not shown.
        private void OnApplicationPause(bool away)
        {
            if (!away && _picture != null && !_picture.IsCreated())
            {
                Draw();
            }
        }

        private void OnDestroy()
        {
            if (_picture != null)
            {
                _picture.Release();
                SiteBuilder.DestroyNow(_picture);
            }
            if (_quad != null)
            {
                SiteBuilder.DestroyNow(_quad);
            }
        }
    }
}
