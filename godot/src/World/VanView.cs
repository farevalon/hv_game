#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;

namespace HvGame.World
{
    /// <summary>
    /// The closed van beside the gate (<see cref="Van"/>, T-449): one mesh for each finish, a solid box of the rules' size that is the aim
    /// target "shelter", and the soft shade below it. Its lamps are on while it waits in the storm; light behind the windows shows
    /// that someone is in it. Both change slowly and lie far below a flash.
    /// </summary>
    public partial class VanView : Node3D
    {
        /// <summary>From dark to lit, seconds.</summary>
        public const double SwitchS = 1.2;

        private readonly List<(StandardMaterial3D Material, float Energy)> _lamps = new();
        private StandardMaterial3D _glass = null!;
        private double _on, _inside;

        /// <summary>For Godot only.</summary>
        public VanView() { }

        /// <summary>The lamps are to be on.</summary>
        public bool Lamps { get; set; }

        /// <summary>Someone sits in it: light behind the windows.</summary>
        public bool Lived { get; set; }

        /// <summary>What the aim finds.</summary>
        public SolidBody Body { get; private set; } = null!;

        /// <summary>The van of <paramref name="shelter"/>.</summary>
        public static VanView Build(Shelter shelter)
        {
            var van = Van.Of(shelter);
            var view = new VanView { Name = "Van" };
            var turned = new Node3D
            {
                Name = "Shape",
                Position = new Vector3((float)van.Foot.X, (float)van.Foot.Y, (float)van.Foot.Z),
                RotationDegrees = new Vector3(0, (float)van.YawDeg, 0),
            };
            view.AddChild(turned);
            foreach (var (finish, shape) in van.Meshes)
            {
                var material = MaterialOf(finish);
                if (finish == VanFinish.Glass)
                {
                    view._glass = material;
                }
                else if (finish is VanFinish.HeadLamp or VanFinish.TailLamp)
                {
                    view._lamps.Add((material, finish == VanFinish.HeadLamp ? 1.6f : 0.9f));
                }
                turned.AddChild(Draw(finish.ToString(), shape, material));
            }
            view.Body = Shapes.Collider("Collider", 2 * van.HalfX, shelter.Box.Max.Y - shelter.Box.Min.Y, 2 * van.HalfZ, PhysicsLayers.Solid);
            view.Body.Position = turned.Position;
            view.Body.Hit = new Hit(null, Game.ShelterTarget, shelter.Label, shelter.Info);
            view.AddChild(view.Body);
            var shade = Shapes.Contact(new[] { new ContactShade.Foot(van.Foot.X, van.Foot.Z, van.HalfX - 0.08, van.HalfZ - 0.12, 0) });
            HeatView.Mark(shade, default); // no part of the camera's heat picture
            view.AddChild(shade);
            view.Step(0);
            return view;
        }

        /// <inheritdoc/>
        public override void _Process(double delta) => Step(delta);

        private void Step(double delta)
        {
            _on = Mathf.MoveToward(_on, Lamps ? 1 : 0, delta / SwitchS);
            _inside = Mathf.MoveToward(_inside, Lived ? 1 : 0, delta / SwitchS);
            foreach (var (material, energy) in _lamps)
            {
                material.EmissionEnergyMultiplier = energy * (float)_on;
            }
            _glass.EmissionEnergyMultiplier = 0.5f * (float)_inside;
        }

        private static StandardMaterial3D MaterialOf(VanFinish finish)
        {
            StandardMaterial3D Lit(uint colour, uint light, float roughness) => new() // always with its glow: no other shader when it goes on
            {
                AlbedoColor = Materials.Srgb(colour), Roughness = roughness, MetallicSpecular = 0.6f, EmissionEnabled = true, Emission = Materials.Srgb(light),
                EmissionEnergyMultiplier = 0,
            };
            return finish switch
            {
                VanFinish.Paint => new() { VertexColorUseAsAlbedo = true, Roughness = 0.28f, MetallicSpecular = 0.5f },
                VanFinish.Glass => Lit(0x1a2329, 0xffd9a0, 0.06f),
                VanFinish.HeadLamp => Lit(0xc9d2d8, 0xfff3dc, 0.12f),
                VanFinish.TailLamp => Lit(0x8e1414, 0xff2a1c, 0.2f),
                _ => new() { VertexColorUseAsAlbedo = true, Roughness = 0.7f, MetallicSpecular = 0.35f },
            };
        }

        private static MeshInstance3D Draw(string name, SceneryMesh shape, Material material)
        {
            static Vector3 Of(System.Numerics.Vector3 p) => new(p.X, p.Y, p.Z);
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = shape.Vertices.Select(Of).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = shape.Normals.Select(Of).ToArray();
            arrays[(int)Mesh.ArrayType.Color] = shape.Colours.Select(c => new Color(c.X, c.Y, c.Z)).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = shape.Triangles.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material };
        }
    }
}
