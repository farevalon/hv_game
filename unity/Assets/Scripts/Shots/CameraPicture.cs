#nullable enable

using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace HvGame.Game
{
    /// <summary>
    /// A picture of what a camera sees, drawn into a texture of its own and saved as a PNG file: it needs a graphics card but no
    /// window (<c>-batchmode</c>). For <see cref="SceneShots"/> and <see cref="DesktopPlaythrough"/>.
    /// </summary>
    internal static class CameraPicture
    {
        /// <summary>A graphics card is there (not with <c>-nographics</c>).</summary>
        public static bool CanDraw => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        /// <summary>An empty picture; <see cref="Free"/> it.</summary>
        public static RenderTexture New(int width, int height) =>
            new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing) };

        /// <summary>Draws what <paramref name="camera"/> sees; false if the renderer cannot.</summary>
        public static bool Draw(Camera camera, RenderTexture target)
        {
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (!RenderPipeline.SupportsRenderRequest(camera, request))
            {
                return false;
            }
            RenderPipeline.SubmitRenderRequest(camera, request);
            return true;
        }

        /// <summary>Saves <paramref name="target"/> as <paramref name="file"/>; returns null, or what went wrong.</summary>
        public static string? Save(RenderTexture target, string file)
        {
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var before = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
                File.WriteAllBytes(file, picture.EncodeToPNG());
                return null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return $"{Path.GetFileName(file)}: {error.Message}";
            }
            finally
            {
                RenderTexture.active = before;
                UnityEngine.Object.Destroy(picture);
            }
        }

        /// <summary>Gives the picture's memory back.</summary>
        public static void Free(RenderTexture target)
        {
            target.Release();
            UnityEngine.Object.Destroy(target);
        }
    }
}
