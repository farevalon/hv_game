#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>
    /// The rounded meshes of Worker.glb (<see cref="WorkerShape"/>) and the pictures of <see cref="WorkerPaint"/>, made once for
    /// all workers (T-384) and dropped by <see cref="Run.Shutdown"/>. Without a renderer (headless) meshes cannot be read
    /// back: the model then stays as it is.
    /// </summary>
    public static class WorkerMeshes
    {
        /// <summary>A mesh and the material name of each of its surfaces.</summary>
        public sealed record Rounded(ArrayMesh Mesh, IReadOnlyList<string> Names, IReadOnlyList<WorkerMesh.Refined> Parts);

        private static readonly Dictionary<string, Rounded> Cache = new();
        private static readonly Dictionary<bool, ImageTexture> Faces = new();
        private static ImageTexture? _cloth, _band;
        private static ArrayMesh? _arm, _cuff;
        private static (WorkerHold.ArmPart Hand, WorkerHold.ArmPart Cuff, WorkerHold.ArmPart Sleeve)? _parts;
        private static Func<WorkerHold.ArmPart>? _forearm; // made only for a headset's hands
        private static readonly Dictionary<bool, (ArrayMesh Hand, ArrayMesh Cuff, ArrayMesh Sleeve, ArrayMesh Forearm)> Hands = new();
        private static readonly Dictionary<(uint, WorkerFinish), StandardMaterial3D> ArmMaterials = new();
        private static bool _relief;

        /// <summary>The first-person arm, or null as long as nobody made it (<see cref="MakeArm"/>).</summary>
        public static ArrayMesh? Arm => _arm;

        /// <summary>The rolled cuff of a glove on <see cref="Arm"/>.</summary>
        public static ArrayMesh? Cuff => _cuff;

        /// <summary>
        /// The hand of <see cref="Arm"/> alone with its cuff, a short sleeve and, for where no sleeve is, the bare forearm as far as that goes
        /// (<see cref="WorkerHold.HandOf"/>), or null as long as nobody made the arm.
        /// </summary>
        public static (ArrayMesh Hand, ArrayMesh Cuff, ArrayMesh Sleeve, ArrayMesh Forearm)? Hand(bool left)
        {
            if (_parts is not { } parts || _forearm is not { } forearm)
            {
                return null;
            }
            if (!Hands.TryGetValue(left, out var made))
            {
                Hands[left] = made = (MeshOf(WorkerHold.HandOf(parts.Hand, left)), MeshOf(WorkerHold.HandOf(parts.Cuff, left)), MeshOf(WorkerHold.HandOf(parts.Sleeve, left)),
                    MeshOf(WorkerHold.HandOf(forearm(), left)));
            }
            return made;
        }

        private static ArrayMesh MeshOf(WorkerHold.ArmPart part)
        {
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Arrays(part.Points, part.Normals, part.Right, part.Uv, part.Shade, part.Index));
            return mesh;
        }

        /// <summary>The sleeve of the first-person arm.</summary>
        public static StandardMaterial3D SleeveOf(WorkerLook look) => ArmMaterial(look.SuitColour, WorkerFinish.Cloth);

        /// <summary>The glove, or the bare hand, of the first-person arm.</summary>
        public static StandardMaterial3D GloveOf(WorkerLook look) => ArmMaterial(look.GloveColour, look.Finish(WorkerHands.GloveMaterial, false));

        /// <summary>A material of the first-person arm, made once per colour and finish.</summary>
        private static StandardMaterial3D ArmMaterial(uint colour, WorkerFinish finish)
        {
            if (!ArmMaterials.TryGetValue((colour, finish), out var material))
            {
                ArmMaterials[(colour, finish)] = material = new StandardMaterial3D { AlbedoColor = Materials.Srgb(colour) };
                Finish(material, finish, true, _relief = Materials.HasNormalMaps);
            }
            return material;
        }

        /// <summary>Shows or hides the relief of the first-person arm, as <see cref="WorkerRig.FollowQuality"/>.</summary>
        public static void FollowQuality()
        {
            if (_relief == Materials.HasNormalMaps)
            {
                return;
            }
            _relief = Materials.HasNormalMaps;
            foreach (var material in ArmMaterials.Values)
            {
                material.NormalEnabled = _relief && material.NormalTexture != null;
            }
        }

        /// <summary>The relief of cloth.</summary>
        public static ImageTexture Cloth => _cloth ??= Texture(WorkerPaint.Size, WorkerPaint.Size, Image.Format.Rgb8, WorkerPaint.Cloth(), true);

        /// <summary>The silver of the reflective tape.</summary>
        public static ImageTexture Band => _band ??= Texture(WorkerPaint.BandWidth, 1, Image.Format.Rgba8, WorkerPaint.Band(), false);

        /// <summary>The painted face with the plain back of the head beside it; <paramref name="closed"/> eyes for the casualty.</summary>
        public static ImageTexture Face(bool closed)
        {
            if (!Faces.TryGetValue(closed, out var face))
            {
                Faces[closed] = face = Texture(2 * WorkerPaint.Size, WorkerPaint.Size, Image.Format.Rgba8, WorkerPaint.Head(closed), false);
            }
            return face;
        }

        /// <summary>Lets go of everything.</summary>
        public static void Clear()
        {
            Cache.Clear();
            Faces.Clear();
            ArmMaterials.Clear();
            Hands.Clear();
            (_cloth, _band, _arm, _cuff, _parts, _forearm) = (null, null, null, null, null, null);
            ToolNodes.Clear();
        }

        private static ImageTexture Texture(int width, int height, Image.Format format, byte[] pixels, bool normals)
        {
            var image = Image.CreateFromData(width, height, false, format, pixels);
            image.GenerateMipmaps(normals);
            return ImageTexture.CreateFromImage(image);
        }

        /// <summary>
        /// The rounded mesh of <paramref name="node"/>, or null if it cannot be read back. <paramref name="isHand"/> tells the
        /// hands' joints, <paramref name="unit"/> is metres per unit.
        /// </summary>
        public static Rounded? Of(MeshInstance3D node, bool onHead, Func<int, bool> isHand, float unit)
        {
            if (Cache.TryGetValue(node.Name, out var known))
            {
                return known;
            }
            if (node.Mesh is not ArrayMesh source || node.Skin == null)
            {
                return null;
            }
            var parts = new List<WorkerMesh.Part>();
            var materials = new Dictionary<string, Material>();
            var eight = (Mesh.ArrayFormat)0;
            for (var i = 0; i < source.GetSurfaceCount(); i++)
            {
                var arrays = source.SurfaceGetArrays(i);
                if (arrays.Count == 0)
                {
                    return null;
                }
                var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(Pure).ToArray();
                var part = new WorkerMesh.Part(source.SurfaceGetMaterial(i)?.ResourceName ?? "", points,
                    arrays[(int)Mesh.ArrayType.Normal].AsVector3Array().Select(Pure).ToArray(), arrays[(int)Mesh.ArrayType.Index].AsInt32Array(),
                    arrays[(int)Mesh.ArrayType.Bones].AsInt32Array(), arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array());
                if (points.Length == 0 || part.Normals.Length != points.Length || part.Index.Length == 0
                    || part.PerVertex < 4 || part.Weights.Length != part.Joints.Length)
                {
                    return null;
                }
                parts.Add(part);
                materials[part.Name] = source.SurfaceGetMaterial(i);
                eight |= source.SurfaceGetFormat(i) & Mesh.ArrayFormat.FlagUse8BoneWeights;
            }
            if (parts.Any(p => p.PerVertex != parts[0].PerVertex))
            {
                return null;
            }
            var refined = WorkerKit.Add(node.Name, WorkerShape.Refine(parts, onHead, isHand, unit), unit)
                .Select(p => onHead && p.Name == WorkerShape.Skin ? WorkerShape.Turned(p, unit) : p).ToList();
            var mesh = new ArrayMesh();
            foreach (var part in refined)
            {
                var arrays = Arrays(part.Points, part.Normals, part.Right, part.Uv, part.Shade, part.Index, part.Colours);
                arrays[(int)Mesh.ArrayType.Bones] = part.Joints;
                arrays[(int)Mesh.ArrayType.Weights] = part.Weights;
                var lods = new global::Godot.Collections.Dictionary();
                foreach (var coarse in part.Coarser)
                {
                    lods[coarse.Error] = coarse.Index;
                }
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, lods, eight);
                var from = part.Name == WorkerHands.GloveMaterial ? WorkerShape.Skin : part.Name;
                mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, from == WorkerKit.Name ? new StandardMaterial3D { ResourceName = from, VertexColorIsSrgb = true }
                    : materials.GetValueOrDefault(from));
            }
            return Cache[node.Name] = new Rounded(mesh, refined.Select(p => p.Name).ToList(), refined);
        }

        /// <summary>Makes <see cref="Arm"/> (surface 0 the sleeve, 1 the hand) from the body's rounded parts, if they exist.</summary>
        public static void MakeArm(WorkerHold hold, IReadOnlyList<Stations.RigBone> bind, Transform3D toModel, Func<int, int> boneOf)
        {
            if (_arm != null || Cache.Values.FirstOrDefault(r => r.Names.Contains(WorkerHands.GloveMaterial))?.Parts is not { } parts)
            {
                return;
            }
            var (x, y, z, o) = (toModel.Basis.X, toModel.Basis.Y, toModel.Basis.Z, toModel.Origin);
            var model = new System.Numerics.Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, o.X, o.Y, o.Z, 1);
            var arm = new ArrayMesh();
            var pieces = hold.ViewArm(parts, model, bind, boneOf);
            foreach (var part in pieces)
            {
                arm.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Arrays(part.Points, part.Normals, part.Right, part.Uv, part.Shade, part.Index));
            }
            _arm = arm;
            var roll = WorkerKit.Cuff(pieces, hold.ViewWrist, hold.ViewBack);
            _cuff = MeshOf(roll);
            _parts = (pieces.Single(p => p.Name == WorkerHands.GloveMaterial), roll, hold.ShortSleeve(pieces.Single(p => p.Name == WorkerShape.Skin)));
            _forearm = () => hold.ShortSleeve(hold.ViewArm(parts, model, bind, boneOf, bare: true).Single(p => p.Name == WorkerShape.Skin));
        }

        private static global::Godot.Collections.Array Arrays(System.Numerics.Vector3[] points, System.Numerics.Vector3[] normals, System.Numerics.Vector3[] right,
            System.Numerics.Vector2[] uv, float[] shade, int[] index, uint[]? colours = null)
        {
            var arrays = new global::Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points.Select(ToolNodes.Godot).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.Select(ToolNodes.Godot).ToArray();
            arrays[(int)Mesh.ArrayType.Tangent] = right.SelectMany(r => new[] { r.X, r.Y, r.Z, 1f }).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.Select(u => new Vector2(u.X, u.Y)).ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colours == null ? shade.Select(s => new Color(s, s, s)).ToArray()
                : colours.Zip(shade, (c, s) => Materials.Srgb(c) * new Color(Mathf.Sqrt(s), Mathf.Sqrt(s), Mathf.Sqrt(s))).ToArray(); // sRGB
            arrays[(int)Mesh.ArrayType.Index] = index;
            return arrays;
        }

        private static System.Numerics.Vector3 Pure(Vector3 v) => new(v.X, v.Y, v.Z);

        /// <summary>
        /// Gives <paramref name="m"/> the surface of <paramref name="finish"/>; colours stay. <paramref name="rounded"/> meshes
        /// have the coordinates for the pictures, <paramref name="closedEyes"/> chooses the face.
        /// </summary>
        public static void Finish(StandardMaterial3D m, WorkerFinish finish, bool rounded, bool relief, bool closedEyes = false)
        {
            var cloth = rounded && finish is WorkerFinish.Cloth or WorkerFinish.Leather;
            m.VertexColorUseAsAlbedo = rounded;
            m.Metallic = 0;
            m.EmissionEnabled = true; // black: switching it on for the electrocution would build new programs
            (m.Roughness, m.MetallicSpecular) = finish switch
            {
                WorkerFinish.Plastic => (0.3f, 0.5f),
                WorkerFinish.Rubber => (0.38f, 0.45f),
                WorkerFinish.Reflective => (0.35f, 0.5f),
                WorkerFinish.Leather => (0.6f, 0.35f),
                WorkerFinish.Skin or WorkerFinish.Face => (0.6f, 0.3f),
                WorkerFinish.Hair => (0.7f, 0.3f),
                WorkerFinish.Kit => (0.5f, 0.45f),
                _ => (0.8f, 0.4f), // a soft sheen: the folds of dark cloth stay visible
            };
            // Light goes a little around the edge of skin.
            m.DiffuseMode = finish is WorkerFinish.Skin or WorkerFinish.Face ? BaseMaterial3D.DiffuseModeEnum.LambertWrap : BaseMaterial3D.DiffuseModeEnum.Burley;
            m.NormalTexture = cloth ? Cloth : null;
            m.NormalEnabled = cloth && relief;
            m.NormalScale = finish == WorkerFinish.Leather ? 0.5f : 1;
            var picture = !rounded ? null : finish switch { WorkerFinish.Face => Face(closedEyes), WorkerFinish.Reflective => Band, _ => null };
            m.DetailEnabled = picture != null;
            m.DetailAlbedo = picture;
            m.DetailBlendMode = BaseMaterial3D.BlendModeEnum.Mix;
            m.TextureRepeat = picture == null;
            m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps;
            var scale = (float)(1 / (finish == WorkerFinish.Face ? WorkerPaint.FaceM : WorkerPaint.ClothM * (finish == WorkerFinish.Leather ? 0.5 : 1)));
            (m.Uv1Scale, m.Uv1Offset) = finish switch
            {
                WorkerFinish.Face => (new Vector3(scale / 2, scale, 1), new Vector3(0.25f, 0.5f + (float)WorkerPaint.FaceMiddleM * scale, 0)) /* the left half of Head */,
                WorkerFinish.Reflective => (Vector3.One, Vector3.Zero),
                _ => (new Vector3(scale, scale, 1), Vector3.Zero),
            };
        }
    }
}
