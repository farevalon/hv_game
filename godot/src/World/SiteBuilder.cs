#nullable enable

using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Turns a <see cref="SitePlan"/> into Godot nodes (T-294): textured boxes and cylinders, post insulators, the
    /// route line, v1's signs and props, and static colliders on the solid parts and the ground (for the camera pull-in and the
    /// aim ray; movement uses the plan's footprints). Holds no sizes of its own.
    /// </summary>
    public static class SiteBuilder
    {
        /// <summary>Physics layer of the site's and the stations' solid parts (camera pull-in, aim ray).</summary>
        public const uint SolidLayer = PhysicsLayers.Solid;

        /// <summary>Physics layer of the aimable things (targets, live parts, the SCADA screen): areas, not obstacles.</summary>
        public const uint AimLayer = PhysicsLayers.Aim;

        /// <summary>The node of the yellow line.</summary>
        public const string RouteLine = "Route line";

        /// <summary>Builds the site under a new node "Site"; <paramref name="tank"/> gets the tank's mesh.</summary>
        public static Node3D Build(SitePlan plan, out MeshInstance3D? tank)
        {
            tank = null;
            var root = new Node3D { Name = "Site" };
            var line = new Node3D { Name = RouteLine };
            line.AddToGroup(StaticMeshes.Moving); // it can be hidden: joined on its own
            root.AddChild(line);
            var live = 0; // index in the rules' background list (BackgroundLive keeps the parts' order)
            foreach (var part in plan.Parts)
            {
                var node = Make(part);
                node.Position = new Vector3((float)part.X, (float)part.Y, (float)part.Z);
                node.RotationDegrees = new Vector3(0, (float)part.YawDeg, 0);
                HeatView.Mark(node, HeatTable.Of(plan, part), HeatTable.CoatOf(new Look(part.Surface, part.Colour)));
                (part.Kind == SitePartKind.Route ? line : root).AddChild(node);
                if (part.Kind is SitePartKind.Ground or SitePartKind.Paving or SitePartKind.Route)
                {
                    Shapes.MeshOf(node).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; // flat on the ground
                }
                if (part.Surface == Surface.Path && EquipmentDetails.Shown)
                {
                    foreach (var joint in DrawnParts.Joints(part.W, part.H, part.D))
                    {
                        node.AddChild(Shapes.Detail(joint));
                    }
                }
                if (part.HasCollider)
                {
                    var body = Shapes.Collider("Collider", part.W, part.H, part.D, SolidLayer);
                    body.Hit = part.AimLabel is { } label ? new HvGame.Rules.Hit(null, null, label) : null; // not the ground
                    node.AddChild(body);
                }
                if (part.Kind == SitePartKind.Live)
                {
                    var area = AimArea.Box(part.W, part.H, part.D);
                    area.Hit = new HvGame.Rules.Hit(null, null, part.Label ?? part.Name) { Live = live++ };
                    node.AddChild(area);
                }
                if (part.Name == SitePlan.TankName)
                {
                    tank = Shapes.MeshOf(node);
                    var own = Materials.Copy((StandardMaterial3D)tank.MaterialOverride); // the overheat glow
                    tank.MaterialOverride = own;
                    tank.TreeExiting += () => Materials.Forget(own);
                }
            }
            var steel = plan.Tank;
            foreach (var d in !EquipmentDetails.Shown ? System.Array.Empty<EquipmentDetails.Box>() : EquipmentDetails.Tank(new Look(steel.Surface, steel.Colour), steel.X, steel.Y, steel.Z, steel.W, steel.H, steel.D, plan.OnTank()))
            {
                var detail = Shapes.Detail(d);
                HeatView.Mark(detail, HeatTable.OnTank(steel, d.Y, d.Look.Surface == Surface.Plain && d.Look != EquipmentDetails.Gap), HeatTable.CoatOf(d.Look));
                root.AddChild(detail);
            }
            var shade = Shapes.Contact(plan.Feet());
            HeatView.Mark(shade, default);
            root.AddChild(shade);
            foreach (var sign in plan.Signs) // no colliders: the aim and the player meet what carries the sign
            {
                var node = Shapes.Sign(sign.Text, sign.W, sign.H, sign.Warning);
                node.Position = new Vector3((float)sign.X, (float)sign.Y, (float)sign.Z);
                node.RotationDegrees = new Vector3(0, (float)sign.YawDeg, 0);
                HeatView.Mark(node, HeatTable.Of(plan, sign));
                if (sign.Mount == SignMount.GateLeaf)
                {
                    node.AddChild(new MeshInstance3D // seen from inside: bare metal, not a blank white board
                    {
                        Name = "Back",
                        Mesh = new BoxMesh { Size = new Vector3((float)sign.W, (float)sign.H, DrawnParts.SignBackM) },
                        MaterialOverride = Materials.For(Surface.Galvanised, SitePlan.White),
                        Position = new Vector3(0, 0, DrawnParts.SignBackZ),
                    });
                }
                root.AddChild(node);
            }
            foreach (var prop in plan.Props)
            {
                var model = Shapes.Model(prop.File, prop.HeightM);
                if (model == null)
                {
                    continue; // no copy of web/assets: v1 shows nothing either
                }
                model.Position = new Vector3((float)prop.X, 0, (float)prop.Z);
                model.RotationDegrees = new Vector3(0, (float)prop.YawDeg, 0);
                HeatView.Mark(model, new HeatMark(HeatKind.Unloaded));
                root.AddChild(model);
            }
            return root;
        }

        private static Node3D Make(SitePart part)
        {
            if (part.Kind == SitePartKind.Route)
            {
                return Shapes.Box(part.Name, part.W, part.H, part.D, Materials.SharedUnshaded(part.Colour));
            }
            Material material = part.Surface == Surface.ChainLink
                ? Materials.ChainLink()
                : part.Kind == SitePartKind.Live ? Materials.Conductor(new Look(part.Surface, part.Colour, 1, Look.Live.Emission), part.Round)
                : Materials.For(part.Surface, part.Colour);
            return part.Shape switch
            {
                SiteShape.Insulator => Shapes.Insulator(part.Name, part.W / 2, part.H, material),
                SiteShape.Cylinder => Shapes.Cylinder(part.Name, part.W, part.H, material),
                _ when part.Round => Shapes.Bar(part.Name, part.W, part.H, part.D, material),
                _ when part.Kind == SitePartKind.Live => Shapes.Live(part.Name, part.W, part.H, part.D, material),
                _ => Shapes.Box(part.Name, part.W, part.H, part.D, material),
            };
        }
    }
}
