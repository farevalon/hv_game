#nullable enable

using Godot;

namespace HvGame.World
{
    /// <summary>The Godot resources of <see cref="FlameLook"/>. Each caller owns what it gets; nothing is cached.</summary>
    public static class Flames
    {
        private static readonly StringName Clock = "clock";

        /// <summary>The flame's material; <paramref name="byPlace"/> for flames that stay where they are.</summary>
        public static ShaderMaterial Material(bool byPlace)
        {
            var material = new ShaderMaterial { Shader = new Shader { Code = FlameLook.Shader } };
            material.SetShaderParameter("by_place", byPlace ? 1f : 0f);
            material.SetShaderParameter("tip", Materials.Displayed(FlameLook.Tip));
            material.SetShaderParameter("middle", Materials.Displayed(FlameLook.Middle));
            material.SetShaderParameter("base", Materials.Displayed(FlameLook.Base));
            return material;
        }

        /// <summary>Moves the flames to <paramref name="seconds"/>.</summary>
        public static void SetClock(ShaderMaterial material, double seconds) =>
            material.SetShaderParameter(Clock, (float)(seconds % FlameLook.ClockSeconds));

        /// <summary>The unit card the material is made for.</summary>
        public static QuadMesh Card() => new() { Size = Vector2.One, CenterOffset = new Vector3(0, 0.5f, 0) };

        /// <summary>A soft, ragged white puff (<see cref="FlameLook.Puff"/>).</summary>
        public static ImageTexture Puff()
        {
            const int size = 64;
            var data = new byte[size * size * 4];
            for (var i = 0; i < size * size; i++)
            {
                double At(int k) => (k + 0.5) / size * 2 - 1;
                data[4 * i] = data[4 * i + 1] = data[4 * i + 2] = 255;
                data[4 * i + 3] = (byte)(255 * FlameLook.Puff(At(i % size), At(i / size)));
            }
            using var image = Image.CreateFromData(size, size, false, Image.Format.Rgba8, data);
            return ImageTexture.CreateFromImage(image);
        }

        /// <summary>Smoke on cards that face the camera; the instance's colour multiplies it.</summary>
        public static StandardMaterial3D Smoke(uint colour, float alpha)
        {
            var material = Materials.Translucent(colour, alpha, depthWrite: false);
            material.AlbedoTexture = Puff();
            material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
            material.BillboardKeepScale = true;
            material.VertexColorUseAsAlbedo = true;
            return material;
        }
    }
}
