#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GdUnit4;
using Godot;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.World;
using Newtonsoft.Json.Linq;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-409, in the Godot runtime: what the builders draw is what <c>tests/parity/scene.json</c> tells the other engines. The
    /// exporter only repeats the builders' rules, so a change in a builder alone shows up here: the bounds of every
    /// part's meshes and the aim areas of a station with ladder, insulators and signs (C02) and of the kiosk (E01).
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class SceneDataRuntimeTests
    {
        private const float Near = 5e-4f;

        [TestCase]
        public void TheMeshesOfTwoStationsAreWhereTheFileSays()
        {
            var file = Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "tests", "parity", "scene.json");
            var scene = JObject.Parse(File.ReadAllText(file));
            var pool = RuntimeWorld.Pool();
            Check(scene, StationPlan.For(pool.Cases.Single(c => c.Id == "C02"), pool.Layout.Slots[0]));
            Check(scene, StationPlan.For(pool.Emergencies.Single(c => c.Id == "E01"), pool.Layout.EmergencySlot));
        }

        private static void Check(JObject scene, StationPlan plan)
        {
            var shapes = (JObject)scene["shapes"]!;
            var station = (JObject)scene["stations"]![plan.Case.Station]!;
            var built = StationBuilder.Build(plan, 0);
            var root = AutoFree(built.Root)!;
            var checkedParts = 0;

            // The builder adds the groups, then each part to its group or to the station, in the order of the file.
            var next = new Dictionary<Node, int> { [root] = built.Groups.Count };
            foreach (var part in station["parts"]!)
            {
                var parent = part["group"] is { } g ? built.Groups[(string)g!] : root;
                var index = next.GetValueOrDefault(parent);
                next[parent] = index + 1;
                var node = parent.GetChild<Node3D>(index);
                var what = $"{plan.Case.Id} {part["id"]}";
                if (part["draw"] is { } draw)
                {
                    Same(what, Bounds(node, Transform3D.Identity), Bounds(draw, shapes, At(part)));
                    checkedParts++;
                }
                if (part["aim"] is { } aim && aim["size"] is { } size)
                {
                    var area = node.GetChildren().OfType<AimArea>().Single();
                    var shape = area.GetChildren().OfType<CollisionShape3D>().Single();
                    Same(what + " aim size", ((BoxShape3D)shape.Shape).Size, Vector(size));
                    Same(what + " aim place", area.Position + shape.Position, Vector(aim["at"]!));
                }
            }
            AssertThat(checkedParts).IsGreater(10);

            // Then the balls for the aim at points, the ladders and the connections.
            var after = next[root];
            foreach (var target in station["targets"]!.Children<JProperty>().Where(t => t.Value["aim_radius_m"] != null))
            {
                var area = root.GetChild<AimArea>(after++);
                var ball = (SphereShape3D)area.GetChildren().OfType<CollisionShape3D>().Single().Shape;
                AssertThat(Math.Abs(ball.Radius - (float)target.Value["aim_radius_m"]!)).OverrideFailureMessage(target.Name).IsLess(Near);
                Same($"{plan.Case.Id} {target.Name}", area.Position, Vector(target.Value["point"]!));
            }
            foreach (var ladder in station["ladders"]!)
            {
                Same($"{plan.Case.Id} ladder", Bounds(root.GetChild(after++), Transform3D.Identity), Bounds(ladder["draw"]!, shapes, At(ladder["stored"]!)));
            }
            foreach (var link in station["connections"]!)
            {
                Same($"{plan.Case.Id} {link["name"]}", Bounds(root.GetChild(after++), Transform3D.Identity), Bounds(link["draw"]!, shapes, Transform3D.Identity));
            }

            var details = AutoFree(new Node3D())!;
            foreach (var detail in StationDetails.For(plan))
            {
                details.AddChild(Shapes.Detail(detail));
            }
            Same($"{plan.Case.Id} details", Bounds(details, Transform3D.Identity), Bounds(station["details"]!, shapes, Transform3D.Identity));
        }

        private static void Same(string what, Aabb built, Aabb file)
        {
            Same(what + " lowest corner", built.Position, file.Position);
            Same(what + " highest corner", built.End, file.End);
        }

        private static void Same(string what, Vector3 built, Vector3 file) =>
            AssertThat(built.DistanceTo(file)).OverrideFailureMessage($"{what}: Godot has {built}, scene.json {file}; change SceneExport.cs with the builder").IsLess(Near);

        // ---- the bounds of what Godot draws ----

        private static Aabb Bounds(Node node, Transform3D parent) => Around(Points(node, parent));

        private static IEnumerable<Vector3> Points(Node node, Transform3D parent)
        {
            var here = node is Node3D n ? parent * n.Transform : parent;
            if (node is MeshInstance3D { Mesh: { } mesh })
            {
                for (var i = 0; i < mesh.GetSurfaceCount(); i++)
                {
                    var arrays = mesh is PrimitiveMesh primitive ? primitive.GetMeshArrays() : mesh.SurfaceGetArrays(i);
                    foreach (var p in arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array())
                    {
                        yield return here * p;
                    }
                }
            }
            foreach (var p in node.GetChildren().SelectMany(c => Points(c, here)))
            {
                yield return p;
            }
        }

        private static Aabb Around(IEnumerable<Vector3> points)
        {
            var all = points.ToList();
            AssertThat(all.Count).OverrideFailureMessage("nothing is drawn").IsGreater(0);
            var box = new Aabb(all[0], Vector3.Zero);
            return all.Aggregate(box, (b, p) => b.Expand(p));
        }

        // ---- the bounds of what the file describes (docs/scene-data.md) ----

        private static Aabb Bounds(JToken draw, JObject shapes, Transform3D at) =>
            Around(draw.SelectMany(d => Corners(shapes[(string)d["shape"]!]!).Select(p => at * (At(d) * p))));

        private static Transform3D At(JToken placed) =>
            new(placed["turn"] is { } q ? new Basis(new Quaternion((float)q[0]!, (float)q[1]!, (float)q[2]!, (float)q[3]!).Normalized()) : Basis.Identity, Vector(placed["at"]!));

        private static Vector3 Vector(JToken p) => new((float)p[0]!, (float)p[1]!, (float)p[2]!);

        private static IEnumerable<Vector3> Corners(JToken shape)
        {
            double Of(string name) => (double)shape[name]!;
            double Size(int axis) => (double)shape["size"]![axis]!;
            var type = (string)shape["type"]!;
            switch (type)
            {
                case "cylinder":
                    var (r, h) = (Of("diameter") / 2, Of("height") / 2);
                    return CornersOf(SmoothShapes.Turned(new[] { (r, -h), (r, h) }, (int)shape["sides"]!));
                case "plane":
                    return new[] { new Vector3((float)-Size(0) / 2, (float)-Size(1) / 2, 0), new Vector3((float)Size(0) / 2, (float)Size(1) / 2, 0) };
                case "puff":
                    var half = (float)Of("size") / 2;
                    return new[] { new Vector3(-half, -half, 0), new Vector3(half, half, 0) };
                case "polygon":
                    return shape["points"]!.Select(p => new Vector3((float)p[0]!, (float)p[1]!, 0));
                default:
                    return CornersOf(type switch
                    {
                        "box" => SmoothShapes.Block(Size(0), Size(1), Size(2)),
                        "louvre" => SmoothShapes.Louvre(Size(0), Size(1), Size(2)),
                        "rounded_box" => SmoothShapes.RoundedBox(Size(0), Size(1), Size(2), Of("radius")),
                        "panel" => SmoothShapes.Panel(Size(0), Size(1), Size(2), Of("bevel")),
                        "round" => SmoothShapes.Round(Of("diameter"), Of("height"), Of("bevel"), (int)shape["sides"]!, (double?)shape["waist"] ?? 1),
                        "turned" => SmoothShapes.Turned(shape["outline"]!.Select(p => ((double)p[0]!, (double)p[1]!)).ToList(), (int)shape["sides"]!),
                        _ => throw new NotSupportedException(type),
                    });
            }
        }

        private static IEnumerable<Vector3> CornersOf(SmoothShapes shape) => shape.Vertices.Select(v => new Vector3(v.Point.X, v.Point.Y, v.Point.Z));
    }
}
