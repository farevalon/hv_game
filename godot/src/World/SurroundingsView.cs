#nullable enable

using System.Linq;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Draws what lies outside the fence and the overhead lines (T-380): a few meshes with a colour per corner, one draw
    /// call each, no shadows, no colliders and nothing to aim at. The graphics quality leaves out <see cref="Extras"/> on low.
    /// </summary>
    public partial class SurroundingsView : Node3D
    {
        /// <summary>What low quality leaves out: the 110 kV line.</summary>
        public Node3D Extras { get; private set; } = null!;

        /// <summary>Builds the meshes.</summary>
        public static SurroundingsView Build()
        {
            var view = new SurroundingsView { Name = "Surroundings" };
            var material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f, MetallicSpecular = (float)SceneLight.Specular };
            var near = new SceneryMesh();
            PowerLines.Feeder().Draw(near);
            view.AddChild(Draw("Near", near, material));
            var far = new SceneryMesh();
            PowerLines.Background().Draw(far);
            view.Extras = Draw("Extras", far, material);
            view.AddChild(view.Extras);
            return view;
        }

        /// <summary>Shows what <paramref name="level"/> has.</summary>
        public void Show(QualityLevel level) => Extras.Visible = level != QualityLevel.Low;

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
            return new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
        }
    }
}
