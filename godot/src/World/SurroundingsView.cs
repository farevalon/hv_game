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
        /// <summary>What low quality leaves out: the bushes, the tall grass and the 110 kV line.</summary>
        public Node3D Extras { get; private set; } = null!;

        /// <summary>The building outside the fence.</summary>
        public Surroundings.Box Building { get; private set; }

        /// <summary>Builds the meshes for the land around <paramref name="site"/>.</summary>
        public static SurroundingsView Build(SitePlan site)
        {
            var view = new SurroundingsView { Name = "Surroundings" };
            var material = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.9f, MetallicSpecular = (float)SceneLight.Specular };
            var land = new Surroundings(site.Half, site.Gate.X);
            view.Building = land.Building;
            var grass = new SceneryMesh();
            land.DrawGrass(grass);
            view.AddChild(Draw("Grass", grass, _grass ??= GrassMaterial()));
            var near = new SceneryMesh();
            land.Draw(near);
            var line = new SceneryMesh(); // its wires and insulators, on which no snow lies
            PowerLines.Feeder().Draw(kind => GroundCover.Of(kind) == GroundKind.Line ? line : near);
            foreach (var colours in new[] { near.Colours, line.Colours })
            {
                for (var i = 0; i < colours.Count; i++)
                {
                    colours[i] = Surroundings.ForTheRenderer(colours[i]);
                }
            }
            view.AddChild(Draw("Near", near, material));
            view.AddChild(Draw("Line", line, material));
            var walls = new SceneryMesh();
            land.DrawWalls(walls);
            view.AddChild(Draw("Walls", walls, _walls ??= WallMaterial()));
            var plants = _plants ??= PlantMaterial();
            var trees = new SceneryMesh();
            land.DrawTrees(trees);
            land.DrawEdges(trees);
            view.AddChild(Draw("Trees", trees, plants));
            var far = new SceneryMesh();
            PowerLines.Background().Draw(far);
            view.Extras = Draw("Extras", far, material);
            view.AddChild(view.Extras);
            var bushes = new SceneryMesh();
            land.DrawBushes(bushes);
            view.Extras.AddChild(Draw("Bushes", bushes, plants));
            return view;
        }

        /// <summary>Shows what <paramref name="level"/> has.</summary>
        public void Show(QualityLevel level) => Extras.Visible = level != QualityLevel.Low;

        /// <summary>The meshes a weather changes, with what they show.</summary>
        public System.Collections.Generic.IEnumerable<(MeshInstance3D Mesh, GroundKind Kind)> Grounds()
        {
            yield return (GetNode<MeshInstance3D>("Grass"), GroundKind.Grass);
            yield return (GetNode<MeshInstance3D>("Near"), GroundKind.Land);
            yield return (GetNode<MeshInstance3D>("Line"), GroundKind.Line);
            yield return (GetNode<MeshInstance3D>("Walls"), GroundKind.Walls);
            yield return (GetNode<MeshInstance3D>("Trees"), GroundKind.Plants);
            yield return (Extras.GetNode<MeshInstance3D>("Bushes"), GroundKind.Plants);
        }

        // Painted once: a new route builds the land again, but not its pictures.
        private static StandardMaterial3D? _grass, _plants, _walls;

        /// <summary>Drops the pictures (<see cref="Materials.Clear"/>).</summary>
        public static void Clear() => (_grass, _plants, _walls) = (null, null, null);

        private static StandardMaterial3D GrassMaterial()
        {
            static ImageTexture Picture(int side, byte[] pixels)
            {
                var image = Image.CreateFromData(side, side, false, Image.Format.Rgb8, pixels);
                image.GenerateMipmaps();
                return ImageTexture.CreateFromImage(image);
            }
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                AlbedoTexture = Picture(Surroundings.GrassSize, Surroundings.PaintGrass()),
                // No detail layer: it switches normal mapping on, for which this mesh has no tangents. In the pictures of T-395
                // the grass, unlike gravel and bushes, was dark when seen towards the sun; this is the likely cause. The even diffuse light looks the same from all sides.
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Lambert,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                Roughness = 1,
                MetallicSpecular = 0,
            };
        }

        /// <summary>The slabs' concrete as a light plaster. Its own copy without relief: nobody comes closer than 5 m.</summary>
        private static StandardMaterial3D WallMaterial()
        {
            var m = (StandardMaterial3D)Materials.For(Look.Concrete).Duplicate();
            var c = m.AlbedoColor.SrgbToLinear();
            m.AlbedoColor = new Color(c.R * Surroundings.WallGain, c.G * Surroundings.WallGain, c.B * Surroundings.WallGain).LinearToSrgb();
            (m.NormalEnabled, m.NormalTexture, m.RoughnessTexture, m.Roughness) = (false, null, null, 0.95f);
            return m;
        }

        private static StandardMaterial3D PlantMaterial()
        {
            var image = Image.CreateFromData(PlantPictures.Width, PlantPictures.Height, true, Image.Format.Rgba8, PlantPictures.Paint());
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                AlbedoTexture = ImageTexture.CreateFromImage(image),
                TextureRepeat = false,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = (float)PlantPictures.Threshold,
                Roughness = 1,
                MetallicSpecular = 0,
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
            arrays[(int)Mesh.ArrayType.TexUV] = shape.Uvs.Select(uv => new Vector2(uv.X, uv.Y)).ToArray();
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
