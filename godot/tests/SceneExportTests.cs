#nullable enable

using System.Numerics;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using HvGame.Stations;
using HvGame.World;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>The scene as data for other engines (T-409): the committed file is current, and its shapes are those the game draws.</summary>
    public class SceneExportTests
    {
        private static string Written => Path.Combine(RepoData.Root, "tests", "parity", "scene.json");

        [Test]
        public void TheCommittedSceneIsCurrent()
        {
            var fresh = SceneJson.Write(SceneExport.Scene(PoolLoader.LoadFile(RepoData.CasesJson)));
            Assert.That(SceneJson.Write(SceneExport.Scene(PoolLoader.LoadFile(RepoData.CasesJson))), Is.EqualTo(fresh), "the same data give the same text");
            Assert.That(Difference(JToken.Parse(File.ReadAllText(Written)), JToken.Parse(fresh)), Is.Null, "run `uv run python scripts/scene_data.py`");
        }

        private static string? Difference(JToken a, JToken b)
        {
            if (a is JValue x && b is JValue y)
            {
                var number = x.Type is JTokenType.Integer or JTokenType.Float && y.Type is JTokenType.Integer or JTokenType.Float;
                return (number ? Math.Abs(x.Value<double>() - y.Value<double>()) <= 2e-5 : JToken.DeepEquals(x, y)) ? null : $"{a.Path}: {a} and {b}";
            }
            if (a is JObject p && b is JObject q)
            {
                var only = p.Properties().Select(k => k.Name).Except(q.Properties().Select(k => k.Name)).Concat(q.Properties().Select(k => k.Name).Except(p.Properties().Select(k => k.Name))).ToList();
                return only.Count > 0 ? $"{a.Path}: only one has {string.Join(", ", only)}" : p.Properties().Select(k => Difference(k.Value, q[k.Name]!)).FirstOrDefault(d => d != null);
            }
            return a is JArray l && b is JArray r && l.Count == r.Count ? l.Zip(r, Difference).FirstOrDefault(d => d != null) : $"{a.Path}: another kind or length";
        }

        private static IEnumerable<SmoothShapes> Shapes()
        {
            var stations = Run.RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, null).RouteStations.OfType<StationPlan>().ToList();
            foreach (var part in stations.SelectMany(s => s.Parts))
            {
                foreach (var piece in PartShapes.For(part) ?? new List<PartShapes.Piece>())
                {
                    yield return piece.Shape;
                }
            }
            foreach (var box in stations.SelectMany(StationDetails.For))
            {
                if (EquipmentDetails.ShapeOf(box) is { } shape)
                {
                    yield return shape;
                }
            }
            yield return LiveShapes.For(0.5, 0.8, 0.1);
            yield return LiveShapes.For(0.4, 0.05, 0.05);
        }

        /// <summary>What a shape says it consists of gives its corners again, so the file describes what the game draws.</summary>
        [Test]
        public void ARecipeGivesTheSameCorners()
        {
            var count = 0;
            foreach (var shape in Shapes())
            {
                var corners = new List<Vector3>();
                foreach (var (what, at, turn) in shape.Made)
                {
                    corners.AddRange(Again(what).Vertices.Select(v => at + Vector3.Transform(v.Point, turn)));
                }
                Assert.That(corners, Has.Count.EqualTo(shape.Vertices.Count));
                for (var i = 0; i < corners.Count; i++)
                {
                    Assert.That((corners[i] - shape.Vertices[i].Point).Length(), Is.LessThan(1e-5f));
                }
                count++;
            }
            Assert.That(count, Is.GreaterThan(20));
        }

        private static SmoothShapes Again(SmoothShapes.Recipe r) => r.Kind switch
        {
            "box" => SmoothShapes.Block(r.W, r.H, r.D),
            "rounded_box" => SmoothShapes.RoundedBox(r.W, r.H, r.D, r.Bevel),
            "panel" => SmoothShapes.Panel(r.W, r.H, r.D, r.Bevel),
            "louvre" => SmoothShapes.Louvre(r.W, r.H, r.D),
            "round" => SmoothShapes.Round(r.W, r.H, r.Bevel, r.Sides, r.Waist),
            "turned" => SmoothShapes.Turned(r.Outline!, r.Sides),
            _ => throw new NotSupportedException(r.Kind),
        };

        /// <summary>Converting a turned point equals turning the converted point, for any turn.</summary>
        [Test]
        public void TheOtherEnginesTurnTheSameWay()
        {
            var random = new Random(1);
            float Next() => (float)(random.NextDouble() * 2 - 1);
            for (var i = 0; i < 50; i++)
            {
                var turn = Quaternion.Normalize(new Quaternion(Next(), Next(), Next(), Next()));
                var point = new Vector3(Next(), Next(), Next());
                var there = Vector3.Transform(point, turn);
                Assert.That((AxisConversion.UnrealPoint(there) - Vector3.Transform(AxisConversion.UnrealPoint(point), AxisConversion.UnrealTurn(turn))).Length(), Is.LessThan(1e-3f));
                Assert.That((AxisConversion.UnityPoint(there) - Vector3.Transform(AxisConversion.UnityPoint(point), AxisConversion.UnityTurn(turn))).Length(), Is.LessThan(1e-5f));
            }
            Assert.That(AxisConversion.UnrealPoint(new Vector3(1, 2, 3)), Is.EqualTo(new Vector3(-300, 100, 200)));
            Assert.That(AxisConversion.UnityPoint(new Vector3(1, 2, 3)), Is.EqualTo(new Vector3(1, 2, -3)));
        }
    }
}
