#nullable enable

using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Godot node helpers shared by the site and station builders: boxes and cylinders whose y is their bottom (as
    /// scene.js's <c>box</c>), static colliders, post insulators, signs and glb models scaled to a height.
    /// </summary>
    public static class Shapes
    {
        /// <summary>
        /// A box mesh of size (w, h, d) in a holder node whose origin is the box's bottom centre (scene.js's
        /// <c>box</c>); the mesh is the holder's child "Mesh" (<see cref="MeshOf"/>).
        /// </summary>
        public static Node3D Box(string name, double w, double h, double d, Material material)
        {
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new BoxMesh { Size = new Vector3((float)w, (float)h, (float)d) },
                MaterialOverride = material,
            };
            mesh.Position = new Vector3(0, (float)h / 2, 0);
            return Wrap(mesh);
        }

        /// <summary>A vertical cylinder of diameter <paramref name="diameter"/> and height h in a bottom-centred holder.</summary>
        public static Node3D Cylinder(string name, double diameter, double h, Material material, int segments = 12)
        {
            var r = (float)diameter / 2;
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new CylinderMesh
                {
                    TopRadius = r,
                    BottomRadius = r,
                    Height = (float)h,
                    RadialSegments = segments,
                    Rings = 1,
                },
                MaterialOverride = material,
            };
            mesh.Position = new Vector3(0, (float)h / 2, 0);
            return Wrap(mesh);
        }

        /// <summary>
        /// A round bar filling the box (w, h, d) along its longest side (masts, droppers, conductors), bottom at the
        /// origin: the box stays the rule box and the collider.
        /// </summary>
        public static Node3D Bar(string name, double w, double h, double d, Material material)
        {
            if (h >= w && h >= d)
            {
                return Cylinder(name, System.Math.Min(w, d), h, material);
            }
            var alongX = w >= d;
            var length = (float)(alongX ? w : d);
            var r = (float)System.Math.Min(h, alongX ? d : w) / 2;
            var mesh = new MeshInstance3D
            {
                Name = name,
                Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = length, RadialSegments = 10, Rings = 1 },
                MaterialOverride = material,
            };
            mesh.Position = new Vector3(0, (float)h / 2, 0);
            mesh.Rotation = alongX ? new Vector3(0, 0, Mathf.Pi / 2) : new Vector3(Mathf.Pi / 2, 0, 0);
            return Wrap(mesh);
        }

        /// <summary>
        /// A post insulator of core radius r and height h, bottom at the origin: scene.js:99 <c>insulator</c>'s sheds
        /// (one every 9 cm, 2.2 × the core radius) as flat discs on the core.
        /// </summary>
        public static Node3D Insulator(string name, double r, double h, Material material)
        {
            var root = new Node3D { Name = name };
            root.AddChild(Cylinder("Core", 2 * r, h, material, 10));
            var sheds = System.Math.Max(2, (int)System.Math.Round((h - 0.08) / 0.09));
            var pitch = (h - 0.08) / sheds;
            var shed = System.Math.Max(r * 2.2, r + 0.04);
            for (var i = 0; i < sheds; i++)
            {
                var holder = Cylinder("Shed", 2 * shed, pitch * 0.25, material, 14);
                holder.Position = new Vector3(0, (float)(0.04 + i * pitch + pitch * 0.4), 0);
                root.AddChild(holder);
            }
            return root;
        }

        /// <summary>
        /// A static collider box (w, h, d) with its bottom centre at the node origin, on <paramref name="layer"/>.
        /// Colliders only serve the camera pull-in and the aim ray: movement uses the rules' footprints.
        /// </summary>
        public static StaticBody3D Collider(string name, double w, double h, double d, uint layer)
        {
            var body = new StaticBody3D { Name = name, CollisionLayer = layer, CollisionMask = 0 };
            var shape = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3((float)w, (float)h, (float)d) },
                Position = new Vector3(0, (float)h / 2, 0),
            };
            body.AddChild(shape);
            return body;
        }

        /// <summary>
        /// A sign: a coloured board w × h with text on its front (+z), centre at the origin (stations.js
        /// <c>hvSign</c>: yellow warning sign; <c>infoBoard</c>: white board), unlit like scene.js <c>sign</c>.
        /// </summary>
        public static Node3D Sign(string text, double w, double h, bool warning)
        {
            var root = new Node3D { Name = "Sign" };
            var board = new MeshInstance3D
            {
                Name = "Board",
                Mesh = new BoxMesh { Size = new Vector3((float)w, (float)h, 0.01f) },
                MaterialOverride = Materials.Unshaded(warning ? 0xf2c200u : 0xf4f4f0u),
            };
            root.AddChild(board);
            var label = new Label3D
            {
                Name = "Text",
                Text = text,
                FontSize = 48,
                PixelSize = (float)(h / 240),
                Modulate = Materials.Displayed(warning ? 0x111111u : 0x1d3557u),
                OutlineSize = 0,
                Position = new Vector3(0, 0, 0.006f),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Width = (float)(w / (h / 240)) * 0.9f,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Shaded = false,
            };
            root.AddChild(label);
            return root;
        }

        /// <summary>
        /// A glb model of v1 (relative to <see cref="Materials.AssetsRoot"/>), scaled uniformly so that its height is
        /// <paramref name="heightM"/> and standing on the origin; null if the copy of web/assets is missing.
        /// </summary>
        public static Node3D? Model(string file, double heightM)
        {
            if (!Materials.AssetExists(file))
            {
                return null;
            }
            var scene = GD.Load<PackedScene>(Materials.AssetsRoot + file);
            if (scene?.Instantiate() is not Node3D model)
            {
                return null;
            }
            var holder = new Node3D { Name = System.IO.Path.GetFileNameWithoutExtension(file) };
            holder.AddChild(model);
            var bounds = Bounds(model, Transform3D.Identity);
            if (bounds.Size.Y > 1e-4f)
            {
                var k = (float)heightM / bounds.Size.Y;
                model.Scale = new Vector3(k, k, k);
                model.Position = new Vector3(-bounds.GetCenter().X * k, -bounds.Position.Y * k, -bounds.GetCenter().Z * k);
            }
            return holder;
        }

        /// <summary>The bounding box of all meshes under <paramref name="node"/>, in the frame of <paramref name="parent"/>.</summary>
        public static Aabb Bounds(Node node, Transform3D parent)
        {
            var transform = node is Node3D n3 ? parent * n3.Transform : parent;
            Aabb? total = null;
            if (node is MeshInstance3D mi && mi.Mesh != null)
            {
                total = transform * mi.Mesh.GetAabb();
            }
            foreach (var child in node.GetChildren())
            {
                var b = Bounds(child, transform);
                if (b.Size == Vector3.Zero && b.Position == Vector3.Zero)
                {
                    continue;
                }
                total = total is { } t ? t.Merge(b) : b;
            }
            return total ?? new Aabb();
        }

        /// <summary>The mesh of a holder made by <see cref="Box"/>, <see cref="Cylinder"/> or <see cref="Bar"/>.</summary>
        public static MeshInstance3D MeshOf(Node3D holder) => holder.GetNode<MeshInstance3D>("Mesh");

        // A mesh is positioned at half its height inside a holder whose origin is the bottom centre.
        private static Node3D Wrap(MeshInstance3D mesh)
        {
            var holder = new Node3D { Name = mesh.Name };
            mesh.Name = "Mesh";
            holder.AddChild(mesh);
            return holder;
        }
    }
}
