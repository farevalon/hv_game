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
            if (EquipmentDetails.IsRounded(Materials.SurfaceOf(material), w, h, d))
            {
                return Rounded(name, w, h, d, material); // the same extent, softer edges
            }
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
        public static Node3D Cylinder(string name, double diameter, double h, Material material, int segments = DrawnParts.CylinderSides)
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
                Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = length, RadialSegments = DrawnParts.BarSides, Rings = 1 },
                MaterialOverride = material,
            };
            mesh.Position = new Vector3(0, (float)h / 2, 0);
            mesh.Rotation = alongX ? new Vector3(0, 0, Mathf.Pi / 2) : new Vector3(Mathf.Pi / 2, 0, 0);
            return Wrap(mesh);
        }

        /// <summary>
        /// A post insulator of core radius r and height h, bottom at the origin: scene.js:99 <c>insulator</c>'s sheds
        /// (one every 9 cm, 2.2 × the core radius), turned as glazed porcelain, with a steel foot and an aluminium cap.
        /// </summary>
        public static Node3D Insulator(string name, double r, double h, Material material)
        {
            var root = new Node3D { Name = name };
            root.AddChild(Smooth("Porcelain", SmoothShapes.Turned(SmoothShapes.InsulatorOutline(r, h)), material));
            root.AddChild(Cylinder("Foot", DrawnParts.FootWide * r, DrawnParts.FootM, Materials.For(Look.Steel), DrawnParts.FittingSides));
            var cap = Cylinder("Cap", DrawnParts.CapWide * r, DrawnParts.CapM, Materials.For(Look.Aluminium), DrawnParts.FittingSides);
            cap.Position = new Vector3(0, (float)h - (float)DrawnParts.CapM, 0);
            root.AddChild(cap);
            return root;
        }

        private static Node3D Rounded(string name, double w, double h, double d, Material material)
        {
            var shape = SmoothShapes.RoundedBox(w, h, d, System.Math.Min(EquipmentDetails.EdgeRadiusM, 0.35 * System.Math.Min(w, System.Math.Min(h, d))));
            var mesh = Smooth(name, shape, material);
            mesh.Position = new Vector3(0, (float)h / 2, 0);
            return Wrap(mesh);
        }

        /// <summary>
        /// A part made of several pieces in one mesh "Mesh" (<see cref="MeshOf"/>): plain colours from the box of paints, or, for a
        /// glowing or textured part, one material for all.
        /// </summary>
        public static Node3D Assembly(string name, System.Collections.Generic.IEnumerable<(SmoothShapes Shape, System.Numerics.Vector3 At, System.Numerics.Quaternion Turn, Look Look)> pieces)
        {
            var all = SmoothShapes.Empty();
            Material? material = null;
            foreach (var (shape, at, turn, look) in pieces)
            {
                var painted = Materials.Painted(look);
                material ??= painted?.Material ?? Materials.For(look);
                all.With(shape, at, turn, painted is { } p ? new System.Numerics.Vector2(p.Uv.X, p.Uv.Y) : null);
            }
            return Wrap(Smooth(name, all, material!));
        }

        /// <summary>A thick live part (<see cref="LiveShapes"/>), bottom at the origin.</summary>
        public static Node3D Live(string name, double w, double h, double d, Material material)
        {
            var mesh = Smooth(name, LiveShapes.For(w, h, d), material);
            mesh.Position = new Vector3(0, (float)h / 2, 0);
            return Wrap(mesh);
        }

        /// <summary>A node showing <paramref name="shape"/> about its own origin.</summary>
        private static MeshInstance3D Smooth(string name, SmoothShapes shape, Material material)
        {
            var v = shape.Vertices;
            static Vector3 Of(System.Numerics.Vector3 p) => new(p.X, p.Y, p.Z);
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = v.ConvertAll(p => Of(p.Point)).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = v.ConvertAll(p => Of(p.Normal)).ToArray();
            arrays[(int)Mesh.ArrayType.Tangent] = System.Linq.Enumerable.ToArray(
                System.Linq.Enumerable.SelectMany(v, p => new[] { p.Right.X, p.Right.Y, p.Right.Z, 1f }));
            arrays[(int)Mesh.ArrayType.TexUV] = v.ConvertAll(p => new Vector2(p.Uv.X, p.Uv.Y)).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = shape.Triangles.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material };
        }

        /// <summary>
        /// A static collider box (w, h, d) with its bottom centre at the node origin, on <paramref name="layer"/>.
        /// Colliders only serve the camera pull-in and the aim ray: movement uses the rules' footprints.
        /// </summary>
        public static SolidBody Collider(string name, double w, double h, double d, uint layer)
        {
            var body = new SolidBody { Name = name, CollisionLayer = layer, CollisionMask = 0 };
            var shape = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3((float)w, (float)h, (float)d) },
                Position = new Vector3(0, (float)h / 2, 0),
            };
            body.AddChild(shape);
            return body;
        }

        /// <summary>
        /// A sign w × h with its front on +z, centre at the origin, unlit, as scene.js <c>sign</c> draws it
        /// (<see cref="SignArt"/>): <paramref name="warning"/> (stations.js <c>hvSign</c>) = a white board with the yellow
        /// warning triangle, its lightning flash and black text; else (<c>infoBoard</c>) dark blue with white text.
        /// </summary>
        public static Node3D Sign(string text, double w, double h, bool warning)
        {
            var root = new Node3D { Name = "Sign" };
            root.AddChild(new MeshInstance3D
            {
                Name = "Board",
                Mesh = new BoxMesh { Size = new Vector3((float)w, (float)h, DrawnParts.BoardM) },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = Materials.SharedUnshaded(warning ? SignArt.WarningBoard : SignArt.InfoBoard),
            });
            var z = DrawnParts.SignFrontM; // each layer 1 mm in front of the last
            if (warning)
            {
                foreach (var (name, colour, points) in SignArt.Symbol(w, h))
                {
                    root.AddChild(Flat(name, points, colour, z));
                    z += DrawnParts.SignLayerM;
                }
            }
            var ink = Materials.Displayed(warning ? SignArt.WarningText : SignArt.InfoText);
            var pixel = SignArt.TextHeight(text, w, h, warning) / 52;
            root.AddChild(new Label3D
            {
                Name = "Text",
                Text = text,
                FontSize = 52,
                PixelSize = (float)pixel,
                Modulate = ink,
                OutlineModulate = ink, // v1's bold: a thin outline in the text's colour
                OutlineSize = 4,
                Position = new Vector3(0, (float)SignArt.TextCentreY(w, h, text.Split('\n').Length, warning), DrawnParts.SignFrontM),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                LineSpacing = -7, // v1's 32 canvas pixels from line to line
                AutowrapMode = TextServer.AutowrapMode.Off, // the text's own lines, as v1: no broken words
                Shaded = false,
            });
            return root;
        }

        /// <summary>A flat unlit polygon facing +z at depth <paramref name="z"/>.</summary>
        private static MeshInstance3D Flat(string name, (double X, double Y)[] points, uint colour, float z)
        {
            var outline = System.Array.ConvertAll(points, p => new Vector2((float)p.X, (float)p.Y));
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = System.Array.ConvertAll(outline, p => new Vector3(p.X, p.Y, 0));
            arrays[(int)Mesh.ArrayType.Index] = Geometry2D.TriangulatePolygon(outline);
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return new MeshInstance3D
            {
                Name = name,
                Mesh = mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = Materials.SharedUnshaded(colour, doubleSided: true), // whatever the triangulation's winding
                Position = new Vector3(0, 0, z),
            };
        }

        /// <summary>A display-only part of the equipment (<see cref="EquipmentDetails"/>), without a collider.</summary>
        public static Node3D Detail(EquipmentDetails.Box d)
        {
            var material = Materials.For(d.Look);
            Node3D node;
            if (EquipmentDetails.ShapeOf(d) is { } shape)
            {
                var mesh = Smooth("Detail", shape, material);
                mesh.Position = new Vector3(0, (float)d.H / 2, 0);
                node = Wrap(mesh);
            }
            else
            {
                node = Box("Detail", d.W, d.H, d.D, material);
            }
            node.Position = new Vector3((float)d.X, (float)d.Y, (float)d.Z);
            if (d.Look.Surface is Surface.Plain or Surface.Steel) // on the paint they share the housing's draw call
            {
                MeshOf(node).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; // too small to matter
            }
            return node;
        }

        /// <summary>The soft dark rims on the ground around <paramref name="feet"/> (<see cref="ContactShade"/>), in one mesh.</summary>
        public static MeshInstance3D Contact(System.Collections.Generic.IEnumerable<ContactShade.Foot> feet)
        {
            var mesh = new ArrayMesh();
            var points = ContactShade.Triangles(feet);
            if (points.Count > 0)
            {
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = points.ConvertAll(p => new Vector3((float)p.X, (float)p.Y, (float)p.Z)).ToArray();
                arrays[(int)Mesh.ArrayType.Color] = points.ConvertAll(p => new Color(0, 0, 0, (float)p.Alpha)).ToArray();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            }
            return new MeshInstance3D
            {
                Name = "Contact shade",
                Mesh = mesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    VertexColorUseAsAlbedo = true,
                    RenderPriority = -2, // on the ground, below everything else that is see-through
                },
            };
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
