#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// C11's fire (stations.js:910 <c>flames</c>, :941 <c>smokePlume</c> and the firelight, :979-996): five flickering
    /// tongues of cones (outer orange, inner yellow, additive) along 0.8 m at the cabinet's base, a rising smoke plume
    /// drifting with the wind towards −z, and a flickering orange light. Visual only: not a target, an obstacle or a
    /// live part. <see cref="Out"/> puts it out (flames and light off, thin grey wisps).
    /// </summary>
    public partial class FireEffect : Node3D
    {
        // stations.js:977-996 positions (station frame) and sizes.
        private const float FlameWidth = 0.8f;
        private static readonly Vector3 FlamesAt = new(0, 0.22f, 0.25f);
        private static readonly Vector3 SmokeAt = new(0, 0.9f, 0.1f);
        private static readonly Vector3 LightAt = new(0, 0.6f, 0.6f);
        private const int Puffs = 12;
        private const float Rise = 2.2f, Drift = 0.9f;

        private readonly List<(Node3D Tongue, float Phase)> _tongues = new();
        private readonly List<(MeshInstance3D Puff, float Offset)> _puffs = new();
        private Node3D _flames = null!;
        private OmniLight3D _light = null!;
        private StandardMaterial3D _smoke = null!;
        private float _time;
        private float _density = 1;

        /// <summary>"Reduce flashing": the flames and their light stand still.</summary>
        public Func<bool> Reduced { get; set; } = () => false;

        /// <summary>The flames; at rest they fill the box of the heat rule.</summary>
        public Node3D Flames => _flames;

        /// <summary>True once the fire is out.</summary>
        public bool IsOut { get; private set; }

        public override void _Ready()
        {
            _flames = new Node3D { Name = "Flames", Position = FlamesAt };
            AddChild(_flames);
            var outer = Additive(0xff6d00, 0.8f);
            var inner = Additive(0xffd54f, 0.9f);
            const int count = 5;
            for (var i = 0; i < count; i++)
            {
                var height = 0.45f + 0.25f * (float)Math.Pow(Math.Sin(i * 2.3), 2);
                var tongue = new Node3D
                {
                    Position = new Vector3(-FlameWidth / 2 + FlameWidth * (i + 0.5f) / count, 0, i % 2 * 0.06f),
                };
                tongue.AddChild(Cone(0.11f, height, outer, height / 2));
                tongue.AddChild(Cone(0.06f, height * 0.6f, inner, height * 0.3f));
                _flames.AddChild(tongue);
                _tongues.Add((tongue, i * 1.7f));
            }
            var plume = new Node3D { Name = "Smoke", Position = SmokeAt };
            AddChild(plume);
            _smoke = Materials.Translucent(0x3d3d3d, 0.5f, depthWrite: false);
            var puffMesh = new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 10, Rings = 8 };
            for (var i = 0; i < Puffs; i++)
            {
                var puff = new MeshInstance3D { Mesh = puffMesh, MaterialOverride = _smoke };
                plume.AddChild(puff);
                _puffs.Add((puff, (float)i / Puffs));
            }
            _light = new OmniLight3D
            {
                Name = "Firelight",
                Position = LightAt,
                LightColor = Materials.Srgb(0xff7a1a),
                LightEnergy = (float)SceneLight.Energy(2.5), // stations.js:992 PointLight(0xff7a1a, 2.5, 4, 2)
                OmniRange = 4,
                OmniAttenuation = 2,
            };
            AddChild(_light);
        }

        public override void _Process(double delta)
        {
            _time += (float)delta;
            var t = _time;
            if (!IsOut)
            {
                var steady = Reduced();
                foreach (var (tongue, phase) in _tongues)
                {
                    if (steady)
                    {
                        (tongue.Scale, tongue.Rotation) = (Vector3.One, Vector3.Zero);
                        continue;
                    }
                    var s = 0.8f + 0.25f * Mathf.Sin(t * 11 + phase) + 0.1f * Mathf.Sin(t * 23 + phase * 2);
                    tongue.Scale = new Vector3(1, s, 1);
                    tongue.Rotation = new Vector3(0, 0, 0.12f * Mathf.Sin(t * 5 + phase));
                }
                _light.LightEnergy = (float)SceneLight.Energy(FireLight.At(t, steady));
            }
            foreach (var (puff, offset) in _puffs)
            {
                var k = (t * 0.35f + offset) % 1f; // 0 at the seat of the fire, 1 at the top of the plume
                puff.Position = new Vector3(0.15f * Mathf.Sin((offset + k) * 6), k * Rise, -k * Drift);
                var scale = 0.6f + 2.2f * k;
                puff.Scale = new Vector3(scale, scale, scale);
                puff.Visible = offset < _density;
            }
        }

        /// <summary>The fire is out: flames and light off, the smoke thins to grey wisps (stations.js:1001-1007).</summary>
        public void Out()
        {
            IsOut = true;
            _flames.Visible = false;
            _light.LightEnergy = 0;
            _density = 0.4f;
            _smoke.AlbedoColor = Materials.Srgb(0x9e9e9e, 0.12f + 0.3f * _density);
        }

        internal static StandardMaterial3D Additive(uint colour, float alpha) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = Materials.Displayed(colour, alpha),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        };

        private static MeshInstance3D Cone(float radius, float height, Material material, float y) => new()
        {
            Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = radius, Height = height, RadialSegments = 8, Rings = 1 },
            MaterialOverride = material,
            Position = new Vector3(0, y, 0),
        };
    }
}
