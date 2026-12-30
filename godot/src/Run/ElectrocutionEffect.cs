#nullable enable

using Godot;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The arc of an electrocution in the scene (scene.js <c>Lightning</c>, player.js sparks and smoke): three jagged
    /// bolts from the live part to the player's chest with a flash light, sparks at both ends while it burns, then smoke
    /// over the body. One draw call for the bolts and their branches, drawn over everything: from behind the worker, the body would hide them. All brightness comes from <see cref="ElectrocutionLook"/>.
    /// </summary>
    public partial class ElectrocutionEffect : Node3D
    {
        private static readonly StringName Level = "level";
        private ShaderMaterial _material = null!;
        private MultiMesh _pieces = null!;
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
            Bolts();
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
        /// <paramref name="most"/>: in a headset how bright the light and the bolts may be now (<see cref="Xr.XrArc"/>).
        /// </summary>
        public void Show(double elapsed, bool reduced, Vector3 body, bool held, (double Light, double Bolts)? most = null)
        {
            var level = elapsed >= 0 ? (float)ElectrocutionLook.ArcLevel(elapsed, reduced) : 0;
            var bolts = (float)ElectrocutionLook.BoltLevel(elapsed, reduced);
            if (most is { } m)
            {
                (level, bolts) = (Mathf.Min(level, (float)m.Light), Mathf.Min(bolts, (float)m.Bolts));
            }
            _light.Visible = level > 0;
            _light.LightEnergy = (float)ElectrocutionLook.LightEnergy * level;
            _arc.Visible = bolts > 0;
            if (bolts > 0)
            {
                _material.SetShaderParameter(Level, bolts);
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
            static System.Numerics.Vector3 V(Vector3 v) => new(v.X, v.Y, v.Z);
            static Vector3 G(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
            var pieces = ElectrocutionLook.Arc(V(_from), V(_to), shape);
            for (var i = 0; i < pieces.Count; i++)
            {
                var (a, b, width) = (G(pieces[i].From), G(pieces[i].To), pieces[i].Width);
                var along = b - a;
                var turn = along.LengthSquared() > 1e-8f ? new Basis(new Quaternion(Vector3.Up, along.Normalized())) : Basis.Identity;
                // A little longer than the piece, so that no gap opens at a bend.
                var length = along.Length() + 0.1f * width;
                _pieces.SetInstanceTransform(i, new Transform3D(turn * Basis.FromScale(new Vector3(width, length, width)), a));
            }
        }

        private void Bolts()
        {
            _material = new ShaderMaterial { Shader = new Shader { Code = ElectrocutionLook.Shader } };
            // Blended, not added: adding light shows nothing before a bright housing.
            _material.SetShaderParameter("edge", Materials.Displayed(0x5b3cff));
            _pieces = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = Flames.Card(),
                InstanceCount = ElectrocutionLook.Pieces,
            };
            _arc.AddChild(new MultiMeshInstance3D
            {
                Name = "Bolts",
                Multimesh = _pieces,
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(-100, -10, -100), new Vector3(200, 40, 200)), // anywhere at the site
            });
        }
    }
}
