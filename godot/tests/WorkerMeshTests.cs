#nullable enable

using System.Numerics;
using HvGame.Player;
using HvGame.Stations;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-384: the rounded worker: the shape and the weights of Worker.glb, in every pose, and what it holds.</summary>
    public class WorkerMeshTests
    {
        private static readonly WorkerGlb Glb = new();
        private static readonly bool[] Hand = Glb.Bones.Select(b => WorkerHands.IsHandBone(b.Name)).ToArray();

        private static readonly Dictionary<string, (List<WorkerMesh.Part> Before, List<WorkerMesh.Refined> After)> Meshes = Glb.Meshes.ToDictionary(m => m, m =>
        {
            var head = m == "Worker_Head";
            var parts = Glb.Parts(m);
            return (WorkerShape.Prepare(parts, head, j => Hand[j], Glb.Unit), WorkerShape.Refine(parts, head, j => Hand[j], Glb.Unit));
        });

        private static int BoneAt(string name) => Glb.Bones.ToList().FindIndex(b => b.Name == name);

        /// <summary>Points of a mesh with the bones in <paramref name="pose"/>.</summary>
        private static Vector3[] Posed(Vector3[] points, int[] joints, float[] weights, IReadOnlyList<(Vector3 At, Quaternion Turn)> pose) =>
            points.Select((p, v) =>
            {
                var (from, sum) = (Vector3.Transform(p, Glb.ToModel), Vector3.Zero);
                for (var k = 4 * v; k < 4 * v + 4; k++)
                {
                    var bind = Glb.Bones[joints[k]];
                    var (at, turn) = pose[joints[k]];
                    sum += weights[k] * (at + Vector3.Transform(from - bind.At, turn * Quaternion.Conjugate(bind.Turn)));
                }
                return sum;
            }).ToArray();

        private static IEnumerable<(string, List<(Vector3, Quaternion)>)> Poses()
        {
            foreach (var (clip, at) in new[] { ("Idle", 0f), ("Walk", 0.4f), ("Run", 0.3f), ("Death", 0.5f), ("Death", 9f), ("Interact", 0.4f), ("HitRecieve", 0.2f) })
            {
                yield return ($"{clip} {at}", Glb.Pose(clip, at).Select(b => (b.At, b.Turn)).ToList());
            }
            foreach (var state in Enum.GetValues<CasualtyState>())
            {
                var rig = new CasualtyRig(Glb.Bones);
                rig.Show(state, 0);
                rig.Show(state, 1);
                yield return ($"casualty {state}", Enumerable.Range(0, Glb.Bones.Count).Select(rig.Global).ToList());
            }
        }

        [Test]
        public void EveryPoseKeepsItsShape()
        {
            foreach (var (name, pose) in Poses())
            {
                foreach (var (mesh, (before, after)) in Meshes)
                {
                    foreach (var (old, now) in before.Zip(after))
                    {
                        // Each coarse triangle and its corners in the finest mesh are the same points, posed.
                        var a = Posed(old.Points, old.Joints, old.Weights, pose);
                        var b = Posed(now.Points, now.Joints, now.Weights, pose);
                        var coarsest = now.Coarser[^1].Index;
                        Assert.That(coarsest, Has.Length.EqualTo(old.Index.Length), $"{mesh} {old.Name}");
                        for (var i = 0; i < coarsest.Length; i++)
                        {
                            Assert.That(Vector3.Distance(b[coarsest[i]], a[old.Index[i]]), Is.LessThan(0.002), $"{name}: {mesh} {old.Name}");
                        }
                        // The divisions of a triangle stay near it: no torn or stretched skin.
                        var per = now.Index.Length / old.Index.Length;
                        for (var t = 0; t < old.Index.Length; t += 3)
                        {
                            var corners = new[] { a[old.Index[t]], a[old.Index[t + 1]], a[old.Index[t + 2]] };
                            var (middle, size) = ((corners[0] + corners[1] + corners[2]) / 3, 0f);
                            size = corners.Max(c => Vector3.Distance(c, middle));
                            for (var i = t * per; i < (t + 3) * per; i++)
                            {
                                Assert.That(Vector3.Distance(b[now.Index[i]], middle), Is.LessThan(1.45f * size + 0.004f), $"{name}: {mesh} {old.Name} triangle {t / 3}");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void TheWeightsAreWholeAndTheNormalsPointOutwards()
        {
            foreach (var part in Meshes.Values.SelectMany(m => m.After))
            {
                for (var v = 0; v < part.Points.Length; v++)
                {
                    Assert.That(part.Weights[(4 * v)..(4 * v + 4)].Sum(), Is.EqualTo(1).Within(1e-3), part.Name);
                    Assert.That(part.Normals[v].Length(), Is.EqualTo(1).Within(1e-3), part.Name);
                    Assert.That(part.Right[v].Length(), Is.EqualTo(1).Within(1e-3), part.Name);
                    Assert.That(part.Shade[v], Is.InRange(0.4f, 1f), part.Name);
                }
                var (with, against) = (0, 0);
                for (var t = 0; t < part.Index.Length; t += 3)
                {
                    var (a, b, c) = (part.Index[t], part.Index[t + 1], part.Index[t + 2]);
                    var face = Vector3.Cross(part.Points[b] - part.Points[a], part.Points[c] - part.Points[a]);
                    _ = Vector3.Dot(face, part.Normals[a] + part.Normals[b] + part.Normals[c]) >= 0 ? with++ : against++; // glTF: counter-clockwise
                }
                Assert.That(against, Is.LessThan(0.01 * with + 1), part.Name);
            }
        }

        [Test]
        public void NeighbouringPartsShareTheirBorder()
        {
            // Every open edge of the rounded meshes comes from an open edge of the model: no cracks between the parts.
            static int Open(IEnumerable<(Vector3[] Points, int[] Index)> parts, float weld)
            {
                var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
                foreach (var (points, index) in parts)
                {
                    (int, int, int) Key(int i) => ((int)MathF.Round(points[i].X / weld), (int)MathF.Round(points[i].Y / weld), (int)MathF.Round(points[i].Z / weld));
                    for (var t = 0; t < index.Length; t += 3)
                    {
                        for (var i = 0; i < 3; i++)
                        {
                            var (a, b) = (Key(index[t + i]), Key(index[t + (i + 1) % 3]));
                            var edge = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                            edges[edge] = edges.GetValueOrDefault(edge) + 1;
                        }
                    }
                }
                return edges.Count(e => e.Value == 1);
            }
            foreach (var (mesh, (before, after)) in Meshes)
            {
                var times = 1 << WorkerShape.Levels(mesh == "Worker_Head");
                var weld = 0.00005f / Glb.Unit;
                var open = Open(before.Select(p => (p.Points, p.Index)), weld);
                Assert.That(Open(after.Select(p => (p.Points, p.Index)), weld), Is.LessThanOrEqualTo(times * open + 8), mesh);
            }
        }

        [Test]
        public void TheWorkerStaysAsTallAndThePartsAreFew()
        {
            var points = Meshes.Values.SelectMany(m => m.After).SelectMany(p => p.Points).Select(p => Vector3.Transform(p, Glb.ToModel).Y).ToList();
            Assert.That(points.Max() - points.Min(), Is.EqualTo(1.8).Within(0.006));
            Assert.That(Meshes.Values.Sum(m => m.After.Count), Is.EqualTo(11), "draw calls; the model has 13 parts");
            var body = Meshes["Worker_Body"].After;
            Assert.That(body.Select(p => p.Name), Is.EquivalentTo(new[] { "Worker_Yellow", "Worker_Vest", "LightBrown", "Skin", "Gloves" }));
            Assert.That(Meshes["Worker_Head"].After.Select(p => p.Name), Is.EquivalentTo(new[] { "Worker_Yellow", "Skin", "Eyebrows" }), "eyes and brows are painted");
            Assert.That(Meshes.Values.SelectMany(m => m.After).Sum(p => p.Index.Length / 3), Is.LessThan(32000));
            Assert.That(Meshes.Values.SelectMany(m => m.After).Sum(p => p.Coarser[^1].Index.Length / 3), Is.LessThanOrEqualTo(5240), "from afar no more than the model");
        }

        [Test]
        public void EdgesStayHardOnlyWhereTheyBelong()
        {
            // At one place: normals far apart = a hard edge. The brim and the sole have them, the fingers do not.
            static double Hard(WorkerMesh.Refined part) => part.Points.Zip(part.Normals).GroupBy(p => p.First)
                .Count(g => g.Any(a => g.Any(b => Vector3.Dot(a.Second, b.Second) < 0.8f))) / (double)part.Points.Distinct().Count();
            var parts = Meshes.Values.SelectMany(m => m.After).ToList();
            Assert.That(Hard(Meshes["Worker_Head"].After.Single(p => p.Name == "Worker_Yellow")), Is.GreaterThan(0.03), "helmet");
            Assert.That(Hard(parts.Single(p => p.Name == "Black")), Is.GreaterThan(0.05), "sole");
            Assert.That(Hard(parts.Single(p => p.Name == "Gloves")), Is.LessThan(0.02), "fingers");
        }

        [Test]
        public void TheCasualtyStillLiesOnTheFloor()
        {
            foreach (var (name, pose) in Poses().Where(p => p.Item1.StartsWith("casualty")))
            {
                var lowest = Meshes.Values.SelectMany(m => m.After).Min(p => Posed(p.Points, p.Joints, p.Weights, pose).Min(v => v.Y));
                // Lying, the torso and limbs rest on the ground and a finger may press in, as in CasualtyRigTests.
                Assert.That(lowest, Is.InRange(-0.03, 0.012), name);
            }
        }

        [Test]
        public void TheClosedHandHoldsEveryTool([Values] bool raised)
        {
            var hold = new WorkerHold(Glb.Pose("Idle", 0), raised);
            Vector3 At(string bone) => hold.Global(BoneAt(bone)).At;
            foreach (var finger in new[] { "Index4.R", "Middle4.R", "Ring4.R" })
            {
                Assert.That(Vector3.Distance(At(finger), hold.Grip), Is.LessThan(0.06), $"{finger} around the grip");
            }
            Assert.That(hold.Global(BoneAt("Foot.L")).At.Y, Is.LessThan(0.05), "the rest of the body stands");
            Assert.That(hold.Grip.X, Is.InRange(0.1, 0.3));
            if (raised)
            {
                Assert.That(At("Wrist.R").Z, Is.LessThan(At("LowerArm.R").Z - 0.15), "the forearm forwards (-z)");
                Assert.That(At("Thumb3.R").Y, Is.GreaterThan(At("Pinky3.R").Y + 0.03), "the thumb on top");
            }
            foreach (var id in HandTools.Known.Where(t => HandTools.Carried(t) != raised))
            {
                var mesh = ToolMesh.Of(HandTools.Of(id));
                var turn = Matrix4x4.CreateRotationX((float)HandTools.Lean(id));
                var points = mesh.Points.Select(p => Vector3.Transform(p, turn)).ToList();
                Assert.That(ThroughTheHand(mesh), Is.True, $"{id} is in the hand");
                Assert.That(points.Min(p => p.Y) + hold.Grip.Y, Is.GreaterThan(0.05), $"{id} above the ground");
                Assert.That(points.Max(p => p.Y) + hold.Grip.Y, Is.LessThan(2.6), $"{id} not out of sight");
                for (var t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    var (a, b, c) = (mesh.Triangles[t], mesh.Triangles[t + 1], mesh.Triangles[t + 2]);
                    var face = Vector3.Cross(mesh.Points[b] - mesh.Points[a], mesh.Points[c] - mesh.Points[a]);
                    Assert.That(Vector3.Dot(face, mesh.Normals[a] + mesh.Normals[b] + mesh.Normals[c]), Is.LessThan(1e-7), $"{id}: Godot's front is clockwise");
                }
            }
        }

        /// <summary>A part of the tool comes within 2.5 cm of the grip's middle.</summary>
        private static bool ThroughTheHand(ToolMesh mesh)
        {
            for (var t = 0; t < mesh.Triangles.Count; t += 3)
            {
                var (a, b, c) = (mesh.Points[mesh.Triangles[t]], mesh.Points[mesh.Triangles[t + 1]], mesh.Points[mesh.Triangles[t + 2]]);
                for (var i = 0; i <= 40; i++)
                {
                    for (var j = 0; j <= 40 - i; j++)
                    {
                        if ((a + (b - a) * (i / 40f) + (c - a) * (j / 40f)).Length() < 0.025f)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        [Test]
        public void TheFirstPersonArmIsTheRightForearmAndHand()
        {
            var hold = new WorkerHold(Glb.Pose("Idle", 0), true);
            var arm = hold.ViewArm(Meshes["Worker_Body"].After, Glb.ToModel, Glb.Bones, j => j);
            Assert.That(arm.Select(p => p.Name), Is.EqualTo(new[] { "Skin", "Gloves" }), "the sleeve, then the hand");
            Assert.That(arm[1].Index, Is.Not.Empty);
            Assert.That(arm[1].Points.Max(p => p.Length()), Is.LessThan(0.2), "one hand around the grip");
            Assert.That(arm[0].Points.Max(p => p.Z), Is.GreaterThan(0.35), "the forearm runs back out of the picture");
            Assert.That(arm[0].Points.OrderByDescending(p => p.Z).First().Y, Is.LessThan(-0.02), "from below");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AHandOfItsOwnIsUprightAndMirroredForTheLeft(bool left)
        {
            var hold = new WorkerHold(Glb.Pose("Idle", 0), true);
            var arm = hold.ViewArm(Meshes["Worker_Body"].After, Glb.ToModel, Glb.Bones, j => j);
            var hand = WorkerHold.HandOf(arm[1], left);
            Assert.That(hand.Points.Max(p => p.Length()), Is.LessThan(0.2), "around the grip");
            var wrist = hand.Points.OrderByDescending(p => p.Z).Take(20).Aggregate(Vector3.Zero, (sum, p) => sum + p / 20);
            Assert.That(wrist.Z, Is.GreaterThan(0.06), "the wrist is behind");
            Assert.That(MathF.Abs(wrist.Y), Is.LessThan(0.05), "and not below: the view's tilt is undone");
            // The back of the hand is outside: right of the right hand's grip, left of the left one's.
            var outside = hand.Points.Average(p => p.X);
            Assert.That(left ? -outside : outside, Is.GreaterThan(0.002));
            static double Front(WorkerHold.ArmPart part) => part.Index.Chunk(3).Average(t => Vector3.Dot(
                Vector3.Cross(part.Points[t[1]] - part.Points[t[0]], part.Points[t[2]] - part.Points[t[0]]),
                part.Normals[t[0]] + part.Normals[t[1]] + part.Normals[t[2]]) >= 0 ? 1.0 : 0);
            Assert.That(Front(hand), Is.EqualTo(Front(arm[1])).Within(0.001), "the same side of the triangles is the front");
        }

        /// <summary>T-534: the sleeve of the arc suit on a hand of its own begins at the hand and ends closed, a little behind the wrist.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ASleeveOfItsOwnIsShortAndClosed(bool left)
        {
            var hold = new WorkerHold(Glb.Pose("Idle", 0), true);
            var arm = hold.ViewArm(Meshes["Worker_Body"].After, Glb.ToModel, Glb.Bones, j => j);
            var (sleeve, hand) = (WorkerHold.HandOf(hold.ShortSleeve(arm[0]), left), WorkerHold.HandOf(arm[1], left));
            Assert.That(sleeve.Points.Max(p => p.Length()), Is.LessThan(0.32));
            Assert.That(sleeve.Points.Min(p => p.Z), Is.LessThan(hand.Points.Max(p => p.Z)), "no gap between hand and sleeve");
            var end = sleeve.Points.OrderByDescending(p => p.Z).First();
            Assert.That(end.Z, Is.GreaterThan(hand.Points.Max(p => p.Z) + 0.05), "it covers what was bare");
            // The only open edge is the one at the wrist, under the roll of the cuff.
            var open = WorkerHold.OpenEdges(sleeve.Points, sleeve.Index).SelectMany(l => l).Select(i => sleeve.Points[i]).ToList();
            Assert.That(open, Is.Not.Empty);
            Assert.That(open.Max(p => p.Z), Is.LessThanOrEqualTo(hand.Points.Max(p => p.Z) + 0.005f), "closed at the elbow");
            // The lid: flat, seen from behind a front, and as wide as the sleeve.
            var lid = sleeve.Index.Chunk(3).Where(t => t.All(i => Vector3.Dot(sleeve.Normals[i], Out(left)) > 0.999f)).ToList();
            Assert.That(lid, Has.Count.GreaterThan(8));
            foreach (var t in lid)
            {
                var (a, b, c) = (sleeve.Points[t[0]], sleeve.Points[t[1]], sleeve.Points[t[2]]);
                Assert.That(Vector3.Dot(a - b, Out(left)), Is.EqualTo(0).Within(1e-4), "flat");
                var side = Vector3.Dot(Vector3.Cross(b - a, c - a), Out(left));
                Assert.That(side * Winding(arm[0]), Is.GreaterThan(0), "its front is outside, as the sleeve's");
            }
            var middle = lid.SelectMany(t => t).GroupBy(i => i).OrderByDescending(g => g.Count()).First().Key;
            Assert.That(lid.SelectMany(t => t).Max(i => Vector3.Distance(sleeve.Points[i], sleeve.Points[middle])), Is.InRange(0.03, 0.09), "as wide as the sleeve");

            Vector3 Out(bool mirrored) // from the wrist to the elbow in the hand's frame
            {
                var back = WorkerHold.HandOf(arm[0] with { Points = new[] { hold.ViewBack } }, mirrored).Points[0];
                return Vector3.Normalize(back);
            }
        }

        /// <summary>1 if the triangles' cross products point where the normals do, else -1.</summary>
        private static float Winding(WorkerHold.ArmPart part) => MathF.Sign(part.Index.Chunk(3).Sum(t => Vector3.Dot(
            Vector3.Cross(part.Points[t[1]] - part.Points[t[0]], part.Points[t[2]] - part.Points[t[0]]), part.Normals[t[0]])));

        /// <summary>T-534: the sleeve is the arm's own as far as the cut, and it ends closed wherever that is; the uneven end of the model lies behind it.</summary>
        [Test]
        public void TheSleeveCoversTheArmAsFarAsTheCut()
        {
            var hold = new WorkerHold(Glb.Pose("Idle", 0), true);
            var arm = hold.ViewArm(Meshes["Worker_Body"].After, Glb.ToModel, Glb.Bones, j => j)[0];
            var sleeve = hold.ShortSleeve(arm);
            float Behind(Vector3 p) => Vector3.Dot(p - hold.ViewWrist, hold.ViewBack);
            Assert.That(arm.Points.Where(p => Behind(p) <= WorkerHold.SleeveM), Is.SubsetOf(sleeve.Points), "nothing of the arm is missing");
            Assert.That(sleeve.Points.Max(Behind), Is.EqualTo(WorkerHold.SleeveM).Within(1e-4));
            Assert.That(WorkerHold.OpenEdges(arm.Points, arm.Index).Max(l => l.Max(i => Behind(arm.Points[i])) - l.Min(i => Behind(arm.Points[i]))), Is.GreaterThan(0.05), "the model's own end is uneven");

            // An arm whose own end is before the cut: the row of edges is not flat, and is closed all the same.
            var shorter = arm with { Index = arm.Index.Chunk(3).Where(t => t.Average(i => Behind(arm.Points[i])) < 0.1f).SelectMany(t => t).ToArray() };
            var closed = hold.ShortSleeve(shorter);
            Assert.That(WorkerHold.OpenEdges(closed.Points, closed.Index).SelectMany(l => l).Max(i => Behind(closed.Points[i])), Is.LessThan(0.03));
        }

        /// <summary>T-555: the bare forearm in a headset goes on from the hand without a gap or a step, is no thicker than the sleeve, and ends closed.</summary>
        [Test]
        public void TheBareForearmGoesOnFromTheHand()
        {
            var hold = new WorkerHold(Glb.Pose("Idle", 0), true);
            var bare = hold.ViewArm(Meshes["Worker_Body"].After, Glb.ToModel, Glb.Bones, j => j, bare: true);
            var usual = hold.ViewArm(Meshes["Worker_Body"].After, Glb.ToModel, Glb.Bones, j => j);
            var (arm, hand) = (hold.ShortSleeve(bare[0]), bare[1]);
            Assert.That(hand.Points, Is.EqualTo(usual[1].Points), "the same hand");
            float Behind(Vector3 p) => Vector3.Dot(p - hold.ViewWrist, hold.ViewBack);
            float Far(Vector3 p) => (p - hold.ViewWrist - hold.ViewBack * Behind(p)).Length();
            Assert.That(arm.Points.Max(Behind), Is.EqualTo(WorkerHold.SleeveM).Within(1e-4));
            var open = WorkerHold.OpenEdges(arm.Points, arm.Index).SelectMany(l => l).ToList();
            Assert.That(open, Is.Not.Empty);
            foreach (var i in open)
            {
                Assert.That(hand.Points.Min(p => Vector3.Distance(p, arm.Points[i])), Is.LessThan(1e-4), "open only where the hand begins");
            }
            Assert.That(arm.Points.Max(Far), Is.LessThan(hold.ShortSleeve(usual[0]).Points.Max(Far)));
            // Around the wrist it stays inside the cuff of a glove.
            var cuff = WorkerKit.Cuff(usual, hold.ViewWrist, hold.ViewBack);
            var (from, to) = (cuff.Points.Min(Behind), cuff.Points.Max(Behind));
            Assert.That(arm.Points.Where(p => Behind(p) >= from && Behind(p) <= to).Max(Far), Is.LessThan(cuff.Points.Max(Far)));
        }

        [TestCaseSource(typeof(HandTools), nameof(HandTools.Known))]
        public void TheWorkingEndIsInTheFirstPersonViewAndTheCrosshairFree(string id)
        {
            var mesh = ToolMesh.Of(HandTools.Of(id));
            var (up, turn) = HandTools.ViewPose(id);
            var rotation = Matrix4x4.CreateRotationX((float)turn);
            var rest = new Vector3((float)HandTools.ViewRest.X, (float)HandTools.ViewRest.Y, (float)HandTools.ViewRest.Z);
            var scale = (float)HandTools.ViewScale;
            var seen = mesh.Points.Select(p => rest + scale * (Vector3.Transform(p, rotation) + new Vector3(0, (float)up, 0))).ToList();
            var half = MathF.Tan(35 * MathF.PI / 180); // the camera's 70 degrees upright; half the height of the picture = 1
            Vector2 Screen(Vector3 p) => new Vector2(p.X, p.Y) / (-p.Z * half);
            // The working end: the top of what is held upright, the front of what is carried.
            float Along(Vector3 p) => HandTools.Carried(id) ? -p.Z : p.Y;
            var most = mesh.Points.Max(Along);
            var end = Enumerable.Range(0, seen.Count).Where(i => Along(mesh.Points[i]) > most - 0.03f).Select(i => seen[i]).ToList();
            foreach (var p in end)
            {
                Assert.That(-p.Z, Is.GreaterThan(0.05), "before the near plane");
                Assert.That(MathF.Abs(Screen(p).X), Is.LessThan(16 / 9f), $"{id} at {Screen(p)}");
                Assert.That(MathF.Abs(Screen(p).Y), Is.LessThan(1), $"{id} at {Screen(p)}");
            }
            for (var t = 0; t < mesh.Triangles.Count; t += 3)
            {
                var (a, b, c) = (seen[mesh.Triangles[t]], seen[mesh.Triangles[t + 1]], seen[mesh.Triangles[t + 2]]);
                if (Math.Max(a.Z, Math.Max(b.Z, c.Z)) > -0.05f)
                {
                    continue; // beside or behind the eye
                }
                for (var i = 0; i <= 20; i++)
                {
                    for (var j = 0; j <= 20 - i; j++)
                    {
                        Assert.That(Screen(a + (b - a) * (i / 20f) + (c - a) * (j / 20f)).Length(), Is.GreaterThan(0.08), $"{id} covers the crosshair");
                    }
                }
            }
        }

        [TestCaseSource(typeof(HandTools), nameof(HandTools.Known))]
        public void TheToolChangesOutOfSight(string id)
        {
            var mesh = ToolMesh.Of(HandTools.Of(id));
            var (up, turn) = HandTools.ViewPose(id);
            var (x, y, z, grip) = HandTools.ViewSway(0, 0, 0, 1, HandTools.ViewDrop(id, mesh));
            var place = Matrix4x4.CreateRotationX((float)turn) * Matrix4x4.CreateTranslation(0, (float)up, 0) * Matrix4x4.CreateRotationX((float)grip)
                * Matrix4x4.CreateScale((float)HandTools.ViewScale) * Matrix4x4.CreateTranslation((float)x, (float)y, (float)z);
            var half = MathF.Tan(35 * MathF.PI / 180);
            foreach (var p in mesh.Points.Select(p => Vector3.Transform(p, place)).Where(p => p.Z < -0.05f))
            {
                Assert.That(p.Y / -p.Z, Is.LessThan(-half), $"{id} at {p}");
            }
            Assert.That(HandTools.ViewSway(3, 2, 0.1, 0, 5), Is.EqualTo(HandTools.ViewSway(3, 2, 0.1)), "up again: as if nothing had been");
        }

        [Test]
        public void TheHandGoesDownAndComesUpWithTheNewTool()
        {
            var swap = new ToolSwap();
            Assert.That(swap.Update("a", 0.01), Is.EqualTo("a"));
            Assert.That(swap.Low, Is.EqualTo(0), "a run starts with the hand ready");
            const double dt = 1 / 60.0;
            var (low, seconds) = (0.0, 0.0);
            while (swap.Update("b", dt) != "b")
            {
                Assert.That(swap.Low, Is.GreaterThan(low));
                (low, seconds) = (swap.Low, seconds + dt);
            }
            Assert.That(swap.Low, Is.EqualTo(1), "it changes at the lowest point");
            while (swap.Low > 0)
            {
                swap.Update("b", dt);
                seconds += dt;
            }
            Assert.That(seconds, Is.EqualTo(0.25).Within(0.04));
            // A fast wheel: every frame another tool; the hand never jumps and ends with the last one.
            low = 0;
            for (var i = 0; i < 60; i++)
            {
                swap.Update(i < 30 ? $"t{i}" : "last", dt);
                Assert.That(Math.Abs(swap.Low - low), Is.LessThan(0.26));
                low = swap.Low;
            }
            Assert.That((swap.Shown, swap.Low), Is.EqualTo(("last", 0.0)));
            // Put away, then taken from the empty hand: it only comes up.
            for (var i = 0; i < 20; i++)
            {
                swap.Update(null, dt);
            }
            Assert.That(swap.Shown, Is.Null);
            Assert.That(swap.Update("c", dt), Is.EqualTo("c"));
            Assert.That(swap.Low, Is.EqualTo(1));
        }

        [Test]
        public void TheEquipmentTeachesNothingWrong()
        {
            // The insulating helmet (EN 50365) has no openings: only the sticker in front lies on the shell.
            var head = WorkerKit.Add("Worker_Head", Meshes["Worker_Head"].After, Glb.Unit).Single(p => p.Name == WorkerKit.Name);
            var shell = head.Points.Select(p => p * Glb.Unit).Where(p => p.Z > 1.68f).ToList();
            Assert.That(shell, Is.Not.Empty);
            Assert.That(shell.All(p => MathF.Abs(p.X) < 0.02f && p.Y < -0.1f), Is.True);
            // The GRP ladder is non-conductive in every part.
            Assert.That(HandTools.Of("grp_ladder").Select(p => HandTools.Finish(p.Colour)), Has.None.EqualTo(ToolFinish.Metal));
            Assert.That(HandTools.Of("aluminium_ladder").Select(p => HandTools.Finish(p.Colour)), Has.Some.EqualTo(ToolFinish.Metal));
            // Bare metal only at the very end: the screwdriver's tip and both probes of the tester.
            static double Bare(string id, Func<ToolPart, bool> probe)
            {
                double Top(bool metal) => HandTools.Of(id).Where(p => p.Shape != ToolShape.Tube && probe(p) && HandTools.Finish(p.Colour) == ToolFinish.Metal == metal)
                    .Max(p => p.Y + (p.Shape == ToolShape.Box ? p.B : p.C) / 2);
                return Top(true) - Top(false);
            }
            Assert.That(Bare("insulated_tools", _ => true), Is.InRange(0.005, 0.015));
            Assert.That(Bare("lv_tester", p => p.X > -0.03), Is.InRange(0.001, 0.0041));
            Assert.That(Bare("lv_tester", p => p.X < -0.03), Is.InRange(0.001, 0.0041));
            // The earthing lead stays away from the hand on the pole.
            var set = ToolMesh.Of(HandTools.Of("earthing_set"));
            var lead = HandTools.Of("earthing_set").First(p => p.Shape == ToolShape.Tube).Colour;
            Assert.That(set.Points.Where((_, i) => set.Colours[i] == lead).Where(p => p.Y < 0.3f).Min(p => new Vector2(p.X, p.Z).Length()), Is.GreaterThan(0.15));
        }

        [Test]
        public void TheKitLiesOnTheWorkerInEveryPose()
        {
            foreach (var (mesh, (_, after)) in Meshes)
            {
                var kit = WorkerKit.Add(mesh, after, Glb.Unit);
                Assert.That(kit.Count - after.Count, Is.EqualTo(mesh is "Worker_Body" or "Worker_Head" ? 1 : 0), $"{mesh}: draw calls");
                Assert.That(kit.Sum(p => p.Index.Length) - after.Sum(p => p.Index.Length), Is.LessThan(3 * 2500), mesh);
                foreach (var (name, pose) in Poses())
                {
                    foreach (var part in kit)
                    {
                        // What was added: everything of the kit, and the end of a part of the clothes.
                        var first = after.FirstOrDefault(p => p.Name == part.Name)?.Points.Length ?? 0;
                        if (first == part.Points.Length)
                        {
                            continue;
                        }
                        var rest = Posed(part.Points, part.Joints, part.Weights, Glb.Bones.Select(b => (b.At, b.Turn)).ToList());
                        var now = Posed(part.Points, part.Joints, part.Weights, pose);
                        for (var t = after.FirstOrDefault(p => p.Name == part.Name)?.Index.Length ?? 0; t < part.Index.Length; t += 3)
                        {
                            for (var i = 0; i < 3; i++)
                            {
                                var (a, b) = (part.Index[t + i], part.Index[t + (i + 1) % 3]);
                                Assert.That(a, Is.GreaterThanOrEqualTo(first));
                                Assert.That(Vector3.Distance(now[a], now[b]), Is.LessThan(2 * Vector3.Distance(rest[a], rest[b]) + 0.012f), $"{name}: {mesh} {part.Name} is torn");
                            }
                            var (p, q, r) = (part.Index[t], part.Index[t + 1], part.Index[t + 2]);
                            var face = Vector3.Cross(part.Points[q] - part.Points[p], part.Points[r] - part.Points[p]);
                            Assert.That(Vector3.Dot(face, part.Normals[p] + part.Normals[q] + part.Normals[r]), Is.GreaterThanOrEqualTo(0), "seen from outside");
                        }
                    }
                }
            }
            var body = WorkerKit.Add("Worker_Body", Meshes["Worker_Body"].After, Glb.Unit).Single(p => p.Name == WorkerKit.Name);
            Assert.That(body.Colours, Has.Length.EqualTo(body.Points.Length));
        }

        [Test]
        public void TheVisorCoversTheFaceWithoutTouchingIt()
        {
            var head = Glb.Bones[BoneAt("Head")].At;
            var visor = ToolMesh.Visor(head).Points.Select(p => p + head).ToList();
            var face = Meshes["Worker_Head"].After.Single(p => p.Name == "Skin").Points.Select(p => Vector3.Transform(p, Glb.ToModel))
                .Where(p => p.Y is > 1.48f and < 1.65f && MathF.Abs(p.X) < 0.05f).ToList();
            Assert.That(visor.Min(p => p.Z), Is.LessThan(face.Min(p => p.Z) - 0.02), "in front of the nose");
            Assert.That(visor.Min(p => p.Y), Is.LessThan(1.5), "down to the chin");
            Assert.That(visor.Max(p => p.Y), Is.GreaterThan(1.64), "from the helmet");
        }
    }
}
