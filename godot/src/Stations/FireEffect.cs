#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// C11's fire (stations.js:910 <c>flames</c>, :941 <c>smokePlume</c> and the firelight, :979-996): five soft
    /// flames (<see cref="FlameLook"/>) along 0.8 m at the cabinet's base, a rising smoke plume
    /// drifting with the wind towards −z, and a flickering orange light. Visual only: not a target, an obstacle or a
    /// live part. <see cref="Out"/> puts it out (flames and light off, thin grey wisps).
    /// </summary>
    public partial class FireEffect : Node3D
    {
        // stations.js:977-996 positions (station frame) and sizes.
        private static readonly Vector3 FlamesAt = new(0, 0.22f, 0.25f);
        private static readonly Vector3 SmokeAt = new(0, 0.9f, 0.1f);
        private static readonly Vector3 LightAt = new(0, 0.6f, 0.6f);
        private const int Puffs = 18;
        private const float PuffM = 0.54f; // v1's balls of 0.36 m; the outer third of a card is nearly clear
        private const float Rise = 2.2f, Drift = 0.9f;

        private readonly List<(MeshInstance3D Tongue, float Height)> _tongues = new();
        private MultiMesh _puffs = null!;
        private ShaderMaterial _flame = null!;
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
            _flame = World.Flames.Material(byPlace: true);
            var card = World.Flames.Card();
            foreach (var (x, z, height) in FlameLook.Cabinet)
            {
                var tongue = new MeshInstance3D
                {
                    Mesh = card,
                    MaterialOverride = _flame,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Position = new Vector3(x, 0, z),
                    Scale = new Vector3(2 * FlameLook.CabinetRadius, height, 2 * FlameLook.CabinetRadius),
                    ExtraCullMargin = FlameLook.CabinetRadius, // the card turns towards the camera
                };
                _flames.AddChild(tongue);
                _tongues.Add((tongue, height));
            }
            _smoke = World.Flames.Smoke(0x3d3d3d, 0.75f);
            _puffs = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = new QuadMesh { Size = new Vector2(PuffM, PuffM) },
                InstanceCount = Puffs,
            };
            AddChild(new MultiMeshInstance3D
            {
                Name = "Smoke",
                Position = SmokeAt,
                Multimesh = _puffs,
                MaterialOverride = _smoke,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-1, -0.6f, -Drift - 1), new Vector3(2, Rise + 1.6f, Drift + 2)),
            });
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
                World.Flames.SetClock(_flame, steady ? 0 : t);
                for (var i = 0; i < _tongues.Count; i++)
                {
                    var (tongue, height) = _tongues[i];
                    tongue.Scale = tongue.Scale with { Y = height * (float)FlameLook.Sway(t, i, steady) };
                }
                _light.LightEnergy = (float)SceneLight.Energy(FireLight.At(t, steady));
            }
            for (var i = 0; i < Puffs; i++)
            {
                var offset = (float)i / Puffs;
                var k = (t * 0.35f + offset) % 1f; // 0 at the seat of the fire, 1 at the top of the plume
                var scale = 0.6f + 2.2f * k;
                _puffs.SetInstanceTransform(i, new Transform3D(Basis.FromScale(new Vector3(scale, scale, scale)),
                    new Vector3(0.15f * Mathf.Sin((offset + k) * 6), k * Rise, -k * Drift)));
                // Each puff comes and goes softly, thinner towards the top.
                var alpha = offset < _density ? Mathf.Min(1, k / 0.12f) * Mathf.Min(1, (1 - k) / 0.6f) : 0;
                _puffs.SetInstanceColor(i, new Color(1, 1, 1, alpha));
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
    }
}
