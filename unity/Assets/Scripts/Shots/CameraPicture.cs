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

        /// <summary>An empty picture in half floats, in which the renderer works as in the game's window; <see cref="Free"/> it.</summary>
        public static RenderTexture NewLight(int width, int height) =>
            new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = Mathf.Max(1, QualitySettings.antiAliasing) };

        /// <summary>
        /// Draws what <paramref name="camera"/> sees; false if the renderer cannot. The renderer works in the format of the texture it draws into, and 8 bits
        /// would cut all light above 1 before the tone mapping, unlike in the game's window. So it draws into half floats first.
        /// </summary>
        public static bool Draw(Camera camera, RenderTexture target)
        {
            var light = RenderTexture.GetTemporary(target.width, target.height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear, target.antiAliasing);
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = light };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                {
                    return false;
                }
                RenderPipeline.SubmitRenderRequest(camera, request);
                Graphics.Blit(light, target); // the target makes it sRGB
                return true;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(light);
            }
        }

        /// <summary>Saves <paramref name="target"/> as <paramref name="file"/>; returns null, or what went wrong.</summary>
        public static string? Save(RenderTexture target, string file)
        {
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            Copy(target, picture, 0);
            return Save(picture, file);
        }

        /// <summary>Copies <paramref name="target"/> into <paramref name="picture"/>, <paramref name="x"/> pixels from its left edge.</summary>
        public static void Copy(RenderTexture target, Texture2D picture, int x)
        {
            var before = RenderTexture.active;
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), x, 0);
            RenderTexture.active = before;
        }

        /// <summary>Saves and destroys <paramref name="picture"/>; returns null, or what went wrong.</summary>
        public static string? Save(Texture2D picture, string file)
        {
            try
            {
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
                UnityEngine.Object.Destroy(picture);
            }
        }

        /// <summary>Gives the picture's memory back.</summary>
        public static void Free(RenderTexture target)
        {
            if (RenderTexture.active == target)
            {
                RenderTexture.active = null; // the engine complains about it otherwise
            }
            target.Release();
            UnityEngine.Object.Destroy(target);
        }
    }
}
