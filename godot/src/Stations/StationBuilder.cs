#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>
    /// A station built from its <see cref="StationPlan"/>: the root node at the slot, its groups and parts by name, and
    /// what effects change. <see cref="Show"/> shows the effects of a done step on the nodes.
    /// </summary>
    public sealed class BuiltStation
    {
        internal BuiltStation(StationPlan plan, Node3D root)
        {
            Plan = plan;
            Root = root;
        }

        /// <summary>The plan it was built from (its group state follows the effects).</summary>
        public StationPlan Plan { get; }

        /// <summary>The station's root node (slot position, turned by <c>facing_deg</c>).</summary>
        public Node3D Root { get; }

        internal Dictionary<string, Node3D> Groups { get; } = new();

        internal Dictionary<string, Node3D> Parts { get; } = new();

        internal Dictionary<string, Node3D> Ladders { get; } = new();

        internal List<(Connections.Link Link, Node3D Node)> Links { get; } = new();

        internal FireEffect? Fire { get; set; }

        /// <summary>C10's casualty figure, or null.</summary>
        public CasualtyEffect? Casualty { get; internal set; }

        /// <summary>
        /// Shows the effects a done step ran on the plan (stations.js <c>s.effects[target]</c>; the plan's
        /// <see cref="StationPlan.ApplyEffect"/>, called by the run, already moved its footprints).
        /// </summary>
        public void Show(IEnumerable<StationEffect> effects)
        {
            foreach (var effect in effects)
            {
                foreach (var (link, piece) in Links)
                {
                    if ((link.Until ?? link.After) == effect.Target)
                    {
                        piece.Visible = link.After != null; // the drive of a switch follows its blade
                    }
                }
                var node = Groups.TryGetValue(effect.Node, out var g) ? g : Parts.GetValueOrDefault(effect.Node);
                if (node == null)
                {
                    continue;
                }
                if (effect.MoveTo is { } to)
                {
                    node.Position = new Vector3((float)to.X, (float)to.Y, (float)to.Z);
                }
                if (effect.RotateZ is { } rz)
                {
                    node.Rotation = new Vector3(node.Rotation.X, node.Rotation.Y, (float)rz);
                }
                if (effect.RotateX is { } rx)
                {
                    node.Rotation = new Vector3((float)rx, node.Rotation.Y, node.Rotation.Z);
                }
                if (effect.Visible is { } visible)
                {
                    node.Visible = visible;
                }
                if (effect.Look is { } look && node.GetNodeOrNull<MeshInstance3D>("Mesh") is { } mesh)
                {
                    mesh.MaterialOverride = Materials.For(look);
                }
                if (effect.Reshape is { } box)
                {
                    Reshape(node, box);
                }
                if (effect.Aim == false)
                {
                    foreach (var area in node.GetChildren().OfType<AimArea>())
                    {
                        area.CollisionLayer = PhysicsLayers.None;
                    }
                }
                if (effect.Pose is { } pose)
                {
                    Casualty?.Motion.Go(pose);
                }
                if (effect.Special == StationPlan.FireOut)
                {
                    Fire?.Out();
                }
                if (effect.Special == StationPlan.ShowThermogram && node.GetNodeOrNull<MeshInstance3D>("Mesh") is { } plane)
                {
                    plane.MaterialOverride = StationBuilder.ThermogramMaterial();
                    plane.AddChild(HeatView.Shown(plane.Mesh, StationBuilder.ThermogramMaterial(own: true))); // the same reading through the camera
                }
            }
        }

        /// <summary>Moves a part and gives its aim area and collider the new size (its hidden mesh stays as it is).</summary>
        private static void Reshape(Node3D node, PartBox box)
        {
            node.Position = new Vector3((float)box.X, (float)box.Y, (float)box.Z);
            foreach (var body in node.GetChildren().OfType<CollisionObject3D>())
            {
                foreach (var shape in body.GetChildren().OfType<CollisionShape3D>())
                {
                    shape.Shape = new BoxShape3D { Size = new Vector3((float)box.W, (float)box.H, (float)box.D) };
                    shape.Position = new Vector3(0, (float)box.H / 2, 0);
                }
            }
        }

        /// <summary>Shows or hides the kiosk's emergency smoke (main.js <c>EFFECTS.smoke</c>).</summary>
        public void SetEmergencySmoke(bool on)
        {
            if (Plan.EmergencySmoke != null && Groups.TryGetValue(Plan.EmergencySmoke, out var smoke))
            {
                smoke.Visible = on;
            }
        }

        /// <summary>Leans the ladder of a climb step against the structure (stations.js <c>s.climb[name].raise</c>).</summary>
        public void RaiseLadder(string name)
        {
            if (!Ladders.TryGetValue(name, out var holder))
            {
                return;
            }
            var spot = Plan.Ladders.First(l => l.Name == name);
            holder.Position = new Vector3((float)spot.Foot.X, 0, (float)spot.Foot.Z);
            holder.Rotation = Vector3.Zero;
            holder.GetChild<Node3D>(0).Rotation = new Vector3(-(float)Math.Atan2(spot.Run, spot.Height), 0, 0);
        }
    }

    /// <summary>
    /// Turns a <see cref="StationPlan"/> into Godot nodes (T-296), as stations.js <c>buildStation</c>: parts with v1's
    /// materials, colliders on the solid parts (camera pull-in; movement uses the plan's footprints), aim areas on the
    /// step targets, live parts and the SCADA screen carrying the rules' <see cref="Hit"/>, ladders, signs, C11's
    /// flames and smoke, and C10's casualty.
    /// </summary>
    public static class StationBuilder
    {
        /// <summary>Builds the station at route index <paramref name="station"/> (the rules' <c>Hit.Station</c>).</summary>
        public static BuiltStation Build(StationPlan plan, int station)
        {
            var root = new Node3D
            {
                Name = $"Station {station} {plan.Case.Id}",
                Position = new Vector3((float)plan.Slot.X, 0, (float)plan.Slot.Z),
                Rotation = new Vector3(0, (float)plan.Yaw, 0),
            };
            var built = new BuiltStation(plan, root);
            foreach (var g in plan.Groups)
            {
                var group = new Node3D
                {
                    Name = g.Name,
                    Position = new Vector3((float)g.Position.X, (float)g.Position.Y, (float)g.Position.Z),
                    Visible = g.Visible,
                };
                root.AddChild(group);
                built.Groups[g.Name] = group;
            }
            var live = 0;
            foreach (var part in plan.Parts)
            {
                var node = Make(part);
                (part.Group != null ? built.Groups[part.Group] : root).AddChild(node);
                built.Parts.TryAdd(part.Name, node);
                if (part.Name == Run.KioskDisplay.LampPart)
                {
                    node.AddToGroup(StaticMeshes.Moving); // it blinks
                }
                node.Visible = part.Visible;
                HeatView.Mark(node, HeatTable.Of(plan, part), HeatTable.CoatOf(part.Look));
                if (part.IsObstacle)
                {
                    // A hidden solid (C05's full-size panel body) pulls the camera in but lets the aim through.
                    var body = Shapes.Collider("Collider", part.W, part.H, part.D, part.ColliderLayer);
                    body.Hit = part.ColliderLayer == PhysicsLayers.Solid ? new Hit(station, null, part.Name) : null;
                    node.AddChild(body);
                }
                switch (part.Kind)
                {
                    case StationPartKind.Live:
                        var liveArea = AimArea.Box(part.W, part.H, part.D);
                        liveArea.Hit = new Hit(station, part.LiveTarget, part.Label ?? part.Name) { Live = live++ };
                        node.AddChild(liveArea);
                        break;
                    case StationPartKind.Screen:
                        var screen = AimArea.Box(part.W, part.H, DrawnParts.ScreenAimM);
                        screen.Position = new Vector3(0, -(float)part.H / 2, 0);
                        screen.Screen = true;
                        screen.Hit = new Hit(station, null, "SCADA screen", "The SCADA overview of the installation.");
                        node.AddChild(screen);
                        break;
                }
            }
            foreach (var t in plan.Targets)
            {
                var hit = new Hit(station, t.Name, t.Label ?? t.Name.Replace('_', ' '));
                if (t.Point3D)
                {
                    var proxy = AimArea.Sphere(StationPlan.ProxyRadiusM);
                    proxy.Name = "Aim " + t.Name;
                    proxy.Position = new Vector3((float)t.Point.X, (float)t.Point.Y, (float)t.Point.Z);
                    proxy.Hit = hit;
                    root.AddChild(proxy);
                    continue;
                }
                var node = built.Parts[t.Name];
                var part = plan.Parts.First(p => p.Name == t.Name && p.Kind == StationPartKind.Target);
                var area = AimArea.Box(Math.Max(part.W, DrawnParts.AimLeastM), Math.Max(part.H, DrawnParts.AimLeastM), Math.Max(part.D, DrawnParts.AimLeastM));
                if (part.Shape is StationShape.Disc or StationShape.Plane or StationShape.Sign)
                {
                    area.Position = new Vector3(0, -(float)Math.Max(part.H, DrawnParts.AimLeastM) / 2, 0); // centred parts
                }
                area.Hit = hit;
                node.AddChild(area);
            }
            foreach (var ladder in plan.Ladders)
            {
                var holder = Ladder(ladder);
                root.AddChild(holder);
                built.Ladders[ladder.Name] = holder;
            }
            ConnectionView.Add(built);
            if (plan.Fire)
            {
                var fire = new FireEffect { Name = "Fire" };
                root.AddChild(fire);
                built.Fire = fire;
            }
            if (plan.Casualty)
            {
                built.Casualty = new CasualtyEffect { Name = "Casualty" };
                root.AddChild(built.Casualty);
            }
            return built;
        }

        private static Node3D Make(StationPart part)
        {
            var at = new Vector3((float)part.X, (float)part.Y, (float)part.Z);
            Node3D node;
            switch (part.Shape)
            {
                case var _ when PartShapes.For(part) is { } pieces:
                    node = Shapes.Assembly(part.Name, pieces.Select(p => (p.Shape, p.At, p.Turn, p.Look)));
                    break;
                case StationShape.Sphere when part.Look == Look.Smoke: // a soft puff instead of v1's ball
                    node = new Node3D();
                    node.AddChild(new MeshInstance3D
                    {
                        Name = "Mesh",
                        Mesh = new QuadMesh { Size = Vector2.One * (float)(DrawnParts.PuffWide * part.W) },
                        MaterialOverride = Flames.Smoke(part.Look.Colour, (float)DrawnParts.PuffAlpha),
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                        Position = new Vector3(0, (float)part.W / 2, 0),
                    });
                    break;
                case StationShape.Sphere:
                    var r = (float)part.W / 2;
                    var sphere = new MeshInstance3D
                    {
                        Name = "Mesh",
                        Mesh = new SphereMesh { Radius = r, Height = 2 * r, RadialSegments = 10, Rings = 8 },
                        MaterialOverride = Materials.For(part.Look),
                        Position = new Vector3(0, r, 0),
                    };
                    node = new Node3D();
                    node.AddChild(sphere);
                    break;
                case StationShape.Insulator:
                    node = Shapes.Insulator(part.Name, part.W / 2, part.H, Materials.For(part.Look));
                    break;
                case StationShape.Disc:
                    var disc = new MeshInstance3D
                    {
                        Name = "Mesh",
                        Mesh = new CylinderMesh
                        {
                            TopRadius = (float)part.W / 2,
                            BottomRadius = (float)part.W / 2,
                            Height = (float)Math.Max(part.D, DrawnParts.DiscLeastM),
                            RadialSegments = DrawnParts.DiscSides,
                            Rings = 1,
                        },
                        MaterialOverride = Materials.For(part.Look),
                        Rotation = new Vector3(Mathf.Pi / 2, 0, 0), // the disc faces +z
                    };
                    node = new Node3D();
                    node.AddChild(disc);
                    break;
                case StationShape.Plane:
                    var plane = new MeshInstance3D
                    {
                        Name = "Mesh",
                        Mesh = new QuadMesh { Size = new Vector2((float)part.W, (float)part.H) },
                        MaterialOverride = part.Kind == StationPartKind.Screen
                            ? Materials.Unshaded(part.Look.Colour)
                            : Materials.For(part.Look),
                    };
                    node = new Node3D();
                    node.AddChild(plane);
                    break;
                case StationShape.Sign:
                    node = Shapes.Sign(part.Text ?? "", part.W, part.H, part.Warning);
                    break;
                case StationShape.Rod:
                    var to = part.To ?? (part.X, part.Y + 1, part.Z);
                    var from = at;
                    var end = new Vector3((float)to.X, (float)to.Y, (float)to.Z);
                    var length = from.DistanceTo(end);
                    var rod = new MeshInstance3D
                    {
                        Name = "Mesh",
                        Mesh = new CylinderMesh
                        {
                            TopRadius = (float)part.W / 2,
                            BottomRadius = (float)part.W / 2,
                            Height = length,
                            RadialSegments = DrawnParts.RodSides,
                            Rings = 1,
                        },
                        MaterialOverride = Materials.For(part.Look),
                    };
                    node = new Node3D { Name = part.Name };
                    node.AddChild(rod);
                    // Point the rod's y axis from `from` to `to` (stations.js earthLeads: setFromUnitVectors).
                    var dir = (end - from).Normalized();
                    rod.Quaternion = new Quaternion(Vector3.Up, dir);
                    rod.Position = (end - from) / 2;
                    break;
                case StationShape.Box when part.Kind == StationPartKind.Live && part.Visible:
                    node = part.IsWire
                        ? Shapes.Bar(part.Name, part.W, part.H, part.D, Materials.Conductor(part.Look, stranded: true))
                        : Shapes.Live(part.Name, part.W, part.H, part.D, part.Look == Look.Live ? Materials.Conductor(part.Look, stranded: false) : Materials.For(part.Look));
                    break;
                default:
                    node = Shapes.Box(part.Name, part.W, part.H, part.D, Materials.For(part.Look));
                    break;
            }
            node.Name = part.Name.Replace('/', ' ').Replace(':', ' ').Replace('.', ' ');
            node.Position = at;
            if (part.Rotation != (0, 0, 0))
            {
                node.RotationOrder = EulerOrder.Xyz; // three.js' default Euler order
                node.Rotation = new Vector3((float)part.Rotation.X, (float)part.Rotation.Y, (float)part.Rotation.Z);
            }
            return node;
        }

        /// <summary>
        /// stations.js:82 <c>grpLadder</c> in its stored pose (lying beside the station): two yellow rails and grey
        /// rungs every 0.28 m. <see cref="BuiltStation.RaiseLadder"/> leans it against the structure.
        /// </summary>
        private static Node3D Ladder(LadderSpot spot)
        {
            var length = DrawnParts.LadderLength(spot.Height, spot.Run);
            var holder = new Node3D
            {
                Name = "Ladder " + spot.Name,
                Position = new Vector3((float)spot.Stored.X, DrawnParts.LadderStoredY, (float)spot.Stored.Z),
                Rotation = new Vector3(0, Mathf.Pi / 2, 0),
            };
            var frame = new Node3D { Name = "Frame", Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) }; // lying flat
            holder.AddChild(frame);
            foreach (var piece in DrawnParts.Ladder(length))
            {
                var node = Shapes.Box(piece.Name, piece.W, piece.H, piece.D, Materials.For(piece.Look));
                node.Position = new Vector3((float)piece.X, (float)piece.Y, 0);
                HeatView.Mark(node, HeatTable.Material(piece.Look), HeatTable.CoatOf(piece.Look));
                frame.AddChild(node);
            }
            return holder;
        }

        /// <summary>
        /// The C06 thermogram (stations.js:252 <c>drawThermogram</c>, simplified): the rules' heat map
        /// (<see cref="Thermal.TemperatureAt"/>) in the iron palette (<see cref="Thermal.IronColour"/>), unshaded and, as a display,
        /// in exactly these colours (v1: <c>toneMapped: false</c>); <paramref name="own"/>: for the camera's own picture, which has no tone mapping.
        /// </summary>
        internal static StandardMaterial3D ThermogramMaterial(bool own = false)
        {
            const int w = 96, h = 160;
            var image = Image.CreateEmpty(w, h, false, Image.Format.Rgb8);
            var t = Thermal.Thermogram;
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var c = Thermal.TemperatureAt((x + 0.5) / w, (y + 0.5) / h);
                    var rgb = Thermal.IronColour(t.Norm(c));
                    image.SetPixel(x, y, own ? Color.Color8((byte)rgb[0], (byte)rgb[1], (byte)rgb[2]) : Materials.Displayed((uint)(rgb[0] << 16 | rgb[1] << 8 | rgb[2])));
                }
            }
            return new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoTexture = ImageTexture.CreateFromImage(image),
            };
        }
    }
}
