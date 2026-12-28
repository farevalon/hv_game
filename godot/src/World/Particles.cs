#nullable enable

using Godot;

namespace HvGame.World
{
    /// <summary>
    /// The small particle effects of player.js (<c>Particles</c>): sparks, smoke and the extinguisher's spray, few and
    /// drawn as plain camera-facing quads. World space; they emit nothing until <c>Emitting</c> is set.
    /// </summary>
    public static class Particles
    {
        /// <summary>Bright sparks that fly up to <paramref name="speed"/> m/s and fall.</summary>
        public static CpuParticles3D Sparks(string name, int amount, float speed)
        {
            var p = Make(name, amount, 0.8f, 0.04f, Additive(0xcfe6ff));
            p.Direction = Vector3.Up;
            p.Spread = 90;
            p.InitialVelocityMin = 0.5f * speed;
            p.InitialVelocityMax = 1.3f * speed;
            p.Gravity = new Vector3(0, -6, 0);
            return p;
        }

        /// <summary>Grey smoke that rises slowly.</summary>
        public static CpuParticles3D Smoke(string name)
        {
            var p = Make(name, 16, 2.5f, 0.45f, Materials.Translucent(0x555555, 0.4f, depthWrite: false), Flames.Puff());
            p.Direction = Vector3.Up;
            p.Spread = 15;
            p.InitialVelocityMin = 0.4f;
            p.InitialVelocityMax = 0.7f;
            p.Gravity = new Vector3(0, 0.2f, 0);
            return p;
        }

        /// <summary>The white cloud of a CO2 extinguisher.</summary>
        public static CpuParticles3D Spray(string name)
        {
            var p = Make(name, 90, 0.6f, 0.14f, Materials.Translucent(0xf2f6fa, 0.45f, depthWrite: false));
            p.Spread = 8;
            p.InitialVelocityMin = 4;
            p.InitialVelocityMax = 6;
            p.DampingMin = p.DampingMax = 3;
            p.Gravity = new Vector3(0, -0.6f, 0);
            return p;
        }

        /// <summary>A light that adds to what is behind it, in exactly this colour.</summary>
        public static StandardMaterial3D Additive(uint colour) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = Materials.Displayed(colour),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        private static CpuParticles3D Make(string name, int amount, float seconds, float size, StandardMaterial3D material, Texture2D? shape = null)
        {
            material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            material.AlbedoTexture = shape ?? Dot();
            return new CpuParticles3D
            {
                Name = name,
                Emitting = false,
                Amount = amount,
                Lifetime = seconds,
                LifetimeRandomness = 0.4,
                LocalCoords = false,
                Mesh = new QuadMesh { Size = new Vector2(size, size), Material = material },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
        }

        /// <summary>A soft round dot, so that a quad does not look like a square.</summary>
        private static GradientTexture2D Dot()
        {
            var gradient = new Gradient();
            gradient.SetColor(0, new Color(1, 1, 1, 1));
            gradient.SetColor(1, new Color(1, 1, 1, 0));
            return new GradientTexture2D
            {
                Width = 32,
                Height = 32,
                Gradient = gradient,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(0.5f, 0),
            };
        }
    }
}
