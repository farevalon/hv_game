#nullable enable

using System.Linq;
using HvGame.Game;
using HvGame.SceneData;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>T-422: the rounded worker and its materials from the imported model. <c>dotnet test rules</c> compares the shapes with version 3's.</summary>
    public class WorkerMeshTests
    {
        [Test]
        public void TheImportedModelIsRounded()
        {
            var worker = WorkerMeshes.Worker();
            CollectionAssert.AreEquivalent(WorkerMeshes.Names, worker.Keys);
            var names = worker["Worker_Body"].Parts.Select(p => p.Name).ToList();
            CollectionAssert.IsSubsetOf(new[] { "Worker_Yellow", "Worker_Vest", "LightBrown", "Skin", WorkerHands.GloveMaterial }, names);
            foreach (var pair in worker)
            {
                var mesh = pair.Value.Mesh;
                Assert.AreEqual(pair.Value.Parts.Count, mesh.subMeshCount, pair.Key);
                Assert.AreEqual(mesh.vertexCount, mesh.boneWeights.Length, pair.Key);
                Assert.AreEqual(62, mesh.bindposes.Length, pair.Key);
                Assert.Greater(Outward(mesh), 0.95f, $"{pair.Key} is seen from outside");
            }
            // The rounded body has the size of the model's own.
            var prefab = Resources.Load<GameObject>(PlayerView.WorkerResource);
            var own = WorkerMeshes.SkinsOf(prefab, "Worker_Body")[0].sharedMesh.bounds.size;
            var rounded = worker["Worker_Body"].Mesh.bounds.size;
            Assert.Less(Vector3.Distance(own, rounded), 0.15f * own.magnitude, $"{own} and {rounded}");
        }

        [Test]
        public void EveryToolIsSeenFromOutside()
        {
            foreach (var id in HandTools.Known)
            {
                var (mesh, drop) = WorkerMeshes.Tool(id);
                Assert.Greater(mesh.vertexCount, 0, id);
                Assert.Greater(Outward(mesh), 0.95f, id);
                Assert.Greater(drop, 0, id);
            }
            Assert.AreSame(WorkerMeshes.Tool("lv_tester").Mesh, WorkerMeshes.Tool("lv_tester").Mesh, "made once");
        }

        // The share of triangles whose front, clockwise in Unity, is on the side of their normals.
        private static float Outward(Mesh mesh)
        {
            var (points, normals) = (mesh.vertices, mesh.normals);
            var (good, all) = (0, 0);
            for (var part = 0; part < mesh.subMeshCount; part++)
            {
                var index = mesh.GetTriangles(part);
                for (var t = 0; t < index.Length; t += 3)
                {
                    var (a, b, c) = (index[t], index[t + 1], index[t + 2]);
                    var front = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                    all++;
                    good += Vector3.Dot(front, normals[a] + normals[b] + normals[c]) >= 0 ? 1 : 0;
                }
            }
            return (float)good / all;
        }

        /// <summary>The material of the hands is not in the file: without gloves they have the colour of its skin, not the white of an unknown name.</summary>
        [Test]
        public void BareHandsAreSkin()
        {
            using var player = new WorkerMaterials(WorkerMaterials.OfModel());
            player.Dress(WorkerLook.Of(_ => false, null));
            using var casualty = new WorkerMaterials(WorkerMaterials.OfModel(), (_, _) => null, true);
            foreach (var materials in new[] { player, casualty })
            {
                var hand = materials.Part(WorkerHands.GloveMaterial, false)!.color;
                Assert.AreEqual((Color32)materials.Part("Skin", false)!.color, (Color32)hand);
                Assert.Greater(hand.r - hand.b, 0.1f, $"{hand}");
            }
        }

        /// <summary>The shader ignores a material's tiling: the points carry the place on the picture.</summary>
        [Test]
        public void ThePicturesAreLaidByThePoints()
        {
            using var materials = new WorkerMaterials(WorkerMaterials.OfModel());
            materials.Dress(WorkerLook.Of(_ => false, null));
            Assert.AreEqual(Vector2.one, materials.Part("Skin", true)!.mainTextureScale);
            var head = WorkerMeshes.Worker()["Worker_Head"];
            var part = head.Parts.ToList().FindIndex(p => p.Name == "Skin");
            var uv = head.Mesh.uv;
            var used = head.Mesh.GetTriangles(part).Select(v => uv[v]).ToList();
            // The face is the left half of the picture, the back of the head the right one (T-478).
            Assert.That(used.Where(u => u.x < 0.5f).Average(u => u.x), Is.EqualTo(0.25f).Within(0.05f), "the face is in the middle of its half");
            Assert.That(used.Where(u => u.x > 0.5f).Average(u => u.x), Is.EqualTo(0.75f).Within(0.05f), "and the back of the head in the middle of the other");
            Assert.That(used.Max(u => u.y) - used.Min(u => u.y), Is.InRange(0.8f, 2f));
        }

        [Test]
        public void EquipmentHasItsColourSootFallsOnClothesOnly()
        {
            using var materials = new WorkerMaterials((_, _) => 0xd9a07a);
            materials.Dress(WorkerLook.Of(i => i == "gloves_class0" || i == "arc_suit", null));
            var (glove, suit) = (materials.Part(WorkerHands.GloveMaterial, false)!, materials.Part("Skin", false)!);
            var (face, band) = (materials.Part("Skin", true)!, materials.Part("Worker_Yellow", false)!);
            foreach (var material in new[] { glove, suit, face, band, materials.Tool! })
            {
                Assert.AreEqual("Universal Render Pipeline/Particles/Lit", material.shader.name, "it multiplies the colours of the points");
            }
            Assert.IsTrue(suit.IsKeywordEnabled("_NORMALMAP"), "the folds of cloth");
            Assert.IsTrue(glove.IsKeywordEnabled("_EMISSION"), "the glow of an electrocution");
            Assert.IsTrue(materials.Tool!.IsKeywordEnabled("_METALLICSPECGLOSSMAP"));
            Assert.IsNotNull(face.mainTexture);
            Assert.IsNotNull(band.mainTexture);
            var (red, cloth) = (glove.color, suit.color);
            Assert.AreEqual((Color32)WorkerMaterials.OnLit(WorkerMaterials.Srgb(0xc62828)), (Color32)red, "insulating gloves are red"); // a material rounds its colour
            materials.Burn(1, 0);
            Assert.AreEqual(red, glove.color, "no soot on the gloves");
            Assert.AreNotEqual(cloth, suit.color);
            Assert.AreEqual(Color.white, face.color);
            materials.Burn(0, 1);
            Assert.Greater(glove.GetColor("_EmissionColor").b, 0.1f, "the arc's light");
            materials.Burn(0, 0);
            Assert.AreEqual(cloth, suit.color);
            Assert.AreEqual(0f, glove.GetColor("_EmissionColor").b);
        }
    }
}
