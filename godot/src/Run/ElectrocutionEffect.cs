#nullable enable

using Godot;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The arc of an electrocution in the scene (scene.js <c>Lightning</c>, player.js sparks and smoke): three jagged
    /// bolts from the live part to the player's chest with a flash light, sparks at both ends while it burns, then smoke
    /// over the body. Two draw calls for the bolts, drawn over everything: from behind the worker, the body would hide them. All brightness comes from <see cref="ElectrocutionLook"/>.
    /// </summary>
    public partial class ElectrocutionEffect : Node3D
    {
        private StandardMaterial3D _coreMaterial = null!, _glowMaterial = null!;
        private MultiMesh _core = null!, _glow = null!;
        private Node3D _arc = null!;
        private OmniLight3D _light = null!;
        private CpuParticles3D _sparks = null!, _partSparks = null!, _smoke = null!;
        private Vector3 _from, _to;
        private int _shape = -1;

        /// <summary>The arc's light.</summary>
        public OmniLight3D Light => _light;

        /// <summary>The bolts, visible while they burn.</summary>
        public Node3D Arc => _arc;

        public override void _Ready()
        {
            _arc = new Node3D { Name = "Arc", Visible = false };
            AddChild(_arc);
            (_glow, _glowMaterial) = Bolts("Edge", 0x5b3cff, 0);
            (_core, _coreMaterial) = Bolts("Core", 0xffffff, 1); // over the edge
            _light = new OmniLight3D
            {
                Name = "Flash light",
                LightColor = Materials.Srgb(0xb3d9ff),
                LightEnergy = 0,
                OmniRange = (float)ElectrocutionLook.LightRangeM,
                OmniAttenuation = 1,
                Visible = false,
            };
            AddChild(_light);
            _sparks = Particles.Sparks("Sparks", 60, 3);
            _partSparks = Particles.Sparks("Sparks at the part", 36, 2.5f);
            _smoke = Particles.Smoke("Body smoke");
            AddChild(_sparks);
            AddChild(_partSparks);
            AddChild(_smoke);
        }

        /// <summary>An arc strikes from <paramref name="from"/> (the live part) to <paramref name="to"/> (the chest).</summary>
        public void Strike(Vector3 from, Vector3 to)
        {
            (_from, _to, _shape) = (from, to, -1);
            _partSparks.Position = from;
            _sparks.Position = to;
            _light.Position = from.Lerp(to, 0.5f) + new Vector3(0, 0.6f, 0);
        }

        /// <summary>
        /// Shows the sequence <paramref name="elapsed"/> seconds after its start (below 0 = none). <paramref name="body"/>
        /// is where the worker lies; <paramref name="held"/> while a dialog holds the run.
        /// </summary>
        public void Show(double elapsed, bool reduced, Vector3 body, bool held)
        {
            var level = elapsed >= 0 ? (float)ElectrocutionLook.ArcLevel(elapsed, reduced) : 0;
            var bolts = (float)ElectrocutionLook.BoltLevel(elapsed, reduced);
            _light.Visible = level > 0;
            _light.LightEnergy = (float)ElectrocutionLook.LightEnergy * level;
            _arc.Visible = bolts > 0;
            if (bolts > 0)
            {
                _coreMaterial.AlbedoColor = _coreMaterial.AlbedoColor with { A = bolts };
                _glowMaterial.AlbedoColor = _glowMaterial.AlbedoColor with { A = 0.75f * bolts };
                var shape = Ui.FlashSchedule.BoltShape(elapsed, reduced);
                if (shape != _shape)
                {
                    _shape = shape;
                    Draw(shape);
                }
            }
            _sparks.Emitting = _partSparks.Emitting = elapsed is >= 0 and < ElectrocutionLook.ArcSeconds;
            _smoke.Emitting = elapsed > 1;
            if (elapsed > 1)
            {
                _smoke.Position = body + new Vector3(0, 0.3f, 0);
            }
            _sparks.SpeedScale = _partSparks.SpeedScale = _smoke.SpeedScale = held ? 0 : 1;
        }

        private void Draw(int shape)
        {
            System.Numerics.Vector3 V(Vector3 v) => new(v.X, v.Y, v.Z);
            for (var bolt = 0; bolt < ElectrocutionLook.Bolts; bolt++)
            {
                var points = ElectrocutionLook.Bolt(V(_from), V(_to), bolt, shape);
                var (core, glow) = ElectrocutionLook.Radius(bolt);
                for (var i = 0; i < ElectrocutionLook.Segments; i++)
                {
                    var a = new Vector3(points[i].X, points[i].Y, points[i].Z);
                    var b = new Vector3(points[i + 1].X, points[i + 1].Y, points[i + 1].Z);
                    var along = b - a;
                    var turn = along.LengthSquared() > 1e-8f ? new Basis(new Quaternion(Vector3.Up, along.Normalized())) : Basis.Identity;
                    var at = bolt * ElectrocutionLook.Segments + i;
                    _core.SetInstanceTransform(at, new Transform3D(turn * Basis.FromScale(new Vector3(core, along.Length(), core)), (a + b) / 2));
                    _glow.SetInstanceTransform(at, new Transform3D(turn * Basis.FromScale(new Vector3(glow, along.Length(), glow)), (a + b) / 2));
                }
            }
        }

        private (MultiMesh, StandardMaterial3D) Bolts(string name, uint colour, int priority)
        {
            var material = Particles.Additive(colour);
            material.BlendMode = BaseMaterial3D.BlendModeEnum.Mix; // adding light shows nothing before a bright housing
            material.NoDepthTest = true;
            material.RenderPriority = priority;
            var multi = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 1, RadialSegments = 6, Rings = 1, CapTop = false, CapBottom = false },
                InstanceCount = ElectrocutionLook.Bolts * ElectrocutionLook.Segments,
            };
            _arc.AddChild(new MultiMeshInstance3D
            {
                Name = name,
                Multimesh = multi,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
            return (multi, material);
        }
    }
}
