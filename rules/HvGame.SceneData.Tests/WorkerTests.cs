#nullable enable

using System.Numerics;
using HvGame.Game;
using HvGame.GodotTests;
using NUnit.Framework;
using Three = HvGame.Player;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-422: the worker's clothes, equipment and tools are version 3's, and so is how they move.</summary>
    public class WorkerTests
    {
        private const double Near = 2e-5; // both calculate with floats, the shapes of the tools with doubles

        private static readonly WorkerGlb Glb = new();
        private static readonly bool[] Hand = Glb.Bones.Select(b => WorkerHands.IsHandBone(b.Name)).ToArray();
        private static readonly List<Three.WorkerMesh.Refined> TheirBody = Theirs("Worker_Body");
        private static readonly List<WorkerMesh.Refined> OurBody = Ours("Worker_Body");

        private static readonly string[] Equipment =
        {
            "helmet", "face_shield", "gloves_class0", "leather_gloves", "arc_suit", "fleece_jacket", "boots", "lv_tester",
        };

        private static List<Three.WorkerMesh.Refined> Theirs(string mesh)
        {
            var parts = Three.WorkerShape.Refine(Glb.Parts(mesh), mesh.Contains("Head"), j => Hand[j], Glb.Unit);
            return Three.WorkerKit.Add(mesh, parts, Glb.Unit);
        }

        private static List<WorkerMesh.Refined> Ours(string mesh)
        {
            var parts = Glb.Parts(mesh).Select(p => new WorkerMesh.Part(p.Name, p.Points, p.Normals, p.Index, p.Joints, p.Weights)).ToList();
            return WorkerKit.Add(mesh, WorkerShape.Refine(parts, mesh.Contains("Head"), j => Hand[j], Glb.Unit), Glb.Unit);
        }

        private static List<RigBone> Ours(IEnumerable<Stations.RigBone> bones) => bones.Select(b => new RigBone(b.Name, b.Parent, b.At, b.Turn)).ToList();

        private static float Farthest(IReadOnlyList<Vector3> a, IReadOnlyList<Vector3> b)
        {
            Assert.That(a, Has.Count.EqualTo(b.Count));
            return a.Zip(b, Vector3.Distance).Append(0).Max();
        }

        [TestCase("Worker_Body")]
        [TestCase("Worker_Head")]
        [TestCase("Worker_Legs")]
        [TestCase("Worker_Feet")]
        public void TheRoundedWorkerWithItsSmallThingsIsVersion3s(string mesh)
        {
            var (ours, theirs) = (Ours(mesh), Theirs(mesh));
            Assert.That(ours.Select(p => p.Name), Is.EqualTo(theirs.Select(p => p.Name)));
            foreach (var (a, b) in ours.Zip(theirs))
            {
                Assert.That(a.Points, Is.EqualTo(b.Points), a.Name);
                Assert.That(a.Normals, Is.EqualTo(b.Normals), a.Name);
                Assert.That(a.Right, Is.EqualTo(b.Right), a.Name);
                Assert.That(a.Uv, Is.EqualTo(b.Uv), a.Name);
                Assert.That(a.Shade, Is.EqualTo(b.Shade), a.Name);
                Assert.That(a.Joints, Is.EqualTo(b.Joints), a.Name);
                Assert.That(a.Weights, Is.EqualTo(b.Weights), a.Name);
                Assert.That(a.Index, Is.EqualTo(b.Index), a.Name);
                Assert.That(a.Colours, Is.EqualTo(b.Colours), a.Name);
            }
        }

        [Test]
        public void EveryToolIsVersion3s()
        {
            Assert.That(HandTools.Known, Is.EquivalentTo(Three.HandTools.Known));
            foreach (var id in HandTools.Known.Append("something else"))
            {
                var (ours, theirs) = (ToolMesh.Of(HandTools.Of(id)), Three.ToolMesh.Of(Three.HandTools.Of(id)));
                Assert.That(Farthest(ours.Points, theirs.Points), Is.LessThan(Near), id);
                Assert.That(Farthest(ours.Normals, theirs.Normals), Is.LessThan(1e-3), id);
                Assert.That(ours.Colours, Is.EqualTo(theirs.Colours), id);
                Assert.That(ours.Triangles, Is.EqualTo(theirs.Triangles), id);
                Assert.That(HandTools.ViewDrop(id, ours), Is.EqualTo(Three.HandTools.ViewDrop(id, theirs)).Within(Near), id);
                Assert.That((HandTools.Carried(id), HandTools.Lean(id), HandTools.ViewPose(id)),
                    Is.EqualTo((Three.HandTools.Carried(id), Three.HandTools.Lean(id), Three.HandTools.ViewPose(id))), id);
                foreach (var colour in ours.Colours.Distinct())
                {
                    Assert.That(HandTools.Gloss(HandTools.Finish(colour)), Is.EqualTo(Three.HandTools.Gloss(Three.HandTools.Finish(colour))), $"{colour:x}");
                }
            }
            var head = Glb.Bones.First(b => b.Name == "Head").At;
            Assert.That(Farthest(ToolMesh.Visor(head).Points, Three.ToolMesh.Visor(head).Points), Is.LessThan(Near));
            Assert.That(ToolMesh.Visor(head).Triangles, Is.EqualTo(Three.ToolMesh.Visor(head).Triangles));
            Assert.That((HandTools.VisorColour, HandTools.VisorOpacity, HandTools.ViewScale, HandTools.ViewRest),
                Is.EqualTo((Three.HandTools.VisorColour, Three.HandTools.VisorOpacity, Three.HandTools.ViewScale, Three.HandTools.ViewRest)));
            foreach (var (time, speed, kick, low) in new[] { (0.0, 0.0, 0.0, 0.0), (1.3, 2.2, 0, 0), (0.4, 0, 0.1, 0), (7.7, 4, 1.8, 0.6) })
            {
                Assert.That(HandTools.ViewSway(time, speed, kick, low, 0.3), Is.EqualTo(Three.HandTools.ViewSway(time, speed, kick, low, 0.3)));
            }
        }

        [Test]
        public void AnExtinguisherSpraysFromTheEndOfItsHose([Values("co2_extinguisher", "water_extinguisher")] string id)
        {
            var nozzle = HandTools.Nozzle(id)!.Value;
            var horn = ToolMesh.Of(HandTools.Of(id)).Points.Where(p => p.Z < -0.08f).ToList(); // before the bottle
            Assert.That(horn.Min(p => p.Y), Is.EqualTo(nozzle.Y).Within(0.015));
            Assert.That(horn.Min(p => Vector3.Distance(p, nozzle)), Is.LessThan(0.02));
            Assert.That(HandTools.Nozzle("lv_tester") ?? HandTools.Nozzle(null), Is.Null);
        }

        /// <summary>The proof of the task's first point: each item that is put on changes what is seen, in the colours and materials of version 3.</summary>
        [Test]
        public void EveryEquipmentIsWornAsInVersion3()
        {
            var materials = new[] { "Worker_Yellow", "Worker_Vest", "LightBrown", "Skin", "Brown", "Black", "Grey", "Eyebrows", WorkerHands.GloveMaterial, WorkerKit.Name };
            for (var worn = 0; worn < 1 << Equipment.Length; worn++)
            {
                bool On(string item) => Array.IndexOf(Equipment, item) is var i && i >= 0 && (worn & 1 << i) != 0;
                var (ours, theirs) = (WorkerLook.Of(On, "lv_tester"), Three.WorkerLook.Of(On, "lv_tester"));
                Assert.That((ours.Visor, ours.Tool, ours.SuitColour, ours.GloveColour, (int)ours.Gloves),
                    Is.EqualTo((theirs.Visor, theirs.Tool, theirs.SuitColour, theirs.GloveColour, (int)theirs.Gloves)));
                foreach (var name in materials)
                {
                    foreach (var head in new[] { false, true })
                    {
                        Assert.That(ours.Paint(name, head), Is.EqualTo(theirs.Paint(name, head)), $"{name} {worn}");
                        Assert.That((int)ours.Finish(name, head), Is.EqualTo((int)theirs.Finish(name, head)), $"{name} {worn}");
                    }
                }
            }
            var bare = WorkerLook.Of(_ => false, null);
            Assert.That(WorkerLook.Of(_ => false, "co2_extinguisher"), Is.EqualTo(bare), "only what is taken along is shown in the hand");
            foreach (var item in Equipment.SkipLast(1))
            {
                Assert.That(WorkerLook.Of(i => i == item, null), Is.Not.EqualTo(bare), $"{item} is seen");
            }
        }

        [Test]
        public void TheClosedHandAndTheArmOfTheFirstPersonViewAreVersion3s([Values] bool raised)
        {
            var idle = Glb.Pose("Idle", 0);
            var (ours, theirs) = (new WorkerHold(Ours(idle), raised), new Three.WorkerHold(idle, raised));
            Assert.That(ours.Turns, Is.EquivalentTo(theirs.Turns));
            Assert.That((ours.Grip, ours.Wrist), Is.EqualTo((theirs.Grip, theirs.Wrist)));
            if (!raised)
            {
                return;
            }
            var (arm, theirArm) = (ours.ViewArm(OurBody, Glb.ToModel, Ours(Glb.Bones), j => j), theirs.ViewArm(TheirBody, Glb.ToModel, Glb.Bones, j => j));
            Assert.That(arm.Select(p => p.Name), Is.EqualTo(new[] { WorkerShape.Skin, WorkerHands.GloveMaterial }), "the sleeve, then the hand");
            arm.Add(WorkerKit.Cuff(arm, ours.ViewWrist, ours.ViewBack));
            theirArm.Add(Three.WorkerKit.Cuff(theirArm, theirs.ViewWrist, theirs.ViewBack));
            // The headset's hands (T-551): the sleeve cut behind the wrist and closed, and each part for a right and a left hand of its own.
            Assert.That(WorkerHold.SleeveM, Is.EqualTo(Three.WorkerHold.SleeveM));
            arm.Add(ours.ShortSleeve(arm[0]));
            theirArm.Add(theirs.ShortSleeve(theirArm[0]));
            Assert.That(WorkerHold.OpenEdges(arm[3].Points, arm[3].Index), Is.EqualTo(Three.WorkerHold.OpenEdges(theirArm[3].Points, theirArm[3].Index)));
            Assert.That(arm[3].Points, Has.Length.Not.EqualTo(arm[0].Points.Length), "it is cut");
            foreach (var left in new[] { false, true })
            {
                arm.AddRange(arm.Take(4).Select(p => WorkerHold.HandOf(p, left)).ToList());
                theirArm.AddRange(theirArm.Take(4).Select(p => Three.WorkerHold.HandOf(p, left)).ToList());
            }
            foreach (var (a, b) in arm.Zip(theirArm))
            {
                Assert.That(a.Points, Is.EqualTo(b.Points), a.Name);
                Assert.That(a.Normals, Is.EqualTo(b.Normals), a.Name);
                Assert.That(a.Uv, Is.EqualTo(b.Uv), a.Name);
                Assert.That((a.Right, a.Shade), Is.EqualTo((b.Right, b.Shade)), a.Name);
                Assert.That(a.Index, Is.EqualTo(b.Index), a.Name);
            }
        }

        /// <summary>The headset's sleeve (T-551) also ends closed behind the wrist of a hand that is bent for its tool, which version 3 does not have.</summary>
        [TestCase("co2_extinguisher")]
        [TestCase("hv_detector")]
        [TestCase("voltage_pen")]
        [TestCase("thermal_camera")]
        public void TheShortSleeveFitsABentWrist(string tool)
        {
            var hold = new WorkerHold(Ours(Glb.Pose("Idle", 0)), true, HandTools.ViewGrip(tool)!);
            var sleeve = hold.ShortSleeve(hold.ViewArm(OurBody, Glb.ToModel, Ours(Glb.Bones), j => j)[0]);
            float Behind(Vector3 p) => Vector3.Dot(p - hold.ViewWrist, hold.ViewBack);
            Assert.That(sleeve.Points.Max(Behind), Is.EqualTo(WorkerHold.SleeveM).Within(1e-4));
            Assert.That(WorkerHold.OpenEdges(sleeve.Points, sleeve.Index).SelectMany(l => l).Max(i => Behind(sleeve.Points[i])), Is.LessThan(0.03), "open only under the cuff");
        }

        /// <summary>The bare forearm in a headset (T-550) goes on from the hand without a gap or a step, is no thicker than the sleeve, and ends closed.</summary>
        [Test]
        public void TheBareForearmGoesOnFromTheHand()
        {
            var hold = new WorkerHold(Ours(Glb.Pose("Idle", 0)), true);
            var bare = hold.ViewArm(OurBody, Glb.ToModel, Ours(Glb.Bones), j => j, bare: true);
            var (arm, hand) = (hold.ShortSleeve(bare[0]), bare[1]);
            float Behind(Vector3 p) => Vector3.Dot(p - hold.ViewWrist, hold.ViewBack);
            float Far(Vector3 p) => (p - hold.ViewWrist - hold.ViewBack * Behind(p)).Length();
            Assert.That(arm.Points.Max(Behind), Is.EqualTo(WorkerHold.SleeveM).Within(1e-4));
            foreach (var i in WorkerHold.OpenEdges(arm.Points, arm.Index).SelectMany(l => l))
            {
                Assert.That(hand.Points.Min(p => Vector3.Distance(p, arm.Points[i])), Is.LessThan(1e-4), "open only where the hand begins");
            }
            Assert.That(arm.Points.Max(Far), Is.LessThan(hold.ShortSleeve(hold.ViewArm(OurBody, Glb.ToModel, Ours(Glb.Bones), j => j)[0]).Points.Max(Far)));
        }

        /// <summary>
        /// The first-person hand holds the tool: around the handle's axis there is hand on every side, with no wide gap, and no finger goes through
        /// the handle. Those of version 3's one hand for every tool do, so this is not compared with it.
        /// </summary>
        [TestCase("co2_extinguisher", 0.012)]
        [TestCase("water_extinguisher", 0.012)]
        [TestCase("hv_detector", 0.0185)]
        [TestCase("earthing_set", 0.0185)]
        [TestCase("fuse_tongs", 0.0185)]
        [TestCase("lv_tester", 0.0225)]
        [TestCase("thermal_camera", 0.02)]
        [TestCase("voltage_pen", 0.0115)]
        [TestCase("insulated_tools", 0.0165)]
        [TestCase("ct_shorting_link", 0.012)]
        [TestCase("grp_ladder", 0.02)]
        public void TheFirstPersonHandClosesAroundTheHandle(string id, double radius)
        {
            var axis = Vector3.Transform(id.EndsWith("extinguisher") ? -Vector3.UnitZ : Vector3.UnitY,
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)HandTools.ViewPose(id).RotX));
            var (gap, near) = Around(axis, HandTools.ViewGrip(id));
            Assert.That(gap, Is.LessThan(90), "the widest gap between thumb, fingers and palm, degrees");
            Assert.That(near, Is.GreaterThan(0.65 * radius), "the fingers press on the handle, they do not go through it");
            Assert.That(Around(axis, null).Near, Is.LessThan(0.2 * radius), "version 3's fingers do");
        }

        // The widest gap in degrees around the axis through the grip, and the least distance of a finger from it, within the width of the hand.
        // The soft palm lies against the handle.
        private static (double Gap, double Near) Around(Vector3 axis, HandGrip? grip)
        {
            var hold = new WorkerHold(Ours(Glb.Pose("Idle", 0)), true, grip);
            var part = OurBody.Single(p => p.Name == WorkerHands.GloveMaterial);
            var points = hold.Skin(part, Glb.ToModel, Ours(Glb.Bones), j => j).Points;
            var (side, n) = (Vector3.UnitX, part.Joints.Length / part.Points.Length); // every tool is turned about x only
            var front = Vector3.Cross(side, axis);
            var close = Enumerable.Range(0, points.Length).Select(v =>
            {
                var bone = CasualtyRig.Plain(Glb.Bones[part.Joints[Enumerable.Range(v * n, n).MaxBy(k => part.Weights[k])]].Name);
                var p = Vector3.Transform(points[v] - hold.Grip, WorkerHold.Tilt);
                return (Bone: bone, Along: Vector3.Dot(p, axis), X: Vector3.Dot(p, side), Y: Vector3.Dot(p, front));
            }).Where(p => p.Bone[^1] == 'R' && MathF.Abs(p.Along) < 0.03f && p.X * p.X + p.Y * p.Y < 0.05f * 0.05f).ToList();
            var angles = close.Select(p => Math.Atan2(p.Y, p.X) * 180 / Math.PI).Order().ToList();
            var gap = angles.Zip(angles.Skip(1), (a, b) => b - a).Append(360 + angles[0] - angles[^1]).Max();
            return (gap, close.Where(p => p.Bone[^2] is '2' or '3' or '4').Min(p => Math.Sqrt(p.X * p.X + p.Y * p.Y)));
        }

        [Test]
        public void TheToolChangesAsInVersion3()
        {
            var (ours, theirs) = (new ToolSwap(), new Three.ToolSwap());
            var random = new Random(5);
            var tools = new[] { null, "a", "b", "c" };
            string? tool = null;
            for (var i = 0; i < 2000; i++)
            {
                tool = random.Next(12) == 0 ? tools[random.Next(tools.Length)] : tool;
                Assert.That(ours.Update(tool, 1 / 60.0), Is.EqualTo(theirs.Update(tool, 1 / 60.0)));
                Assert.That(ours.Low, Is.EqualTo(theirs.Low));
            }
            Assert.That(ToolSwap.DownSeconds + ToolSwap.UpSeconds, Is.EqualTo(0.25).Within(1e-9), "docs/desktop-target.md");
            Assert.That((WorkerPose.ToolSize(0), WorkerPose.ToolSize(0.6)), Is.EqualTo((1.0, 1.0)));
            Assert.That(WorkerPose.ToolSize(1), Is.EqualTo(0.03).Within(1e-9), "nobody sees one tool become another");
        }

        [Test]
        public void TheBodyMovesAsInVersion3()
        {
            var (motion, theirMotion) = (new WorkerMotion(), new Three.WorkerMotion());
            var (moves, theirMoves) = (new WorkerMoves(), new Three.WorkerMoves());
            var random = new Random(3);
            var (right, ahead) = (0.0, 0.0);
            for (var i = 0; i < 3000; i++)
            {
                if (random.Next(40) == 0)
                {
                    (right, ahead) = (random.Next(-1, 2) * 0.03, random.Next(-1, 2) * 0.03);
                }
                if (random.Next(60) == 0)
                {
                    var (move, angle) = (random.Next(6), random.NextDouble() * 3 - 1.5);
                    moves.Play((WorkerMove)move, angle);
                    theirMoves.Play((Three.WorkerMove)move, angle);
                }
                motion.Update(right, ahead, 0.7, 1 / 60.0);
                theirMotion.Update(right, ahead, 0.7, 1 / 60.0);
                moves.Tick(1 / 60.0);
                theirMoves.Tick(1 / 60.0);
                Assert.That((motion.Legs, motion.Backwards, motion.Breath, motion.Lean, motion.Glance),
                    Is.EqualTo((theirMotion.Legs, theirMotion.Backwards, theirMotion.Breath, theirMotion.Lean, theirMotion.Glance)));
                Assert.That((moves.Clip, moves.Progress, moves.Weight, moves.TorsoYaw, moves.HeadYaw, moves.HeadPitch, moves.Back),
                    Is.EqualTo((theirMoves.Clip, theirMoves.Progress, theirMoves.Weight, theirMoves.TorsoYaw, theirMoves.HeadYaw, theirMoves.HeadPitch, theirMoves.Back)));
            }
        }

        [Test]
        public void ThePicturesOnTheWorkerAreVersion3s()
        {
            Assert.That(WorkerPaint.Cloth(), Is.EqualTo(Three.WorkerPaint.Cloth()));
            Assert.That(WorkerPaint.Band(), Is.EqualTo(Three.WorkerPaint.Band()));
            Assert.That(WorkerPaint.Face(false), Is.EqualTo(Three.WorkerPaint.Face(false)));
            Assert.That((WorkerPaint.ClothM, WorkerPaint.FaceM, WorkerPaint.FaceMiddleM), Is.EqualTo((Three.WorkerPaint.ClothM, Three.WorkerPaint.FaceM, Three.WorkerPaint.FaceMiddleM)));
            // Over a colour: that colour where the picture is clear, the picture where it covers, linear light between.
            var over = WorkerPaint.Over(new byte[] { 9, 9, 9, 0, 255, 255, 255, 255, 255, 255, 255, 128 }, 0xd7003a);
            Assert.That(over[..4], Is.EqualTo(new byte[] { 0xd7, 0, 0x3a, 255 }));
            Assert.That(over[4..8], Is.EqualTo(new byte[] { 255, 255, 255, 255 }));
            Assert.That(over[9], Is.EqualTo(188), "half the light, not half the number");
        }

        /// <summary>
        /// T-478, T-480: the face was laid right through the head, so that its mouth showed on the neck. Every triangle belongs to one half of the picture. Until 3.3.0 only
        /// here; since 3.3.1 version 3 does the same, point by point.
        /// </summary>
        [Test]
        public void TheBackOfTheHeadHasNoFace()
        {
            var plain = Ours("Worker_Head").Single(p => p.Name == WorkerShape.Skin);
            var head = WorkerShape.Turned(plain, Glb.Unit);
            var theirs = Three.WorkerShape.Turned(Theirs("Worker_Head").Single(p => p.Name == WorkerShape.Skin), Glb.Unit);
            Assert.That(theirs.Index, Is.EqualTo(head.Index));
            Assert.That(theirs.Coarser.Select(c => c.Index), Is.EqualTo(head.Coarser.Select(c => c.Index)));
            Assert.That(theirs.Uv.Zip(head.Uv, (a, b) => (a - b).Length()).Max(), Is.LessThan(Near));
            const int size = WorkerPaint.Size;
            foreach (var closed in new[] { false, true })
            {
                Assert.That(WorkerPaint.Head(closed), Is.EqualTo(Three.WorkerPaint.Head(closed)));
                var picture = WorkerPaint.Over(WorkerPaint.Head(closed), 0xb99c79);
                byte[] Half(byte[] all, int first) => Enumerable.Range(0, size).SelectMany(row => all.Skip(4 * (2 * row * size + first)).Take(4 * size)).ToArray();
                Assert.That(Half(WorkerPaint.Head(closed), 0), Is.EqualTo(Three.WorkerPaint.Face(closed)), "the face itself is version 3's");
                var back = Half(picture, size);
                // Only the even shade of the neck: nothing redder than the skin, and the same from left to right below the hair.
                Assert.That(Enumerable.Range(0, size * size).Max(i => back[4 * i] - back[4 * i + 1]), Is.LessThanOrEqualTo(0xb9 - 0x9c));
                var mouth = (int)((0.5 - (1.5465 - WorkerPaint.FaceMiddleM) / WorkerPaint.FaceM) * size);
                Assert.That(Enumerable.Range(size / 2 - 60, 120).Select(x => back[4 * (mouth * size + x)]).Distinct().Count(), Is.EqualTo(1));
            }
            // The shape stays; the points at the border are there twice.
            Assert.That(head.Index.Select(v => head.Points[v]), Is.EqualTo(plain.Index.Select(v => plain.Points[v])));
            Assert.That(head.Index.Select(v => head.Shade[v]), Is.EqualTo(plain.Index.Select(v => plain.Shade[v])));
            Assert.That(head.Joints.Length, Is.EqualTo(4 * head.Points.Length));
            Assert.That(head.Points, Has.Length.LessThan(1.4 * plain.Points.Length));
            for (var t = 0; t < head.Index.Length; t += 3)
            {
                var corners = head.Index[t..(t + 3)];
                var right = corners.Select(v => WorkerPaint.OnPicture(head.Uv[v], head.Name, true).X > 0.5f).Distinct().ToList();
                Assert.That(right, Has.Count.EqualTo(1), "no triangle over both halves");
                var middle = corners.Aggregate(Vector3.Zero, (sum, v) => sum + Vector3.Transform(head.Points[v], Glb.ToModel) / 3);
                if (Math.Abs(middle.X) < 0.05 && middle.Y is > 1.53f and < 1.56f)
                {
                    Assert.That(right[0] || middle.Z <= 0, $"{middle}: the neck");
                    Assert.That(!right[0] || middle.Z >= -0.05, $"{middle}: the mouth");
                }
            }
        }

        /// <summary>The eyes painted on the picture lie on the eyes of the face, and cloth, leather and tape have version 3's scale.</summary>
        [Test]
        public void ThePicturesLieWhereVersion3PutsThem()
        {
            var face = WorkerShape.Turned(Ours("Worker_Head").Single(p => p.Name == WorkerShape.Skin), Glb.Unit);
            var picture = WorkerPaint.Over(WorkerPaint.Head(false), 0xb99c79);
            double Darkness(double x, double y, int side = -1)
            {
                // Seen from the front (or from behind): the point of the head there.
                var at = face.Index.Distinct().Where(v => face.Normals[v] is var n && Vector3.TransformNormal(n, Glb.ToModel).Z * side > 0)
                    .MinBy(v => Vector3.Transform(face.Points[v], Glb.ToModel) is var p ? Math.Pow(p.X - x, 2) + Math.Pow(p.Y - y, 2) : 0);
                var exact = Vector3.Transform(face.Points[at], Glb.ToModel);
                var uv = WorkerPaint.OnPicture(face.Uv[at], face.Name, true) + new Vector2((float)(exact.X - x) / 2, (float)(exact.Y - y)) / (float)WorkerPaint.FaceM;
                Assert.That(uv.X is > 0 and < 1 && uv.Y is > 0 and < 1, $"{uv} is on the picture");
                Assert.That(uv.X, side < 0 ? Is.LessThan(0.5) : Is.GreaterThan(0.5), "the face in front, the back of the head behind (T-478)");
                var pixel = 4 * ((int)(uv.Y * WorkerPaint.Size) * 2 * WorkerPaint.Size + (int)(uv.X * 2 * WorkerPaint.Size));
                return 255 - picture[pixel];
            }
            foreach (var side in new[] { -1, 1 })
            {
                Assert.That(Darkness(side * WorkerPaint.EyeX, WorkerPaint.EyeY), Is.GreaterThan(150), "a pupil");
            }
            Assert.That(Darkness(0, 1.66), Is.LessThan(100), "the forehead");
            Assert.That(Darkness(0, 1.5465), Is.GreaterThan(80), "the lip");

            var metre = Vector2.One;
            Assert.That(WorkerPaint.OnPicture(metre, "Worker_Vest", false).X, Is.EqualTo(1 / WorkerPaint.ClothM).Within(1e-5));
            Assert.That(WorkerPaint.OnPicture(metre, WorkerHands.GloveMaterial, false).X, Is.EqualTo(2 / WorkerPaint.ClothM).Within(1e-5));
            Assert.That(WorkerPaint.OnPicture(metre, WorkerShape.Bands, false), Is.EqualTo(metre));
        }

        /// <summary>One rule for the hands of both views: the glove worn, or bare skin (never the white of an unknown material).</summary>
        [Test]
        public void BothViewsShowTheSameHands()
        {
            foreach (var look in WorkerLook.Arms)
            {
                var third = look.Paint(WorkerHands.GloveMaterial, false);
                Assert.That(third ?? WorkerLook.Skin, Is.EqualTo(look.GloveColour), $"{look}");
                Assert.That(third == null, Is.EqualTo(look.Gloves == WorkerGloves.Bare), $"{look}");
            }
            var own = WorkerHands.Own(WorkerHands.GloveMaterial);
            Assert.That(own, Is.EqualTo(WorkerShape.Skin));
            Assert.That(Glb.Parts("Worker_Body").Select(p => p.Name), Has.Member(own).And.No.Member(WorkerHands.GloveMaterial), "the file has a colour for them");
            Assert.That(WorkerHands.Own("Worker_Vest"), Is.EqualTo("Worker_Vest"));
        }

        /// <summary>The bones of the idle clip as turns in their parents' frames.</summary>
        private static Quaternion[] Locals(IReadOnlyList<RigBone> bones) => bones.Select(b => b.Parent < 0 ? b.Turn
            : Quaternion.Normalize(Quaternion.Conjugate(bones[b.Parent].Turn) * b.Turn)).ToArray();

        private static (Vector3 At, Quaternion Turn) Global(IReadOnlyList<RigBone> bones, Quaternion[] local, int i)
        {
            if (bones[i].Parent < 0)
            {
                return (bones[i].At, local[i]);
            }
            var parent = bones[bones[i].Parent];
            var (at, turn) = Global(bones, local, bones[i].Parent);
            return (at + Vector3.Transform(bones[i].At - parent.At, turn * Quaternion.Conjugate(parent.Turn)), Quaternion.Normalize(turn * local[i]));
        }

        [Test]
        public void TheHandReachesTheGripAndLetsGoForAShortAnimation()
        {
            var idle = Ours(Glb.Pose("Idle", 0));
            var hold = new WorkerHold(idle, true);
            var pose = new WorkerPose(idle) { Hold = hold, Arm = 1 };
            int Bone(string name) => idle.FindIndex(b => b.Name == name);
            var local = Locals(idle);
            pose.Apply(local);
            var wrist = Global(idle, local, Bone("Wrist.R"));
            Assert.That(Vector3.Distance(wrist.At, hold.Wrist.At), Is.LessThan(1e-4), "the tool's holder is made for this place");
            Assert.That(MathF.Abs(Quaternion.Dot(wrist.Turn, hold.Wrist.Turn)), Is.EqualTo(1).Within(1e-4));

            var low = Locals(idle);
            pose.Arm = 0;
            pose.Apply(low);
            Assert.That(Vector3.Distance(Global(idle, low, Bone("Wrist.R")).At, idle[Bone("Wrist.R")].At), Is.LessThan(1e-4), "the arm hangs down");
            Assert.That(low[Bone("Middle3.R")], Is.EqualTo(local[Bone("Middle3.R")]), "the fingers stay closed");

            pose.Hold = null;
            var open = Locals(idle);
            pose.Apply(open);
            Assert.That(open, Is.EqualTo(Locals(idle)), "an open hand leaves the clip alone");
        }

        [Test]
        public void TheChestLooksAheadWhileTheLegsGoSideways()
        {
            var idle = Ours(Glb.Pose("Idle", 0));
            var pose = new WorkerPose(idle);
            for (var i = 0; i < 120; i++)
            {
                pose.Motion.Update(0.03, 0, 0, 1 / 60.0); // to the right
            }
            Assert.That(pose.Motion.Legs, Is.EqualTo(-WorkerMotion.MaxTurn).Within(0.01), "to the right is negative");
            var local = Locals(idle);
            pose.Apply(local);
            var body = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)pose.Motion.Legs); // WorkerView turns the whole model by this
            var torso = idle.FindIndex(b => b.Name == "Torso");
            var (now, before) = (Vector3.Transform(Vector3.UnitX, body * Global(idle, local, torso).Turn), Vector3.Transform(Vector3.UnitX, idle[torso].Turn));
            Assert.That(Vector3.Dot(now, before), Is.GreaterThan(0.97f), "the upper body turns back");
        }

        /// <summary>T-378's picture: the hands, with their gloves, lie over the face while the burning clothes are rolled out.</summary>
        [Test]
        public void TheHandsCoverTheFaceWhileTheClothesBurn()
        {
            var plan = FallPlan.Free(0.4, 0);
            foreach (var t in new[] { 0, 0.5, 0.8, 0.9, 1.5, 3 })
            {
                Assert.That(BurnLook.Fold(t), Is.EqualTo(Run.BurnLook.Body(t, Run.FallPlan.Free(0.4, 0)).Fold), $"{t}");
            }
            var lying = Ours(Glb.Pose("Death", 1.5f));
            var pose = new WorkerPose(lying);
            var (before, after) = (Locals(lying), Locals(lying));
            pose.Apply(before);
            pose.Fold = BurnLook.Fold(1.5);
            pose.Apply(after);
            int Bone(string name) => lying.FindIndex(b => b.Name == name);
            foreach (var side in new[] { "L", "R" })
            {
                double Off(Quaternion[] local) => Vector3.Distance(Global(lying, local, Bone("Middle2." + side)).At, Global(lying, local, Bone("Head")).At);
                Assert.That(Off(after), Is.LessThan(0.32), $"{side} hand at the face, before {Off(before)}");
                Assert.That(Off(before), Is.GreaterThan(Off(after) + 0.1));
            }
            Assert.That(plan.Back, Is.GreaterThan(0));
        }

        [Test]
        public void ATurnInTheParentsFrameIsMirroredForUnity()
        {
            // The same as mirroring both bones and taking the difference there.
            static Quaternion Mirrored(Quaternion q) => new(q.X, -q.Y, -q.Z, q.W);
            foreach (var bone in Glb.Bones.Where(b => b.Parent >= 0))
            {
                var parent = Glb.Bones[bone.Parent].Turn;
                var inUnity = Quaternion.Conjugate(Mirrored(parent)) * Mirrored(bone.Turn);
                var ours = WorkerBones.Local(Quaternion.Conjugate(parent) * bone.Turn);
                Assert.That(MathF.Abs(Quaternion.Dot(ours, inUnity)), Is.EqualTo(1).Within(1e-5), bone.Name);
            }
        }

        [Test]
        public void TheStepsAreAsFastAsInVersion3()
        {
            Assert.That((WorkerBlend.WalkClipMps, WorkerBlend.RunClipMps), Is.EqualTo((Three.WorkerBlend.WalkClipMps, Three.WorkerBlend.RunClipMps)));
            Assert.That(WorkerBlend.IdlePace, Is.EqualTo(Three.WorkerBlend.IdleTimeScale).Within(1e-6));
            for (var speed = 0f; speed < 6; speed += 0.1f)
            {
                Assert.That(WorkerBlend.WalkPace(speed), Is.EqualTo(Three.WorkerBlend.WalkTimeScale(speed)).Within(1e-6));
                Assert.That(WorkerBlend.RunPace(speed), Is.EqualTo(Three.WorkerBlend.RunTimeScale(speed)).Within(1e-6));
            }
        }

        /// <summary>T-481: the standing foot stays where it is, and the step sounds when the drawn foot comes down.</summary>
        [TestCase("Walk", PlayerMotion.WalkSpeed, StepClock.WalkStepM)]
        [TestCase("Run", PlayerMotion.RunSpeed, StepClock.RunStepM)]
        public void TheFeetDoNotSlide(string clip, float speed, double stepM)
        {
            var pace = clip == "Walk" ? WorkerBlend.WalkPace(speed) : WorkerBlend.RunPace(speed);
            var seconds = clip == "Walk" ? 1.333 : 0.79;
            var feet = new[] { "Foot.L", "Foot.R" }.Select(f => Glb.Bones.ToList().FindIndex(b => b.Name == f)).ToArray();
            const double dt = 1 / 60.0;
            const int frames = 240;
            var drawn = Enumerable.Range(0, frames).Select(i => Glb.Pose(clip, (float)(i * dt * pace % seconds))).ToList();
            var slides = new List<double>();
            foreach (var foot in feet)
            {
                var ground = drawn.Min(p => p[foot].At.Y) + 0.012f;
                slides.AddRange(drawn.Zip(drawn.Skip(1)).Where(p => p.First[foot].At.Y < ground && p.Second[foot].At.Y < ground)
                    .Select(p => ((p.Second[foot].At.Z - p.First[foot].At.Z) / dt) - speed)); // it looks along -z: the foot moves to +z
            }
            slides.Sort();
            Assert.That(slides[slides.Count / 2], Is.Zero.Within(0.07 * speed), "metres a second over the ground");

            var (clock, steps) = (new StepClock(), new List<int>());
            for (var i = 0; i < frames; i++)
            {
                if (clock.Tick(dt, 0, speed * i * dt, 0, (drawn[i][feet[0]].At.Y, drawn[i][feet[1]].At.Y), true, out _))
                {
                    steps.Add(i);
                    Assert.That(feet.Min(f => drawn[i][f].At.Y), Is.LessThanOrEqualTo(StepClock.LandedM), "a foot is down");
                }
            }
            Assert.That(steps.Count, Is.EqualTo(frames * dt * speed / stepM).Within(1.6));
        }

        /// <summary>T-483: the middle of the body stands on the player's place, as version 3 puts the model there, and the soles on the ground.</summary>
        [Test]
        public void TheBodyStandsOnThePlayersPlace()
        {
            var (z, y) = (Glb.Vertices.Select(v => v.At.Z).ToList(), Glb.Vertices.Select(v => v.At.Y).ToList());
            Assert.That(-(z.Min() + z.Max()) / 2, Is.EqualTo(WorkerBlend.AheadM).Within(2e-3), "it looks along -z here");
            Assert.That(-y.Min(), Is.EqualTo(WorkerBlend.LiftM).Within(1e-3));
        }

        /// <summary>T-483: the dark spots under shoes and body are version 3's.</summary>
        [Test]
        public void TheShadeUnderThePersonIsVersion3s()
        {
            Assert.That(ShadeSpots.LiftM, Is.EqualTo(Three.ShadeSpots.LiftM));
            Assert.That(ShadeSpots.All.Select(s => (s.Bone, s.Width, s.Length, s.Ahead, s.RestM)), Is.EqualTo(Three.ShadeSpots.All.Select(s => (s.Bone, s.Width, s.Length, s.Ahead, s.RestM))));
            foreach (var (ours, theirs) in ShadeSpots.All.Zip(Three.ShadeSpots.All))
            {
                Assert.That(Glb.Bones.Any(b => b.Name == ours.Bone), ours.Bone);
                for (var height = 0f; height < 0.6f; height += 0.05f)
                {
                    Assert.That(ours.Darkness(height), Is.EqualTo(theirs.Darkness(height)).Within(1e-6));
                }
            }
            Assert.That(new[] { 0, 0.45, 1, 1.4 }.Select(ShadeSpots.Fade), Is.EqualTo(new[] { 1, 0.55, 0, 0 }).Within(1e-9), "PeopleShade's gradient");
            Assert.That((ShadeSpots.Pixel(0), ShadeSpots.Pixel(1)), Is.EqualTo((1.0, 0.0)));
        }

        /// <summary>What the play-mode test and the play-through ask of the drawn legs is true for the clips, and not for one who stands in a pose.</summary>
        [Test]
        public void TheWalkMovesTheFeetPastEachOther()
        {
            var (left, right) = (Glb.Bones.ToList().FindIndex(b => b.Name == "Foot.L"), Glb.Bones.ToList().FindIndex(b => b.Name == "Foot.R"));
            double Swing(string clip, double seconds)
            {
                var ahead = Enumerable.Range(0, 40).Select(i => Glb.Pose(clip, (float)(i / 40.0 * seconds))).Select(p => p[right].At.Z - p[left].At.Z).ToList();
                return ahead.Max() - ahead.Min();
            }
            Assert.That(Swing("Walk", 1.333), Is.GreaterThan(2.5 * WorkerBlend.LeastSwingM));
            Assert.That(Swing("Idle", 1.6), Is.LessThan(0.2 * WorkerBlend.LeastSwingM));
        }
    }
}
